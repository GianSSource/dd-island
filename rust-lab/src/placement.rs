use super::*;
use std::path::PathBuf;

pub struct Placement {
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
fn cursor() -> POINT {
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
        Self {
            file,
            anchor,
            drag: None,
        }
    }
    pub fn origin(&self, w: i32, h: i32) -> POINT {
        clamp(self.anchor, area(self.anchor), w, h)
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
    pub fn finish(&mut self) -> bool {
        let Some((_, _, moved)) = self.drag.take() else {
            return false;
        };
        if moved {
            if let Some(file) = &self.file {
                if let Some(parent) = file.parent() {
                    let _ = std::fs::create_dir_all(parent);
                }
                let _ = std::fs::write(file, format!("{},{}", self.anchor.x, self.anchor.y));
            }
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
