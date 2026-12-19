use super::*;
use std::collections::VecDeque;
use windows_sys::Win32::{
    Security::{Authorization::*, *},
    Storage::FileSystem::*,
    System::{Pipes::*, Threading::*, Time::*},
};
type Entries = VecDeque<(String, String)>;
fn parse(message: &str) -> Option<Entries> {
    let payload = message.strip_prefix("pages-v1:")?;
    let mut list = Entries::new();
    for line in payload.lines() {
        let Some((ms, url)) = line.split_once('|') else {
            continue;
        };
        let Ok(ms) = ms.parse::<u64>() else { continue };
        if ms > 32503680000000
            || url.len() > 4096
            || url.contains(['\\', '|'])
            || url
                .chars()
                .any(|c| c.is_control() || c.is_whitespace() || c == '"')
        {
            continue;
        }
        let url = url.split(['?', '#']).next().unwrap_or("");
        let Some(rest) = url
            .strip_prefix("https://")
            .or_else(|| url.strip_prefix("http://"))
        else {
            continue;
        };
        let host = rest.split('/').next().unwrap_or("");
        if host.is_empty()
            || !host
                .bytes()
                .all(|c| c.is_ascii_alphanumeric() || b".-:[]".contains(&c))
        {
            continue;
        }
        let ticks = (ms + 11644473600000) * 10000;
        let utc = FILETIME {
            dwLowDateTime: ticks as u32,
            dwHighDateTime: (ticks >> 32) as u32,
        };
        let mut local = unsafe { zeroed() };
        let mut time = unsafe { zeroed() };
        if unsafe {
            FileTimeToLocalFileTime(&utc, &mut local) == 0
                || FileTimeToSystemTime(&local, &mut time) == 0
        } {
            continue;
        }
        list.push_back((
            format!("{:02}:{:02}", time.wHour, time.wMinute),
            url.to_owned(),
        ));
        if list.len() == 50 {
            break;
        }
    }
    Some(list)
}
unsafe fn user_sid() -> Option<String> {
    let mut token = null_mut();
    if OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &mut token) == 0 {
        return None;
    }
    let mut buf = [0usize; 128];
    let mut n = 0;
    let ok = GetTokenInformation(
        token,
        TokenUser,
        buf.as_mut_ptr().cast(),
        size_of::<[usize; 128]>() as u32,
        &mut n,
    );
    CloseHandle(token);
    if ok == 0 {
        return None;
    }
    let mut ptr = null_mut();
    if ConvertSidToStringSidW((*(buf.as_ptr() as *const TOKEN_USER)).User.Sid, &mut ptr) == 0 {
        return None;
    }
    let result = windows::core::PCWSTR(ptr).to_string().ok();
    LocalFree(ptr.cast());
    result
}
struct Listener {
    handle: HANDLE,
    bytes: Vec<u8>,
    start: Instant,
    connected: bool,
}
impl Drop for Listener {
    fn drop(&mut self) {
        unsafe {
            CloseHandle(self.handle);
        }
    }
}
impl Listener {
    unsafe fn open(prefix: &str) -> Option<Self> {
        let sid = user_sid()?;
        let name = windows::core::HSTRING::from(format!(r"\\.\pipe\{prefix}{sid}"));
        let acl = windows::core::HSTRING::from(format!("D:P(A;;GA;;;{sid})"));
        let mut sa = SECURITY_ATTRIBUTES {
            nLength: size_of::<SECURITY_ATTRIBUTES>() as u32,
            ..zeroed()
        };
        if ConvertStringSecurityDescriptorToSecurityDescriptorW(
            acl.as_ptr(),
            SDDL_REVISION_1,
            &mut sa.lpSecurityDescriptor,
            null_mut(),
        ) == 0
        {
            return None;
        }
        let handle = CreateNamedPipeW(
            name.as_ptr(),
            PIPE_ACCESS_INBOUND | FILE_FLAG_FIRST_PIPE_INSTANCE,
            PIPE_NOWAIT | PIPE_REJECT_REMOTE_CLIENTS,
            1,
            0,
            65536,
            0,
            &sa,
        );
        LocalFree(sa.lpSecurityDescriptor);
        if handle == INVALID_HANDLE_VALUE {
            return None;
        }
        Some(Self {
            handle,
            bytes: Vec::new(),
            start: Instant::now(),
            connected: false,
        })
    }
    unsafe fn poll(&mut self) -> Result<Option<Entries>, ()> {
        if !self.connected {
            if ConnectNamedPipe(self.handle, null_mut()) == 0 {
                match GetLastError() {
                    ERROR_PIPE_LISTENING => return Ok(None),
                    ERROR_PIPE_CONNECTED => {}
                    ERROR_NO_DATA => {}
                    _ => return Err(()),
                }
            }
            self.connected = true;
        }
        let mut block = [0u8; 4096];
        let mut count = 0;
        for _ in 0..17 {
            if ReadFile(
                self.handle,
                block.as_mut_ptr(),
                4096,
                &mut count,
                null_mut(),
            ) == 0
            {
                match GetLastError() {
                    ERROR_NO_DATA => return Ok(None),
                    ERROR_BROKEN_PIPE | ERROR_PIPE_NOT_CONNECTED => break,
                    _ => return Err(()),
                }
            }
            if count == 0 {
                return Ok(None);
            }
            self.bytes.extend_from_slice(&block[..count as usize]);
            if self.bytes.len() >= 65536 {
                return Err(());
            }
        }
        let pages = std::str::from_utf8(&self.bytes).ok().and_then(parse);
        if pages.is_none() {
            DisconnectNamedPipe(self.handle);
            self.connected = false;
            self.bytes.clear();
        }
        Ok(pages)
    }
}
#[derive(Default)]
pub struct History {
    pub web: bool,
    pub pages: Entries,
    listener: Option<Listener>,
    pub status: &'static str,
}
impl History {
    pub fn toggle(&mut self) {
        if self.listener.take().is_some() {
            self.status = "Recepción cancelada";
            return;
        }
        self.listener = unsafe { Listener::open("dd-island-") };
        self.status = if self.listener.is_some() {
            "Importa desde la extensión"
        } else {
            "Canal ocupado o no disponible"
        };
    }
    pub unsafe fn visit(&self, hwnd: HWND, index: usize) {
        let Some((_, url)) = self.pages.get(index) else {
            return;
        };
        if !url.starts_with("https://") && !url.starts_with("http://") {
            return;
        }
        let prompt =
            windows::core::HSTRING::from(format!("¿Abrir esta página en el navegador?\n\n{url}"));
        if MessageBoxW(
            hwnd,
            prompt.as_ptr(),
            w!("Isla · Navegación"),
            MB_YESNO | MB_DEFBUTTON2 | MB_ICONQUESTION,
        ) == IDYES
        {
            let link = windows::core::HSTRING::from(url.as_str());
            if windows_sys::Win32::UI::Shell::ShellExecuteW(
                hwnd,
                w!("open"),
                link.as_ptr(),
                null(),
                null(),
                SW_SHOWNORMAL,
            ) as isize
                <= 32
            {
                MessageBoxW(
                    hwnd,
                    w!("No se pudo abrir la página."),
                    w!("Isla"),
                    MB_ICONWARNING,
                );
            }
        }
    }
    pub fn waiting(&self) -> bool {
        self.listener.is_some()
    }
    pub fn poll(&mut self) -> bool {
        let Some(pipe) = self.listener.as_mut() else {
            return false;
        };
        if pipe.start.elapsed().as_secs() >= 90 {
            self.status = "Tiempo agotado";
        } else {
            match unsafe { pipe.poll() } {
                Ok(None) => return false,
                Ok(Some(pages)) => {
                    self.pages = pages;
                    self.status = "Sin páginas importadas";
                }
                Err(()) => self.status = "Error de recepción",
            }
        }
        self.listener = None;
        true
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn private_fields() {
        let rows=parse("pages-v1:0|https://example.org/a?secret=1#ref\n1|file:///tmp\n2|https://user:pass@example.org/").unwrap();
        assert_eq!(rows.len(), 1);
        assert_eq!(rows[0].1, "https://example.org/a");
        assert_eq!(
            parse(&format!(
                "pages-v1:{}",
                "0|https://example.org/\n".repeat(75)
            ))
            .unwrap()
            .len(),
            50
        );
    }
    #[test]
    fn local_bridge() {
        unsafe {
            let prefix = format!("isla-test-{}-", std::process::id());
            let mut listener = Listener::open(&prefix).unwrap();
            let name = format!(r"\\.\pipe\{prefix}{}", user_sid().unwrap());
            assert!(listener.poll().unwrap().is_none());
            assert!(listener.poll().unwrap().is_none());
            use std::io::Write;
            let mut client = std::fs::OpenOptions::new().write(true).open(name).unwrap();
            client
                .write_all(b"pages-v1:0|https://example.org/")
                .unwrap();
            drop(client);
            for _ in 0..10 {
                if let Some(pages) = listener.poll().unwrap() {
                    assert_eq!(pages.len(), 1);
                    return;
                }
            }
            panic!("missing batch")
        }
    }
}
