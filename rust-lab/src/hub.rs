use super::*;
use std::{
    fs,
    io::Read,
    os::windows::ffi::OsStringExt,
    path::{Path, PathBuf},
};
use windows_sys::Win32::UI::Shell::{DragFinish, DragQueryFileW, HDROP};
const WHITE: u32 = 0xffffff;
const DIM: u32 = 0xada6a6;
const TITLES: [&str; 6] = [
    "Rendimiento",
    "Archivos",
    "Notas rápidas",
    "Pomodoro",
    "Avisos",
    "Agentes",
];
#[derive(Default)]
pub struct Hub {
    pub tab: usize,
    pub history: web::History,
    slide: Option<(Instant, f32)>,
    pub ai: agents::Monitor,
    files: Vec<PathBuf>,
    page: usize,
    pub drag: Option<(usize, i32, i32)>,
    note: String,
    checked: Option<Instant>,
    error: bool,
    mode: usize,
    seconds: u64,
    end: Option<Instant>,
    done: bool,
}
fn notes_path() -> Option<PathBuf> {
    std::env::var_os("LOCALAPPDATA").map(|p| PathBuf::from(p).join("DDIslandLab").join("Notas.txt"))
}
unsafe fn copy_drag(hwnd: HWND, path: &Path) -> windows::core::Result<()> {
    use windows::Win32::{
        System::{Com::IDataObject, Ole::DROPEFFECT_COPY},
        UI::Shell::*,
    };
    let item: IShellItem =
        SHCreateItemFromParsingName(&windows::core::HSTRING::from(path.as_os_str()), None)?;
    let data: IDataObject = item.BindToHandler(None, &BHID_DataObject)?;
    SHDoDragDrop(
        windows::Win32::Foundation::HWND(hwnd),
        &data,
        None,
        DROPEFFECT_COPY,
    )?;
    Ok(())
}
impl Hub {
    pub fn new() -> Self {
        Self {
            seconds: 1500,
            ..Default::default()
        }
    }
    pub fn select(&mut self, tab: usize) {
        self.slide = motion::enabled().then(|| (Instant::now(), self.position()));
        self.tab = tab;
        self.page = 0;
        self.error = false;
        if tab == 5 {
            self.ai.refresh(false)
        }
        if tab == 2 {
            self.read_note();
        }
    }
    fn read_note(&mut self) {
        self.checked = Some(Instant::now());
        let mut buf = vec![];
        let Some(path) = notes_path() else {
            self.error = true;
            return;
        };
        match fs::File::open(path).and_then(|f| f.take(2048).read_to_end(&mut buf)) {
            Ok(_) => {
                self.note = String::from_utf8_lossy(&buf)
                    .trim_start_matches('\u{feff}')
                    .into();
                self.error = false;
            }
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => self.note.clear(),
            _ => self.error = true,
        }
    }
    unsafe fn edit_note(hwnd: HWND) -> Option<()> {
        if std::env::args().any(|a| a == "--bench") {
            return None;
        }
        editor::open(hwnd, notes_path()?)
    }
    fn add(&mut self, path: PathBuf) {
        self.files.retain(|p| p != &path);
        self.files.insert(0, path);
        self.files.truncate(24);
    }
    pub unsafe fn receive(&mut self, h: HDROP) {
        for i in (0..DragQueryFileW(h, u32::MAX, null_mut(), 0).min(24)).rev() {
            let len = DragQueryFileW(h, i, null_mut(), 0);
            if len == 0 || len > 32767 {
                continue;
            }
            let mut path = vec![0; len as usize + 1];
            if DragQueryFileW(h, i, path.as_mut_ptr(), len + 1) == len {
                self.add(std::ffi::OsString::from_wide(&path[..len as usize]).into());
            }
        }
        DragFinish(h);
        self.select(1);
    }
    pub unsafe fn motion(&mut self, hwnd: HWND, x: i32, y: i32) {
        if let Some((i, a, b)) = self.drag {
            if (x - a).abs().max((y - b).abs()) >= 5 {
                self.drag = None;
                ReleaseCapture();
                self.error = copy_drag(hwnd, &self.files[i]).is_err();
            }
        }
    }
    fn reset(&mut self) {
        self.end = None;
        self.seconds = [1500, 300, 900][self.mode];
        self.done = false;
    }
    fn remaining(end: Instant) -> u64 {
        end.saturating_duration_since(Instant::now())
            .as_millis()
            .div_ceil(1000) as u64
    }
    fn timer(&self) -> String {
        format!("{:02}:{:02}", self.seconds / 60, self.seconds % 60)
    }
    pub fn tick(&mut self, visible: bool, alerts: &mut alerts::Alerts, silent: bool) -> bool {
        let mut changed = self.history.poll();
        if changed && self.tab == 4 && self.history.web {
            self.page = 0;
        }
        if self.tab == 4 && !self.history.web {
            self.page = self.page.min(alerts.history.len().saturating_sub(1) / 3);
        }
        if visible && self.tab == 5 {
            self.ai.refresh(false);
            changed = self.ai.poll();
        }
        if visible && self.tab == 2 && self.checked.is_none_or(|t| t.elapsed().as_secs() >= 2) {
            let prev = self.note.clone();
            self.read_note();
            changed = prev != self.note;
        }
        if let Some(end) = self.end {
            let left = Self::remaining(end);
            changed |= visible && left != self.seconds;
            self.seconds = left;
            if left == 0 {
                self.end = None;
                self.done = true;
                changed = true;
                if !silent {
                    alerts.notice = Some(alerts::Notice {
                        name: if self.mode == 0 {
                            "Enfoque completado"
                        } else {
                            "Descanso completado"
                        }
                        .into(),
                        pixels: None,
                        expires: Instant::now() + Duration::from_secs(5),
                    });
                }
            }
        }
        changed
    }
    fn position(&self) -> f32 {
        let end = self.tab as f32;
        let Some((start, x)) = self.slide else {
            return end;
        };
        end + (x - end) * (1. - motion::elapsed(start) / 0.17).clamp(0., 1.).powi(3)
    }
    pub fn moving(&self) -> bool {
        self.slide
            .is_some_and(|(start, _)| motion::elapsed(start) < 0.17)
    }
    pub unsafe fn tabs(&self, dc: HDC, active: bool, free: bool, accent: u32) {
        if active {
            let x = 343 + (self.position() * 26.).round() as i32;
            settings::rounded(dc, x - 12, 7, 24, 24, 16, 0x322b29);
            settings::rounded(dc, x - 6, 30, 12, 3, 3, accent);
        }

        if free && self.end.is_some() {
            label(dc, 170, 10, 14, PALE, &self.timer());
        }
        for (i, g) in [0xe9d9, 0xe8b7, 0xe70b, 0xe916, 0xe7ed, 0xe945]
            .into_iter()
            .enumerate()
        {
            let x = 343 + i as i32 * 26;

            icon(dc, x, 19, 16, g);
        }
    }
    pub unsafe fn draw(&self, dc: HDC, alerts: &alerts::Alerts) {
        if self.tab == 5 {
            return self.ai.draw(dc);
        }
        if self.tab == 4 {
            for (i, title) in ["Avisos", "Navegación"].iter().enumerate() {
                let x = 344 + 84 * i as i32;
                if self.history.web == (i == 1) {
                    settings::rounded(dc, x, 41, 83, 23, 16, 0x40352e);
                }
                label(dc, x + 41, 44, 12, WHITE, title);
            }
            if self.history.web {
                label(
                    dc,
                    544,
                    45,
                    11,
                    PALE,
                    if self.history.waiting() {
                        "Cancelar"
                    } else {
                        "Recibir"
                    },
                );
            }
        } else {
            label(dc, 457, 45, 15, WHITE, TITLES[self.tab]);
        }
        match self.tab {
            1 | 4 => {
                let files = self.tab == 1;
                let rows = if self.history.web {
                    &self.history.pages
                } else {
                    &alerts.history
                };
                let count = if files { self.files.len() } else { rows.len() };
                if !files && self.history.web && (count == 0 || self.history.waiting()) {
                    icon(dc, 457, 102, 24, 0xe8b7);
                    label(
                        dc,
                        457,
                        126,
                        13,
                        WHITE,
                        if self.history.status.is_empty() {
                            "Sin páginas importadas"
                        } else {
                            self.history.status
                        },
                    );
                    label(
                        dc,
                        457,
                        150,
                        11,
                        DIM,
                        if self.history.waiting() {
                            "Isla · Importar últimas páginas"
                        } else {
                            "Pulsa Recibir y abre la extensión Isla"
                        },
                    );
                } else if count == 0 {
                    icon(dc, 457, 107, 26, if files { 0xe896 } else { 0xe7ed });
                    label(
                        dc,
                        457,
                        134,
                        13,
                        DIM,
                        if files {
                            "Arrastra archivos a la isla"
                        } else if !alerts.status.is_empty() {
                            alerts.status
                        } else {
                            "Sin avisos recientes"
                        },
                    );
                } else {
                    for (j, i) in (self.page * 3..count).take(3).enumerate() {
                        let y = 72 + 36 * j as i32;
                        settings::rounded(dc, 343, y, 228, 31, 16, 0x242120);
                        if files {
                            let p = &self.files[i];
                            icon(dc, 360, y + 16, 14, 0xe8a5);
                            text(
                                dc,
                                377,
                                y + 6,
                                159,
                                13,
                                WHITE,
                                &p.file_name().unwrap_or(p.as_os_str()).to_string_lossy(),
                            );
                            icon(dc, 554, y + 16, 12, 0xe711);
                        } else {
                            let (time, name) = &rows[i];
                            label(dc, 370, y + 7, 12, PALE, time);
                            let display = if self.history.web {
                                name.split_once("://")
                                    .map_or(name.as_str(), |(_, rest)| rest)
                            } else {
                                name
                            };
                            text(dc, 401, y + 6, 161, 13, WHITE, display);
                        }
                    }
                    icon(dc, 356, 196, 12, 0xe76b);
                    icon(dc, 558, 196, 12, 0xe76c);
                    label(
                        dc,
                        457,
                        187,
                        12,
                        PALE,
                        &format!(
                            "{}/{}  ·  {}",
                            self.page + 1,
                            count.div_ceil(3),
                            if !files {
                                "Limpiar"
                            } else if self.error {
                                "Error al copiar"
                            } else {
                                "Arrastra para copiar"
                            }
                        ),
                    );
                }
            }
            2 => {
                if self.note.trim().is_empty() {
                    label(dc, 457, 113, 13, DIM, "Escribe tu primera nota");
                }
                for (i, line) in self.note.lines().take(5).enumerate() {
                    text(dc, 350, 70 + i as i32 * 21, 215, 13, WHITE, line);
                }
                label(
                    dc,
                    457,
                    186,
                    13,
                    PALE,
                    if self.error {
                        "Error al abrir notas"
                    } else {
                        "Editar nota"
                    },
                );
            }
            3 => {
                for (i, s) in ["Enfoque", "Corto", "Largo"].iter().enumerate() {
                    label(
                        dc,
                        381 + i as i32 * 76,
                        77,
                        13,
                        if i == self.mode { PALE } else { DIM },
                        s,
                    );
                }
                label(dc, 457, 103, 43, WHITE, &self.timer());
                settings::rounded(dc, 354, 166, 106, 34, 29, 0x393a2b);
                label(
                    dc,
                    407,
                    174,
                    14,
                    PALE,
                    if self.end.is_some() {
                        "Pausar"
                    } else if self.done {
                        "Repetir"
                    } else {
                        "Iniciar"
                    },
                );
                label(dc, 516, 174, 14, DIM, "Reiniciar");
            }
            _ => {}
        }
    }
    pub unsafe fn click(&mut self, hwnd: HWND, x: i32, y: i32, alerts: &mut alerts::Alerts) {
        match self.tab {
            1 | 4 => {
                let files = self.tab == 1;
                let rows = if self.history.web {
                    &self.history.pages
                } else {
                    &alerts.history
                };
                let count = if files { self.files.len() } else { rows.len() };
                if !files && (38..=68).contains(&y) {
                    if x < 512 {
                        self.history.web = x >= 428;
                        self.page = 0;
                    } else if self.history.web {
                        self.history.toggle();
                    }
                } else if !files && self.history.web && self.history.waiting() {
                    return;
                } else if (181..214).contains(&y) {
                    if x < 388 {
                        self.page = self.page.saturating_sub(1)
                    } else if x > 525 {
                        if (self.page + 1) * 3 < count {
                            self.page += 1
                        }
                    } else if !files {
                        if self.history.web {
                            self.history.pages.clear();
                            self.history.status = "";
                        } else {
                            alerts.history.clear();
                        }
                        self.page = 0
                    }
                } else if !files
                    && self.history.web
                    && (343..571).contains(&x)
                    && (72..180).contains(&y)
                    && (y - 72) % 36 < 31
                {
                    self.history
                        .visit(hwnd, self.page * 3 + (y - 72) as usize / 36);
                } else if files && (72..180).contains(&y) && (y - 72) % 36 < 31 {
                    let i = self.page * 3 + (y - 72) as usize / 36;
                    if i < count {
                        if x >= 540 {
                            self.files.remove(i);
                            self.page = self.page.min(self.files.len().saturating_sub(1) / 3);
                        } else {
                            self.drag = Some((i, x, y));
                            SetCapture(hwnd);
                        }
                    }
                }
            }
            2 if y >= 175 => self.error = Self::edit_note(hwnd).is_none(),
            3 if (68..102).contains(&y) => {
                let m = ((x - 343) / 76).clamp(0, 2) as usize;
                if m != self.mode {
                    self.mode = m;
                    self.reset();
                }
            }
            3 if (165..204).contains(&y) => {
                if x > 465 {
                    self.reset()
                } else if let Some(end) = self.end.take() {
                    self.seconds = Self::remaining(end);
                } else {
                    if self.seconds == 0 {
                        self.reset()
                    }
                    self.end = Some(Instant::now() + Duration::from_secs(self.seconds));
                }
            }
            5 if y < 76 => self.ai.index = (self.ai.index + if x < 457 { 7 } else { 1 }) % 8,
            5 if y >= 170 => self.ai.refresh(true),
            _ => {}
        }
    }
    #[cfg(test)]
    pub fn demo(&mut self, i: usize) {
        self.tab = i;
        self.ai.data[0] = agents::Usage {
            left: [Some(77), Some(54)],
            tokens: Some(18420),
            expires: [u64::MAX; 2],
        };
        self.note = "Revisar la mezcla final\nEnviar las portadas el viernes".into();
        for p in ["Portada.png", "Propuesta.pdf", "Demo.wav"] {
            self.add(p.into())
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn bounded_shelf() {
        let mut h = Hub::new();
        for i in 0..30 {
            h.add(i.to_string().into())
        }
        h.add("17".into());
        assert_eq!(h.files.len(), 24);
        assert_eq!(h.files[0], Path::new("17"));
    }
    #[test]
    fn timer_once() {
        let mut h = Hub::new();
        let mut a = alerts::Alerts::new();
        h.end = Some(Instant::now());
        assert!(h.tick(false, &mut a, true));
        assert!(h.done && a.notice.is_none());
        assert!(!h.tick(true, &mut a, false));
        h.mode = 1;
        h.reset();
        assert_eq!(h.seconds, 300);
    }
}
