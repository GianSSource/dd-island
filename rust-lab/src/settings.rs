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
    pub skin: usize,
    pub custom: u32,
    pub speed: usize,
    pub opacity: u8,
    pub warmth: usize,
}
impl Default for Options {
    fn default() -> Self {
        Self {
            quiet: false,
            reading: false,
            notifications: false,
            tint: 0,
            size: 1,
            skin: 0,
            custom: 0x783a57,
            speed: 2,
            opacity: 90,
            warmth: 0,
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
        Self::parse(&data)
    }
    fn parse(data: &str) -> Self {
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
            skin: parts
                .next()
                .and_then(|v| v.parse().ok())
                .filter(|n| *n < 4)
                .unwrap_or(0),
            custom: parts
                .next()
                .and_then(|v| v.parse().ok())
                .filter(|n| *n <= 0xffffff)
                .unwrap_or(0x783a57),
            speed: parts
                .next()
                .and_then(|v| v.parse().ok())
                .filter(|n| *n < 4)
                .unwrap_or(2),
            opacity: parts
                .next()
                .and_then(|v| v.parse().ok())
                .filter(|n| [75, 90, 100].contains(n))
                .unwrap_or(90),
            warmth: parts
                .next()
                .and_then(|v| v.parse().ok())
                .filter(|n| *n < 4)
                .unwrap_or(0),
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
                    "{},{},{},{},{},{},{},{},{},{}",
                    self.quiet as u8,
                    self.reading as u8,
                    self.notifications as u8,
                    self.tint,
                    self.size,
                    self.skin,
                    self.custom,
                    self.speed,
                    self.opacity,
                    self.warmth
                ),
            );
        }
    }
}
unsafe fn choices(dc: HDC, y: i32, names: &[&str], selected: usize) {
    for (i, title) in names.iter().enumerate() {
        let x = 345 + i as i32 * 56;
        let active = i == selected;
        rounded(
            dc,
            x,
            y,
            53,
            25,
            15,
            if active { 0x463e29 } else { 0x242020 },
        );
        label(
            dc,
            x + 26,
            y + 4,
            12,
            if active { PALE } else { 0xffffff },
            title,
        );
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn previous_preferences() {
        let old = Options::parse("1,0,1,3,2");
        assert!(old.quiet && old.notifications && !old.reading);
        assert_eq!(
            (old.tint, old.size, old.skin, old.speed, old.opacity),
            (3, 2, 0, 2, 90)
        );
        let new = Options::parse("0,1,0,4,0,3,12345,1,75");
        assert_eq!(
            (new.skin, new.custom, new.speed, new.opacity),
            (3, 12345, 1, 75)
        );
    }
    #[test]
    fn invalid_theme_values() {
        let o = Options::parse("0,0,0,0,1,75,4294967295,9,10");
        assert_eq!((o.skin, o.speed, o.opacity), (0, 2, 90));
    }
}
pub struct Settings {
    pub page: usize,
    pub options: Options,
    pub visible: bool,
    startup: bool,
    error: bool,
}
impl Settings {
    pub fn new() -> Self {
        Self {
            page: 0,
            options: {
                let opts = Options::load();
                motion::set_speed(opts.speed);
                opts
            },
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
        rounded(dc, 343, 35, 190, 25, 23, 0x201d1d);
        for (i, title) in ["General", "Enfoque", "Diseño"].iter().enumerate() {
            let x = 345 + i as i32 * 62;
            let active = self.page == i;
            if active {
                rounded(dc, x, 37, 62, 21, 20, 0x413a36);
            }
            label(
                dc,
                x + 31,
                39,
                12,
                if active { 0xffffff } else { 0xb9b4b4 },
                title,
            );
        }
        icon(dc, 551, 48, 14, 0xe711);
        if self.page == 1 {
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
                    529 + (16. * feedback.switch(self.page == 1, i, on)).round() as i32,
                    y + 2,
                    14,
                    14,
                    14,
                    0xffffff,
                );
            }
            if pref.reading {
                label(dc, 378, 140, 11, 0xded9d7, "Calidez");
                for (i, v) in ["No", "1", "2", "3"].iter().enumerate() {
                    let x = 415 + 38 * i as i32;
                    rounded(
                        dc,
                        x,
                        138,
                        34,
                        18,
                        12,
                        if i == pref.warmth { 0x304466 } else { 0x242020 },
                    );
                    label(
                        dc,
                        x + 17,
                        139,
                        11,
                        if i == pref.warmth { 0x99ceff } else { 0xffffff },
                        v,
                    );
                }
            } else {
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
            }
            text(dc, 347, 160, 216, 12, 0xbeb4b4, "Animaciones");
            choices(
                dc,
                182,
                &["Ninguna", "Lenta", "Normal", "Rápida"],
                pref.speed,
            );
            return;
        }
        if self.page == 2 {
            let pref = self.options;
            for (i, title) in ["Clásico", "AMOLED", "Cristal", "Personal"]
                .iter()
                .enumerate()
            {
                let x = 345 + 56 * i as i32;
                let active = pref.skin == i;
                rounded(dc, x, 66, 53, 51, 18, if active { PALE } else { 0x413a36 });
                rounded(dc, x + 1, 67, 51, 49, 17, 0x201d1d);
                let mut sample = pref;
                sample.skin = i;
                rounded(dc, x + 5, 71, 43, 22, 12, sample.swatch());
                if active {
                    icon(dc, x + 26, 82, 14, 0xe73e);
                }
                label(
                    dc,
                    x + 26,
                    96,
                    11,
                    if active { PALE } else { 0xffffff },
                    title,
                );
            }
            match pref.skin {
                2 => {
                    text(dc, 347, 127, 72, 12, 0xded9d7, "Opacidad");
                    for (i, v) in [75, 90, 100].iter().enumerate() {
                        let x = 422 + 48 * i as i32;
                        rounded(
                            dc,
                            x,
                            124,
                            44,
                            22,
                            14,
                            if *v == pref.opacity {
                                0x463e29
                            } else {
                                0x242020
                            },
                        );
                        label(dc, x + 22, 127, 12, 0xffffff, &format!("{v}%"));
                    }
                }
                3 => {
                    rounded(dc, 345, 124, 219, 23, 15, 0x242020);
                    label(dc, 455, 127, 12, PALE, "Elegir color de fondo…");
                }
                _ => label(
                    dc,
                    455,
                    128,
                    12,
                    0xc5bdbd,
                    if pref.skin == 0 {
                        "Fondo original de Isla"
                    } else {
                        "Negro puro"
                    },
                ),
            }
            text(dc, 347, 161, 68, 12, 0xece7e7, "Onda");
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
                529 + (16. * feedback.switch(self.page == 1, i, on)).round() as i32,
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
                "Rust Lab  0.9.0"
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
        let row = match (self.settings.page, y) {
            (1, 61..=137) => Some(((y - 61) / 26) as usize),
            (0, 90..=118) => Some(0),
            (0, 119..=148) => Some(1),
            (0, 149..=179) => Some(2),
            _ => None,
        };
        if let Some(i) = row.filter(|_| motion::enabled()) {
            self.feedback.toggle = Some((self.settings.page == 1, i, Instant::now()));
            SetTimer(hwnd, 5, 16, None);
        }
        match y {
            31..=59 if x >= 534 => self.settings.visible = false,
            31..=59 => {
                self.settings.page = ((x - 345) / 62).clamp(0, 2) as usize;
                self.feedback = Default::default();
                return;
            }
            _ if self.settings.page == 2 => {
                let opts = &mut self.settings.options;
                match y {
                    65..=118 if (345..569).contains(&x) => opts.skin = ((x - 345) / 56) as usize,
                    123..=148 if opts.skin == 2 && (422..566).contains(&x) => {
                        opts.opacity = [75, 90, 100][((x - 422) / 48) as usize]
                    }
                    123..=148 if opts.skin == 3 => {
                        if let Some(value) = theme::pick(hwnd, opts.custom) {
                            opts.custom = value
                        } else {
                            return;
                        }
                    }
                    156..=181 if (414..559).contains(&x) => opts.tint = ((x - 414) / 29) as usize,
                    185..=212 if (345..567).contains(&x) => opts.size = ((x - 345) / 74) as usize,
                    _ => return,
                }
                opts.save();
                return;
            }
            _ if self.settings.page == 1 => {
                let opts = &mut self.settings.options;
                match y {
                    61..=86 => opts.quiet = !opts.quiet,
                    87..=112 => opts.reading = !opts.reading,
                    113..=137 => opts.notifications = !opts.notifications,
                    138..=157 if opts.reading && (415..567).contains(&x) => {
                        opts.warmth = ((x - 415) / 38) as usize
                    }
                    180..=210 if (345..569).contains(&x) => {
                        opts.speed = ((x - 345) / 56) as usize;
                        motion::set_speed(opts.speed);
                        self.feedback = Default::default();
                    }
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
