use super::*;
use std::os::windows::ffi::OsStrExt;
use windows_sys::Win32::System::Registry::*;

const RUN: *const u16 = w!("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
const VALUE: *const u16 = w!("DDIslandRustLab");
fn startup_command() -> Option<Vec<u16>> {
    let exe = std::env::current_exe().ok()?;
    Some(
        std::iter::once(34)
            .chain(exe.as_os_str().encode_wide())
            .chain([34, 0])
            .collect(),
    )
}
fn registered() -> bool {
    let Some(command) = startup_command() else {
        return false;
    };
    let mut buf = vec![0u16; command.len()];
    let mut bytes = (buf.len() * 2) as u32;
    unsafe {
        RegGetValueW(
            HKEY_CURRENT_USER,
            RUN,
            VALUE,
            RRF_RT_REG_SZ,
            null_mut(),
            buf.as_mut_ptr().cast(),
            &mut bytes,
        ) == 0
            && buf == command
    }
}
fn set_startup(on: bool) -> bool {
    if cfg!(test) || std::env::args().any(|s| s == "--bench") {
        return false;
    }
    let Some(command) = startup_command() else {
        return false;
    };
    unsafe {
        let mut key = null_mut();
        if RegCreateKeyExW(
            HKEY_CURRENT_USER,
            RUN,
            0,
            null(),
            0,
            KEY_SET_VALUE,
            null(),
            &mut key,
            null_mut(),
        ) != 0
        {
            return false;
        }
        let status = if on {
            RegSetValueExW(
                key,
                VALUE,
                0,
                REG_SZ,
                command.as_ptr().cast(),
                (command.len() * 2) as u32,
            )
        } else {
            RegDeleteValueW(key, VALUE)
        };
        RegCloseKey(key);
        status == 0
    }
}
pub struct Settings {
    pub visible: bool,
    startup: bool,
    error: bool,
}
impl Settings {
    pub fn new() -> Self {
        Self {
            visible: false,
            startup: !cfg!(test) && registered(),
            error: false,
        }
    }
    pub unsafe fn draw(&self, dc: HDC, p: &placement::Placement) {
        text(dc, 346, 37, 163, 15, 0xffffff, "Ajustes de Isla");
        icon(dc, 551, 48, 13, 0xe711);
        for (i, title) in ["Libre", "Arriba", "Izq.", "Der."].iter().enumerate() {
            let x = 345 + i as i32 * 56;
            let active = p.dock == placement::POSITIONS[i];
            rounded(
                dc,
                x,
                63,
                52,
                24,
                9,
                if active { 0x433b24 } else { 0x242020 },
            );
            label(
                dc,
                x + 26,
                67,
                12,
                if active { PALE } else { 0xdcdada },
                title,
            );
        }
        for (i, (name, on)) in [
            ("Fijar abierta", p.pinned),
            ("Ocultación inteligente", p.smart),
            ("Iniciar con Windows", self.startup),
        ]
        .into_iter()
        .enumerate()
        {
            let y = 94 + i as i32 * 30;
            text(
                dc,
                348,
                y,
                179,
                13,
                if i == 1 && p.pinned {
                    0x918989
                } else {
                    0xf4eded
                },
                name,
            );
            rounded(dc, 527, y, 34, 18, 18, if on { 0xcba150 } else { 0x44403f });
            rounded(dc, if on { 545 } else { 529 }, y + 2, 14, 14, 14, 0xffffff);
        }
        text(
            dc,
            348,
            188,
            142,
            11,
            0xc4bcbc,
            if self.error {
                "No se guardó el inicio"
            } else if p.pinned && p.smart {
                "Ocultación en pausa"
            } else {
                "Rust Lab  0.4"
            },
        );
        text(dc, 491, 186, 78, 12, 0xb5a0ff, "Salir de Lab");
    }
}
pub unsafe fn rounded(dc: HDC, x: i32, y: i32, width: i32, height: i32, d: i32, color: u32) {
    let b = SelectObject(dc, GetStockObject(DC_BRUSH));
    let p = SelectObject(dc, GetStockObject(NULL_PEN));
    SetDCBrushColor(dc, color);
    RoundRect(dc, x, y, x + width + 1, y + height + 1, d, d);
    SelectObject(dc, b);
    SelectObject(dc, p);
}
impl App {
    pub unsafe fn show_settings(&mut self, hwnd: HWND) {
        if !self.open {
            self.flip();
            SetTimer(hwnd, 3, 16, None);
        }
        self.settings.visible = !self.settings.visible;
        self.menu.visible = false;
        self.flyout = false;
    }
    pub unsafe fn settings_click(&mut self, hwnd: HWND, x: i32, y: i32) {
        if x < 342 || x >= 570 {
            return;
        }
        match y {
            31..=59 => self.settings.visible = false,
            62..=89 if (345..569).contains(&x) => self
                .placement
                .set(placement::POSITIONS[((x - 345) / 56) as usize]),
            90..=118 => self.placement.pinned = !self.placement.pinned,
            119..=148 => self.placement.smart = !self.placement.smart,
            149..=179 => {
                self.settings.error = !set_startup(!self.settings.startup);
                self.settings.startup = registered();
            }
            181..=213 if x >= 480 => {
                PostMessageW(hwnd, WM_CLOSE, 0, 0);
            }
            _ => return,
        }
        self.placement.save();
    }
}
