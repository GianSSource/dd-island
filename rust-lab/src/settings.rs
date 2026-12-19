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
pub const COLORS: [u32; 5] = [PALE, 0xffcb71, 0xffaeba, 0x94afff, 0xac89ff];
#[derive(Clone, Copy)]
pub struct Options {
    pub quiet: bool,
    pub reading: bool,
    pub notifications: bool,
    pub tint: usize,
    pub size: usize,
}
impl Default for Options {
    fn default() -> Self {
        Self {
            quiet: false,
            reading: false,
            notifications: false,
            tint: 0,
            size: 1,
        }
    }
}
impl Options {
    pub fn scale(&self) -> f32 {
        [0.85, 1., 1.15][self.size]
    }
    pub fn silent(&self) -> bool {
        self.quiet || self.reading
    }
    fn file() -> Option<std::path::PathBuf> {
        if cfg!(test) || std::env::args().any(|s| s == "--bench") {
            return None;
        }
        std::env::var_os("LOCALAPPDATA")
            .map(|dir| std::path::PathBuf::from(dir).join("DDIslandLab/options.txt"))
    }
    fn load() -> Self {
        let Some(data) = Self::file().and_then(|file| std::fs::read_to_string(file).ok()) else {
            return Self::default();
        };
        let mut parts = data.trim().split(',');
        Self {
            quiet: parts.next() == Some("1"),
            reading: parts.next() == Some("1"),
            notifications: parts.next() == Some("1"),
            tint: parts
                .next()
                .and_then(|s| s.parse::<usize>().ok())
                .unwrap_or(0)
                .min(4),
            size: parts
                .next()
                .and_then(|s| s.parse::<usize>().ok())
                .unwrap_or(1)
                .min(2),
        }
    }
    pub fn save(&self) {
        if let Some(file) = Self::file() {
            if let Some(dir) = file.parent() {
                let _ = std::fs::create_dir_all(dir);
            }
            let _ = std::fs::write(
                file,
                format!(
                    "{},{},{},{},{}",
                    self.quiet as u8,
                    self.reading as u8,
                    self.notifications as u8,
                    self.tint,
                    self.size
                ),
            );
        }
    }
}
pub struct Settings {
    pub more: bool,
    pub options: Options,
    pub visible: bool,
    startup: bool,
    error: bool,
}
impl Settings {
    pub fn new() -> Self {
        Self {
            more: false,
            options: Options::load(),
            visible: false,
            startup: !cfg!(test) && registered(),
            error: false,
        }
    }
    pub unsafe fn draw(
        &self,
        dc: HDC,
        p: &placement::Placement,
        status: &str,
        feedback: &motion::Feedback,
    ) {
        rounded(dc, 343, 35, 184, 25, 23, 0x201d1d);
        rounded(
            dc,
            if self.more { 415 } else { 345 },
            37,
            if self.more { 110 } else { 70 },
            21,
            20,
            0x413a36,
        );
        for (x, title, selected) in [
            (380, "General", !self.more),
            (470, "Enfoque y estilo", self.more),
        ] {
            label(
                dc,
                x,
                39,
                12,
                if selected { 0xffffff } else { 0xb9b4b4 },
                title,
            );
        }
        icon(dc, 551, 48, 14, 0xe711);
        if self.more {
            let pref = self.options;
            for (i, (name, on)) in [
                ("No molestar", pref.quiet),
                ("Modo lectura", pref.reading),
                ("Avisos de Windows", pref.notifications),
            ]
            .into_iter()
            .enumerate()
            {
                let y = 65 + i as i32 * 26;
                icon(dc, 356, y + 9, 16, [0xe708, 0xe82d, 0xe7ed][i]);
                text(dc, 373, y, 151, 13, 0xf5efef, name);
                rounded(dc, 527, y, 34, 18, 18, if on { 0xf48218 } else { 0x45403f });
                rounded(
                    dc,
                    529 + (16. * feedback.switch(self.more, i, on)).round() as i32,
                    y + 2,
                    14,
                    14,
                    14,
                    0xffffff,
                );
            }
            text(
                dc,
                347,
                139,
                215,
                11,
                0xbeb4b4,
                if !status.is_empty() {
                    status
                } else if pref.silent() {
                    "Avisos de Isla en pausa"
                } else {
                    "Solo nombre e icono"
                },
            );
            text(dc, 347, 161, 68, 12, 0xece7e7, "Color");
            for (i, c) in COLORS.iter().enumerate() {
                let x = 419 + i as i32 * 29;
                if i == pref.tint {
                    rounded(dc, x - 3, 157, 23, 23, 23, 0xffffff);
                    rounded(dc, x - 1, 159, 19, 19, 19, 0x151010);
                }
                rounded(dc, x, 160, 17, 17, 17, *c);
            }
            for (i, title) in ["85 %", "100 %", "115 %"].into_iter().enumerate() {
                let x = 345 + i as i32 * 74;
                rounded(
                    dc,
                    x,
                    186,
                    69,
                    23,
                    10,
                    if pref.size == i { 0x433b24 } else { 0x242020 },
                );
                label(dc, x + 34, 189, 12, 0xffffff, title);
            }
            return;
        }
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
                if active { 0x463e29 } else { 0x211d1d },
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
            icon(dc, 356, y + 9, 16, [0xe718, 0xe70e, 0xe945][i]);
            text(
                dc,
                373,
                y,
                150,
                13,
                if i == 1 && p.pinned {
                    0x918989
                } else {
                    0xf4eded
                },
                name,
            );
            rounded(dc, 527, y, 34, 18, 18, if on { 0xf48218 } else { 0x45403f });
            rounded(
                dc,
                529 + (16. * feedback.switch(self.more, i, on)).round() as i32,
                y + 2,
                14,
                14,
                14,
                0xffffff,
            );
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
                "Rust Lab  0.8.1"
            },
        );
        text(dc, 491, 186, 78, 12, 0xb5a0ff, "Salir de Lab");
    }
}
// Bounded cache of premultiplied rounded rectangles, shared by switches and cards.
type TileKey = (i32, i32, i32, u32);
thread_local! {static TILES:RefCell<Vec<(TileKey,Surface)>>=const{RefCell::new(Vec::new())};}
pub fn coverage(x: i32, y: i32, w: i32, h: i32, d: i32) -> f32 {
    let r = d.min(w).min(h) as f32 * 0.5;
    let dx = (r - x.min(w - 1 - x) as f32 - 0.5).max(0.);
    let dy = (r - y.min(h - 1 - y) as f32 - 0.5).max(0.);
    (r + 0.5 - (dx * dx + dy * dy).sqrt()).clamp(0., 1.)
}
pub unsafe fn rounded(dc: HDC, x: i32, y: i32, width: i32, height: i32, d: i32, color: u32) {
    if width <= 0 || height <= 0 {
        return;
    }
    let key = (width, height, d, color);
    if TILES.with_borrow_mut(|tiles| {
        if !tiles.iter().any(|(k, _)| *k == key) {
            let Some(s) = Surface::new(dc, width, height) else {
                return false;
            };
            let [r, g, b, _] = color.to_le_bytes();
            for j in 0..height {
                for i in 0..width {
                    let a = coverage(i, j, width, height, d);
                    let mix = |v: u8| (a * v as f32).round() as u8;
                    *s.bits.add((j * width + i) as usize) =
                        u32::from_le_bytes([mix(b), mix(g), mix(r), mix(255)]);
                }
            }
            if tiles.len() >= 48 {
                tiles.remove(0);
            }
            tiles.push((key, s));
        }
        let s = &tiles.iter().find(|(k, _)| *k == key).unwrap().1;
        GdiAlphaBlend(
            dc,
            x,
            y,
            width,
            height,
            s.dc,
            0,
            0,
            width,
            height,
            BLENDFUNCTION {
                BlendOp: 0,
                BlendFlags: 0,
                SourceConstantAlpha: 255,
                AlphaFormat: 1,
            },
        ) != 0
    }) {
        return;
    }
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
        self.feedback = Default::default();
        self.settings.visible = !self.settings.visible;
        self.menu.visible = false;
        self.flyout = false;
    }
    pub unsafe fn settings_click(&mut self, hwnd: HWND, x: i32, y: i32) {
        if x < 342 || x >= 570 {
            return;
        }
        let row = match (self.settings.more, y) {
            (true, 61..=137) => Some(((y - 61) / 26) as usize),
            (false, 90..=118) => Some(0),
            (false, 119..=148) => Some(1),
            (false, 149..=179) => Some(2),
            _ => None,
        };
        if let Some(i) = row.filter(|_| motion::enabled()) {
            self.feedback.toggle = Some((self.settings.more, i, Instant::now()));
            SetTimer(hwnd, 5, 16, None);
        }
        match y {
            31..=59 if x >= 534 => self.settings.visible = false,
            31..=59 => self.settings.more = x >= 414,
            _ if self.settings.more => {
                let opts = &mut self.settings.options;
                match y {
                    61..=86 => opts.quiet = !opts.quiet,
                    87..=112 => opts.reading = !opts.reading,
                    113..=137 => opts.notifications = !opts.notifications,
                    156..=181 if (414..559).contains(&x) => opts.tint = ((x - 414) / 29) as usize,
                    185..=212 if (345..567).contains(&x) => opts.size = ((x - 345) / 74) as usize,
                    _ => return,
                }
                if y <= 137 {
                    self.alerts
                        .apply(opts.notifications, opts.silent(), y >= 113);
                }
                opts.save();
                return;
            }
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
