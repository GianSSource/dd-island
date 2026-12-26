//! In-process native services for the original WPF views. No extra tray process.
#[allow(dead_code)]
mod gpu;
mod local_usage;
#[allow(dead_code)]
mod sound;
mod tail;

/// # Safety
/// The dispatcher pins a readable synchronous handle for the duration of the call.
/// The callback may only read the supplied UTF-16 slice during its invocation.
#[no_mangle]
pub unsafe extern "C" fn isla_usage_tail(
    handle: std::os::windows::io::RawHandle,
    accept: unsafe extern "C" fn(*const u16, i32) -> i32,
) -> i32 {
    use std::{fs::File, os::windows::io::BorrowedHandle};
    if handle.is_null() || handle == windows_sys::Win32::Foundation::INVALID_HANDLE_VALUE {
        return -1;
    }
    let Ok(owned) = BorrowedHandle::borrow_raw(handle).try_clone_to_owned() else {
        return -1;
    };
    let mut file = File::from(owned);
    let result = tail::newest(&mut file, |line| {
        if !line.starts_with(br#"{"timestamp":"#) || !line.windows(11).any(|s| s == b"token_count")
        {
            return None;
        }
        let row = std::str::from_utf8(line).ok()?;
        let units: Vec<u16> = row.encode_utf16().take(32769).collect();
        (units.len() <= 32768 && accept(units.as_ptr(), units.len() as i32) != 0).then_some(())
    });
    match result {
        Ok(Some(())) => 1,
        Ok(None) => 0,
        Err(_) => -1,
    }
}
use std::{cell::RefCell, sync::Mutex};
use windows_sys::Win32::{
    Foundation::FILETIME,
    System::{
        SystemInformation::{GlobalMemoryStatusEx, MEMORYSTATUSEX},
        Threading::GetSystemTimes,
    },
};

// Core Audio interfaces belong to the WPF dispatcher apartment.
thread_local! {static OUTPUT:RefCell<Option<sound::Sound>>=const{RefCell::new(None)};}
#[no_mangle]
pub extern "C" fn isla_audio(command: u32, value: f32) -> f32 {
    OUTPUT.with_borrow_mut(|slot| {
        if command == 0 {
            *slot = sound::Sound::connect().ok();
        }
        if command == 5 {
            *slot = None;
            return 0.;
        }
        let Some(device) = slot else { return -1. };
        match command {
            0 | 1 => device.level().map_or(-1., |n| n * 100.),
            2 if value.is_finite() => {
                device.set(value / 100.);
                0.
            }
            3 => device.muted() as u8 as f32,
            4 => device.peak(),
            _ => -1.,
        }
    })
}
struct Counters {
    last: Option<(u64, u64)>,
    gpu: Option<gpu::Query>,
}
static STATS: Mutex<Counters> = Mutex::new(Counters {
    last: None,
    gpu: None,
});
fn ticks(f: FILETIME) -> u64 {
    (f.dwHighDateTime as u64) << 32 | f.dwLowDateTime as u64
}
/// # Safety
/// The caller supplies three writable, aligned doubles.
#[no_mangle]
pub unsafe extern "C" fn isla_stats(output: *mut f64) {
    let Ok(mut state) = STATS.lock() else { return };
    let mut values = [-1.; 3];
    let (mut i, mut k, mut u) = std::mem::zeroed::<(FILETIME, FILETIME, FILETIME)>();
    if GetSystemTimes(&mut i, &mut k, &mut u) != 0 {
        let total = ticks(k) + ticks(u);
        let idle = ticks(i);
        if let Some((t0, i0)) = state.last.replace((total, idle)) {
            let dt = total.saturating_sub(t0);
            if dt > 0 {
                values[0] = 100. * dt.saturating_sub(idle.saturating_sub(i0)) as f64 / dt as f64;
            }
        }
    }
    let mut mem: MEMORYSTATUSEX = std::mem::zeroed();
    mem.dwLength = std::mem::size_of_val(&mem) as u32;
    if GlobalMemoryStatusEx(&mut mem) != 0 {
        values[1] = mem.dwMemoryLoad as f64;
    }
    if let Some(query) = state.gpu.as_ref() {
        values[2] = query.sample().map_or(-1., f64::from);
    } else {
        state.gpu = gpu::Query::new();
    }
    std::ptr::copy_nonoverlapping(values.as_ptr(), output, 3);
}
#[no_mangle]
pub extern "C" fn isla_release_stats() {
    if let Ok(mut state) = STATS.lock() {
        state.gpu = None;
        state.last = None;
    }
}
/// # Safety
/// The input buffer contains length bytes of BGRA pixels, pinned by the caller.
#[no_mangle]
pub unsafe extern "C" fn isla_palette(data: *const u8, length: i32) -> i32 {
    if data.is_null() || length <= 0 || length % 4 != 0 {
        return -1;
    }
    let mut sums = [0f64; 3];
    let mut total = 0.;
    for px in std::slice::from_raw_parts(data, length as usize).chunks_exact(4) {
        let weight = (1. + (px[..3].iter().max().unwrap() - px[..3].iter().min().unwrap()) as f64)
            * px[3] as f64;
        total += weight;
        for i in 0..3 {
            sums[i] += px[i] as f64 * weight;
        }
    }
    if total == 0. {
        return -1;
    }
    let [b, g, r] = sums.map(|v| (110. + 145. * v / (255. * total)) as i32);
    (r << 16) | (g << 8) | b
}
#[test]
fn cover_colors() {
    unsafe {
        assert_eq!(isla_palette([0, 0, 255, 255].as_ptr(), 4), 0xff6e6e);
        assert_eq!(isla_palette([0, 0, 0, 0].as_ptr(), 4), -1);
    }
}
