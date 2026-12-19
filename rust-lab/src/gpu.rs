//! Windows GPU counters are per process and engine. Sum processes on each
//! engine first, then report the busiest engine across all physical adapters.
use std::{
    collections::HashMap,
    ptr::{null, null_mut},
    sync::mpsc,
    time::Duration,
};
use windows_sys::{core::w, Win32::System::Performance::*};

pub(crate) struct Query(isize, isize);
impl Drop for Query {
    fn drop(&mut self) {
        unsafe {
            PdhCloseQuery(self.0);
        }
    }
}
fn busiest<'a>(rows: impl Iterator<Item = (&'a str, f64)>) -> Option<u32> {
    let mut sums = HashMap::new();
    for (name, v) in rows {
        if !v.is_finite() || v < 0. {
            continue;
        }
        let Some((_, engine)) = name.split_once("luid_") else {
            continue;
        };
        *sums.entry(engine).or_insert(0.) += v;
    }
    sums.into_values()
        .reduce(f64::max)
        .map(|v| v.min(100.).round() as u32)
}
impl Query {
    pub(crate) unsafe fn new() -> Option<Self> {
        let mut h = 0;
        if PdhOpenQueryW(null(), 0, &mut h) != 0 {
            return None;
        }
        let mut q = Self(h, 0);
        if PdhAddEnglishCounterW(
            h,
            w!("\\GPU Engine(*)\\Utilization Percentage"),
            0,
            &mut q.1,
        ) != 0
        {
            return None;
        }
        PdhCollectQueryData(h);
        Some(q)
    }
    pub(crate) unsafe fn sample(&self) -> Option<u32> {
        if PdhCollectQueryData(self.0) != 0 {
            return None;
        }
        let (mut bytes, mut count) = (0, 0);
        if PdhGetFormattedCounterArrayW(self.1, PDH_FMT_DOUBLE, &mut bytes, &mut count, null_mut())
            != PDH_MORE_DATA
            || bytes == 0
            || bytes > 8 * 1024 * 1024
        {
            return None;
        }
        // Keep both the aligned item array and the trailing UTF-16 names alive.
        let mut buf = vec![0u64; (bytes as usize).div_ceil(8)];
        let items = buf.as_mut_ptr() as *mut PDH_FMT_COUNTERVALUE_ITEM_W;
        if PdhGetFormattedCounterArrayW(self.1, PDH_FMT_DOUBLE, &mut bytes, &mut count, items) != 0
            || count as usize * std::mem::size_of::<PDH_FMT_COUNTERVALUE_ITEM_W>() > buf.len() * 8
        {
            return None;
        }
        let mut rows = Vec::new();
        for item in std::slice::from_raw_parts(items, count as usize) {
            if item.FmtValue.CStatus > 1 {
                continue;
            }
            let start = item.szName as usize;
            let end = buf.as_ptr() as usize + buf.len() * 8;
            if start < buf.as_ptr() as usize || start >= end || start % 2 != 0 {
                continue;
            }
            let name = std::slice::from_raw_parts(item.szName, (end - start) / 2);
            if let Some(n) = name.iter().position(|&v| v == 0) {
                rows.push((
                    String::from_utf16_lossy(&name[..n]),
                    item.FmtValue.Anonymous.doubleValue,
                ));
            }
        }
        busiest(rows.iter().map(|(name, v)| (name.as_str(), *v)))
    }
}

pub struct Monitor {
    active: mpsc::Sender<bool>,
    values: mpsc::Receiver<Option<u32>>,
}
impl Monitor {
    pub fn start() -> Self {
        let (active, rx) = mpsc::channel::<bool>();
        let (tx, values) = mpsc::channel();
        std::thread::spawn(move || {
            while let Ok(enabled) = rx.recv() {
                if !enabled {
                    continue;
                }
                let Some(query) = (unsafe { Query::new() }) else {
                    continue;
                };
                while let Err(mpsc::RecvTimeoutError::Timeout) =
                    rx.recv_timeout(Duration::from_secs(3))
                {
                    if tx.send(unsafe { query.sample() }).is_err() {
                        return;
                    }
                }
            }
        });
        Self { active, values }
    }
    pub fn enable(&self, on: bool) {
        let _ = self.active.send(on);
    }
    pub fn read(&self) -> Option<Option<u32>> {
        self.values.try_iter().last()
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn per_engine() {
        let data = [
            ("pid_3_luid_a_eng_0", 14.),
            ("pid_8_luid_a_eng_0", 27.),
            ("pid_8_luid_a_eng_1", 35.),
        ];
        assert_eq!(busiest(data.into_iter()), Some(41));
        assert_eq!(busiest([("unavailable", 0.)].into_iter()), None);
        assert_eq!(busiest([("pid_1_luid_x", 140.)].into_iter()), Some(100));
    }
    #[test]
    fn local_probe() {
        if std::env::var_os("ISLA_GPU_TEST").is_none() {
            return;
        }
        let monitor = Monitor::start();
        monitor.enable(true);
        println!(
            "GPU sample: {:?}",
            monitor.values.recv_timeout(Duration::from_secs(8))
        );
        monitor.enable(false);
    }
}
