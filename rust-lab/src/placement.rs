use super::*;
use std::path::PathBuf;

#[derive(Clone, Copy, PartialEq, Debug, Default)]
pub enum Dock {
    #[default]
    Free,
    Top,
    Left,
    Right,
}
pub const POSITIONS: [Dock; 4] = [Dock::Free, Dock::Top, Dock::Left, Dock::Right];
impl Dock {
    pub fn side(self) -> bool {
        matches!(self, Self::Left | Self::Right)
    }
    fn snap(area: RECT, r: RECT) -> Self {
        if r.left <= area.left + 14 {
            Self::Left
        } else if r.right >= area.right - 14 {
            Self::Right
        } else if r.top <= area.top + 14 {
            Self::Top
        } else {
            Self::Free
        }
    }
    fn position(self, anchor: POINT, a: RECT, w: i32, h: i32) -> POINT {
        let mut p = clamp(anchor, a, w, h);
        match self {
            Self::Free => {}
            Self::Top => p.y = a.top,
            Self::Left | Self::Right => {
                p.x = if self == Self::Left {
                    a.left
                } else {
                    (a.right - w).max(a.left)
                };
                p.y = (anchor.y - h / 2).clamp(a.top, (a.bottom - h).max(a.top));
            }
        }
        p
    }
}
pub struct Placement {
    pub dock: Dock,
    pub pinned: bool,
    pub smart: bool,
    pub hidden: bool,
    pub grace: Instant,
    // Center of the top edge. Keep this anchor stable through expansion.
    anchor: POINT,
    pub drag: Option<(POINT, POINT, bool)>,
    file: Option<PathBuf>,
}
fn clamp(anchor: POINT, area: RECT, width: i32, height: i32) -> POINT {
    POINT {
        x: (anchor.x - width / 2).clamp(area.left, (area.right - width).max(area.left)),
        y: anchor
            .y
            .clamp(area.top, (area.bottom - height).max(area.top)),
    }
}
fn area(pt: POINT) -> RECT {
    unsafe {
        let mut info = MONITORINFO {
            cbSize: size_of::<MONITORINFO>() as u32,
            ..zeroed()
        };
        if GetMonitorInfoW(MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST), &mut info) != 0 {
            info.rcWork
        } else {
            RECT {
                left: 0,
                top: 0,
                right: GetSystemMetrics(SM_CXSCREEN),
                bottom: GetSystemMetrics(SM_CYSCREEN),
            }
        }
    }
}
pub fn cursor() -> POINT {
    unsafe {
        let mut p = zeroed();
        GetCursorPos(&mut p);
        p
    }
}
impl Placement {
    pub fn new() -> Self {
        let file = if cfg!(test) || std::env::args().any(|a| a == "--bench") {
            None
        } else {
            std::env::var_os("LOCALAPPDATA")
                .map(|dir| PathBuf::from(dir).join("DDIslandLab").join("position.txt"))
        };
        let anchor = file
            .as_ref()
            .and_then(|p| std::fs::read_to_string(p).ok())
            .and_then(|s| {
                let (x, y) = s.trim().split_once(',')?;
                Some(POINT {
                    x: x.parse::<i32>().ok()?.clamp(-100000, 100000),
                    y: y.parse::<i32>().ok()?.clamp(-100000, 100000),
                })
            })
            .unwrap_or_else(|| POINT {
                x: unsafe { GetSystemMetrics(SM_CXSCREEN) } / 2,
                y: Y,
            });
        let prefs = file
            .as_ref()
            .and_then(|p| std::fs::read_to_string(p.with_file_name("layout.txt")).ok())
            .unwrap_or_default();
        let mut parts = prefs.split(',');
        let dock = parts
            .next()
            .and_then(|n| n.parse::<usize>().ok())
            .and_then(|i| POSITIONS.get(i).copied())
            .unwrap_or_default();
        Self {
            dock,
            pinned: parts.next() == Some("1"),
            smart: parts.next() == Some("1"),
            hidden: false,
            grace: Instant::now() + Duration::from_secs(3),
            file,
            anchor,
            drag: None,
        }
    }
    pub fn origin(&self, w: i32, h: i32) -> POINT {
        if self.drag.is_some_and(|(_, _, moved)| moved) {
            clamp(self.anchor, area(self.anchor), w, h)
        } else {
            self.dock.position(self.anchor, area(self.anchor), w, h)
        }
    }
    pub fn save(&self) {
        if let Some(file) = &self.file {
            if let Some(parent) = file.parent() {
                let _ = std::fs::create_dir_all(parent);
            }
            let _ = std::fs::write(file, format!("{},{}", self.anchor.x, self.anchor.y));
            let _ = std::fs::write(
                file.with_file_name("layout.txt"),
                format!(
                    "{},{},{}",
                    self.dock as usize, self.pinned as u8, self.smart as u8
                ),
            );
        }
    }
    pub fn set(&mut self, dock: Dock) {
        let a = area(self.anchor);
        self.dock = dock;
        self.anchor = POINT {
            x: (a.left + a.right) / 2,
            y: if dock.side() {
                (a.top + a.bottom) / 2
            } else if dock == Dock::Top {
                a.top
            } else {
                a.top + 12
            },
        };
        if dock == Dock::Left {
            self.anchor.x = a.left + 1;
        }
        if dock == Dock::Right {
            self.anchor.x = a.right - 1;
        }
        self.save();
    }
    pub fn start(&mut self, hwnd: HWND) {
        let mut r = unsafe { zeroed() };
        unsafe {
            if GetWindowRect(hwnd, &mut r) == 0 {
                return;
            }
            SetCapture(hwnd);
        }
        self.drag = Some((
            cursor(),
            POINT {
                x: (r.left + r.right) / 2,
                y: r.top,
            },
            false,
        ));
    }
    pub fn update(&mut self) {
        if let Some((start, anchor, moved)) = &mut self.drag {
            let now = cursor();
            let (dx, dy) = (now.x - start.x, now.y - start.y);
            *moved |= dx.abs().max(dy.abs()) >= 4;
            if *moved {
                self.anchor = POINT {
                    x: anchor.x + dx,
                    y: anchor.y + dy,
                };
            }
        }
    }
    pub fn finish(&mut self, open: bool, scale: f32, reading: bool) -> bool {
        let Some((_, _, moved)) = self.drag.take() else {
            return false;
        };
        if moved {
            let from_side = !open && self.dock.side();
            let (w, h) = if open {
                (FULL, TALL)
            } else if from_side {
                (SIDE_W, SIDE_H)
            } else {
                (if reading { 148 } else { WIDTH }, HEIGHT)
            };
            let (w, h) = (
                (w as f32 * scale).round() as i32,
                (h as f32 * scale).round() as i32,
            );
            let a = area(self.anchor);
            let r = clamp(self.anchor, a, w, h);
            self.dock = Dock::snap(
                a,
                RECT {
                    left: r.x,
                    right: r.x + w,
                    top: r.y,
                    bottom: r.y + h,
                },
            );
            if self.dock.side() {
                self.anchor.y = r.y + h / 2;
            } else if from_side {
                self.anchor.y = r.y + (h - (HEIGHT as f32 * scale).round() as i32) / 2;
            }
            self.anchor.x = self.anchor.x.clamp(a.left, a.right - 1);
            self.anchor.y = self.anchor.y.clamp(a.top, a.bottom - 1);
            self.save();
        }
        !moved
    }
}
#[test]
fn keeps_window_inside_work_area() {
    let area = RECT {
        left: -1920,
        top: 0,
        right: 0,
        bottom: 1040,
    };
    let pos = clamp(POINT { x: -70, y: 1000 }, area, FULL, TALL);
    assert_eq!(pos.x, -FULL);
    assert_eq!(pos.y, 1040 - TALL);
    let pos = clamp(POINT { x: -1200, y: 70 }, area, WIDTH, HEIGHT);
    assert_eq!(pos.x, -1200 - WIDTH / 2);
}
fn should_hide(smart: bool, pinned: bool, overlap: bool, interacting: bool) -> bool {
    smart && !pinned && overlap && !interacting
}
impl Placement {
    pub unsafe fn visibility(&mut self, hwnd: HWND, busy: bool) -> bool {
        if !self.smart && !self.hidden {
            return false;
        }
        let mut r = zeroed();
        if GetWindowRect(hwnd, &mut r) == 0 {
            return false;
        }
        let now = Instant::now();
        let pt = cursor();
        let hover = pt.x >= r.left && pt.x < r.right && pt.y >= r.top && pt.y < r.bottom;
        if hover || busy || self.drag.is_some() {
            self.grace = now + Duration::from_millis(900);
        }
        let other = GetForegroundWindow();
        let mut ext = zeroed();
        let mut name = [0u16; 64];
        let n = GetClassNameW(other, name.as_mut_ptr(), 64).max(0) as usize;
        let desktop = matches!(
            String::from_utf16_lossy(&name[..n]).as_str(),
            "WorkerW" | "Progman" | "Shell_TrayWnd" | "Shell_SecondaryTrayWnd"
        );
        let overlap = !desktop
            && other != hwnd
            && !other.is_null()
            && IsWindowVisible(other) != 0
            && IsIconic(other) == 0
            && GetWindowRect(other, &mut ext) != 0
            && r.left < ext.right
            && ext.left < r.right
            && r.top < ext.bottom
            && ext.top < r.bottom;
        let hide = should_hide(self.smart, self.pinned, overlap, now < self.grace);
        if hide == self.hidden {
            return false;
        }
        self.hidden = hide;
        ShowWindow(hwnd, if hide { SW_HIDE } else { SW_SHOWNOACTIVATE });
        true
    }
}
#[test]
fn pin_always_wins() {
    assert!(!should_hide(true, true, true, false));
    assert!(should_hide(true, false, true, false));
    assert!(!should_hide(true, false, true, true));
}
#[test]
fn docks_on_secondary_display() {
    let a = RECT {
        left: -1920,
        top: 40,
        right: 0,
        bottom: 1080,
    };
    for dock in [Dock::Left, Dock::Right, Dock::Top] {
        let p = dock.position(POINT { x: -900, y: 500 }, a, WIDTH, HEIGHT);
        assert_eq!(
            Dock::snap(
                a,
                RECT {
                    left: p.x,
                    top: p.y,
                    right: p.x + WIDTH,
                    bottom: p.y + HEIGHT
                }
            ),
            dock
        );
    }
}
