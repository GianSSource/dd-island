use super::*;
use serde_json::Value;
use std::{
    fs,
    io::{Read, Seek, SeekFrom},
    path::Path,
    sync::mpsc,
    time::{SystemTime, UNIX_EPOCH},
};
use windows_sys::Win32::System::Registry::*;
use windows_sys::Win32::System::Time::*;

pub const NAMES: [&str; 8] = [
    "Codex",
    "Claude Code",
    "Gemini CLI",
    "Cursor",
    "GitHub Copilot",
    "OpenCode",
    "Ollama",
    "Antigravity",
];
#[derive(Clone, Copy, Default)]
pub struct Usage {
    pub left: [Option<u32>; 2],
    pub tokens: Option<u64>,
    pub expires: [u64; 2],
}
fn now() -> u64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .unwrap_or_default()
        .as_secs()
}
fn parse(line: &[u8], stamp: u64) -> Option<Usage> {
    if line.len() > 32768 || !line.windows(11).any(|s| s == b"token_count") {
        return None;
    }
    let row: Value = serde_json::from_slice(line).ok()?;
    let p = &row["payload"];
    if row["type"] != "event_msg" || p["type"] != "token_count" {
        return None;
    }
    let limits = &p["rate_limits"];
    if limits["limit_id"].as_str().is_some_and(|id| id != "codex") {
        return None;
    }
    let mut result = Usage {
        tokens: p["info"]["total_token_usage"]["total_tokens"].as_u64(),
        ..Default::default()
    };
    for (i, key) in ["primary", "secondary"].into_iter().enumerate() {
        let bucket = &limits[key];
        if let (Some(used), Some(end)) = (
            bucket["used_percent"].as_f64(),
            bucket["resets_at"].as_u64(),
        ) {
            if end > stamp && (0.0..=100.).contains(&used) {
                result.left[i] = Some((100. - used).floor() as u32);
                result.expires[i] = end;
            }
        }
    }
    Some(result)
}
fn recent(dir: &Path, depth: u8, out: &mut Vec<(SystemTime, std::path::PathBuf)>) {
    let Ok(entries) = fs::read_dir(dir) else {
        return;
    };
    for e in entries.flatten() {
        let Ok(kind) = e.file_type() else { continue };
        if kind.is_dir() && depth < 4 {
            recent(&e.path(), depth + 1, out);
        } else if kind.is_file() {
            let name = e.file_name();
            let name = name.to_string_lossy();
            if !name.starts_with("rollout-") || !name.ends_with(".jsonl") {
                continue;
            }
            if let Ok(time) = e.metadata().and_then(|m| m.modified()) {
                out.push((time, e.path()));
                out.sort_unstable_by(|a, b| b.0.cmp(&a.0));
                out.truncate(4);
            }
        }
    }
}
fn codex() -> Usage {
    let Some(home) = std::env::var_os("CODEX_HOME")
        .filter(|s| !s.is_empty())
        .map(std::path::PathBuf::from)
        .or_else(|| std::env::var_os("USERPROFILE").map(|h| Path::new(&h).join(".codex")))
    else {
        return Usage::default();
    };
    let mut files = vec![];
    recent(&home.join("sessions"), 0, &mut files);
    let mut buf = Vec::new();
    for (_, path) in files {
        let Ok(mut file) = fs::File::open(path) else {
            continue;
        };
        let Ok(meta) = file.metadata() else { continue };
        buf.clear();
        if file
            .seek(SeekFrom::Start(meta.len().saturating_sub(2_097_152)))
            .is_err()
            || file.take(2_097_152).read_to_end(&mut buf).is_err()
        {
            continue;
        }
        let stamp = now();
        if let Some(usage) = buf
            .rsplit(|&b| b == b'\n')
            .find_map(|line| parse(line, stamp))
        {
            return usage;
        }
    }
    Usage::default()
}
fn book() -> Value {
    let mut raw = vec![0u16; 65536];
    let mut bytes = (raw.len() * 2) as u32;
    let rc = unsafe {
        RegGetValueW(
            HKEY_CURRENT_USER,
            w!("Software\\DDIsland"),
            w!("UsageBook"),
            RRF_RT_REG_SZ,
            null_mut(),
            raw.as_mut_ptr().cast(),
            &mut bytes,
        )
    };
    if rc != 0 {
        return Value::Null;
    }
    let s = String::from_utf16_lossy(&raw[..(bytes as usize / 2).saturating_sub(1)]);
    serde_json::from_str(&s).unwrap_or_default()
}
fn days() -> [String; 7] {
    unsafe {
        let mut time = zeroed();
        GetLocalTime(&mut time);
        let mut ft = zeroed();
        SystemTimeToFileTime(&time, &mut ft);
        let t = ticks(ft);
        std::array::from_fn(|i| {
            let n = t.saturating_sub(i as u64 * 864_000_000_000);
            let f = FILETIME {
                dwLowDateTime: n as u32,
                dwHighDateTime: (n >> 32) as u32,
            };
            FileTimeToSystemTime(&f, &mut time);
            format!("{:04}{:02}{:02}", time.wYear, time.wMonth, time.wDay)
        })
    }
}
fn from_book(data: &Value, index: usize, dates: &[String; 7]) -> Usage {
    let values = dates
        .each_ref()
        .map(|day| data[format!("{index}.{day}")].as_u64());
    let mut usage = Usage {
        tokens: values[0],
        ..Default::default()
    };
    for (i, key) in ["day", "week"].into_iter().enumerate() {
        let Some(limit) = data[format!("{key}{index}")].as_u64().filter(|n| *n > 0) else {
            continue;
        };
        let total = values[..if i == 0 { 1 } else { 7 }]
            .iter()
            .flatten()
            .copied()
            .reduce(u64::saturating_add);
        usage.left[i] =
            total.map(|n| ((limit.saturating_sub(n) as u128 * 100) / limit as u128) as u32);
    }
    usage
}
#[derive(Default)]
pub struct Monitor {
    pub index: usize,
    pub data: [Usage; 8],
    pending: Option<mpsc::Receiver<[Usage; 8]>>,
    last: Option<Instant>,
}
impl Monitor {
    pub fn refresh(&mut self, force: bool) {
        if self.pending.is_some()
            || (!force && self.last.is_some_and(|t| t.elapsed().as_secs() < 60))
        {
            return;
        }
        let (tx, rx) = mpsc::channel();
        self.pending = Some(rx);
        std::thread::spawn(move || {
            let data = book();
            let dates = days();
            let _ = tx.send(std::array::from_fn(|i| {
                if i == 0 {
                    codex()
                } else {
                    from_book(&data, i, &dates)
                }
            }));
        });
    }
    pub fn poll(&mut self) -> bool {
        let Some(rx) = &self.pending else {
            return false;
        };
        match rx.try_recv() {
            Ok(data) => self.data = data,
            Err(mpsc::TryRecvError::Empty) => return false,
            _ => self.data = Default::default(),
        }
        self.pending = None;
        self.last = Some(Instant::now());
        true
    }
    pub fn percentages(&self) -> [Option<u32>; 2] {
        let mut u = self.data[self.index];
        if self.index == 0 {
            for i in 0..2 {
                if now() >= u.expires[i] {
                    u.left[i] = None;
                }
            }
        }
        u.left
    }
    pub unsafe fn draw(&self, dc: HDC) {
        let i = self.index;
        icon(dc, 356, 57, 13, 0xe76b);
        icon(dc, 558, 57, 13, 0xe76c);
        label(dc, 457, 46, 15, 0xffffff, NAMES[i]);
        let values = self.percentages();
        for j in 0..2 {
            let x = 402 + j as i32 * 110;
            label(
                dc,
                x,
                100,
                16,
                0xffffff,
                &values[j].map_or("—".into(), |n| format!("{n}%")),
            );
            label(
                dc,
                x,
                149,
                11,
                0xded9d7,
                if i == 0 {
                    ["Corto", "Semanal"][j]
                } else {
                    ["Hoy", "7 días"][j]
                },
            );
        }
        let info = if self.pending.is_some() {
            "Actualizando…".into()
        } else if let Some(n) = self.data[i].tokens {
            format!("{} · {n} tokens", if i == 0 { "Sesión" } else { "Hoy" })
        } else {
            "Sin registro local".into()
        };
        label(dc, 457, 174, 12, 0xffffff, &info);
        label(
            dc,
            457,
            194,
            11,
            PALE,
            if i == 0 {
                "Cuota restante · Actualizar"
            } else {
                "Presupuesto de Isla · Actualizar"
            },
        );
    }
}
#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn actual_quota_and_expiry() {
        let row=br#"{"type":"event_msg","payload":{"type":"token_count","rate_limits":{"primary":{"used_percent":34,"resets_at":100}}}}"#;
        assert_eq!(parse(row, 80).unwrap().left, [Some(66), None]);
        assert_eq!(parse(row, 100).unwrap().left, [None, None]);
    }
    #[test]
    fn budgets() {
        let dates = days();
        let mut data = serde_json::json!({"day2":100,"week2":400});
        assert_eq!(from_book(&data, 2, &dates).left, [None, None]);
        data[format!("2.{}", dates[0])] = serde_json::json!(80);
        assert_eq!(from_book(&data, 2, &dates).left, [Some(20), Some(80)]);
    }
}
