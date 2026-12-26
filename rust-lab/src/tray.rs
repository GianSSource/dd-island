use super::*;
use windows_sys::Win32::UI::Shell::*;
pub const CALLBACK: u32 = WM_APP + 12;

pub struct Tray {
    data: NOTIFYICONDATAW,
    pub recreated: u32,
    owned: bool,
}
unsafe fn bird() -> HICON {
    let file = include_bytes!("../../Isla.ico");
    // ICO files use offsets rather than resource IDs. Pick the closest available size.
    let count = u16::from_le_bytes([file[4], file[5]]) as usize;
    let Some(entry) = file[6..].chunks_exact(16).take(count).min_by_key(|e| {
        if e[0] == 0 {
            224
        } else {
            e[0].abs_diff(32)
        }
    }) else {
        return null_mut();
    };
    let len = u32::from_le_bytes(entry[8..12].try_into().unwrap()) as usize;
    let offset = u32::from_le_bytes(entry[12..16].try_into().unwrap()) as usize;
    let Some(bytes) = file.get(offset..offset + len) else {
        return null_mut();
    };
    CreateIconFromResourceEx(
        bytes.as_ptr(),
        len as u32,
        1,
        0x30000,
        32,
        32,
        LR_DEFAULTCOLOR,
    )
}
impl Tray {
    pub unsafe fn new(hwnd: HWND) -> Self {
        let mut data: NOTIFYICONDATAW = zeroed();
        data.cbSize = size_of::<NOTIFYICONDATAW>() as u32;
        data.hWnd = hwnd;
        data.uID = 1;
        data.uFlags = NIF_ICON | NIF_MESSAGE | NIF_TIP;
        data.uCallbackMessage = CALLBACK;
        data.hIcon = bird();
        let owned = !data.hIcon.is_null();
        if !owned {
            data.hIcon = LoadIconW(null_mut(), IDI_APPLICATION);
        }
        for (c, v) in data.szTip.iter_mut().zip(
            if env!("CARGO_BIN_NAME") == "isla" {
                "Isla"
            } else {
                "Isla Lab 0.9.0"
            }
            .encode_utf16(),
        ) {
            *c = v;
        }
        let tray = Self {
            data,
            owned,
            recreated: RegisterWindowMessageW(w!("TaskbarCreated")),
        };
        tray.add();
        tray
    }
    pub unsafe fn add(&self) -> bool {
        Shell_NotifyIconW(NIM_ADD, &self.data) != 0
    }
}
impl Drop for Tray {
    fn drop(&mut self) {
        unsafe {
            Shell_NotifyIconW(NIM_DELETE, &self.data);
            if self.owned {
                DestroyIcon(self.data.hIcon);
            }
        }
    }
}
pub unsafe fn menu(hwnd: HWND, quiet: bool, reading: bool) -> i32 {
    let m = CreatePopupMenu();
    if m.is_null() {
        return 0;
    }
    let checked = |v| if v { MF_CHECKED } else { MF_STRING };
    AppendMenuW(m, MF_STRING, 1, w!("Mostrar ajustes"));
    AppendMenuW(m, checked(quiet), 2, w!("No molestar"));
    AppendMenuW(m, checked(reading), 3, w!("Modo lectura"));
    AppendMenuW(m, MF_SEPARATOR, 0, null());
    AppendMenuW(m, MF_STRING, 4, w!("Salir de Isla Lab"));
    let mut p = zeroed();
    GetCursorPos(&mut p);
    SetForegroundWindow(hwnd);
    let action = TrackPopupMenu(
        m,
        TPM_RETURNCMD | TPM_RIGHTBUTTON,
        p.x,
        p.y,
        0,
        hwnd,
        null(),
    );
    DestroyMenu(m);
    PostMessageW(hwnd, WM_NULL, 0, 0);
    action
}
#[test]
fn embedded_icon() {
    unsafe {
        let i = bird();
        assert!(!i.is_null());
        DestroyIcon(i);
    }
}
