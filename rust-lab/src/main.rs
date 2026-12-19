#![windows_subsystem = "windows"]
mod agents;
mod alerts;
mod dashboard;
mod editor;
mod gpu;
mod hub;
mod motion;
mod theme;
mod warmth;
mod web;
const POINTER_LEAVE: u32 = 0x02a3;
mod icons;
mod media;
mod menu;
mod sound;
mod tail;
mod tray;
mod vector;
mod waveform;
use media::Action;
mod placement;
mod settings;
use placement::Dock;
use std::{
    cell::{Cell, RefCell},
    mem::{size_of, zeroed},
    ptr::{null, null_mut},
    time::{Duration, Instant},
};
use windows_sys::{
    core::w,
    Win32::{
        Foundation::*,
        Graphics::Gdi::*,
        System::{
            LibraryLoader::GetModuleHandleW, SystemInformation::*, Threading::GetSystemTimes,
        },
        UI::{Input::KeyboardAndMouse::*, WindowsAndMessaging::*},
    },
};

const REVEAL: u32 = WM_APP + 4;
const SIDE_W: i32 = 58;
const SIDE_H: i32 = 266;
const WIDTH: i32 = 348;
const HEIGHT: i32 = 60;
#[derive(Copy, Clone, Default)]
struct Sample {
    ticks: Option<(u64, u64)>,
    cpu: Option<u32>,
    ram: Option<u32>,
}
thread_local! { static SAMPLE:Cell<Sample>=Cell::new(Sample::default()); }

fn utilization(old: (u64, u64), now: (u64, u64)) -> Option<u32> {
    let total = now.0.checked_sub(old.0)?;
    let idle = now.1.checked_sub(old.1)?;
    if total == 0 || idle > total {
        return None;
    }
    Some(((total - idle) as f64 * 100.0 / total as f64).round() as u32)
}
fn ticks(t: FILETIME) -> u64 {
    ((t.dwHighDateTime as u64) << 32) | t.dwLowDateTime as u64
}
unsafe fn sample() {
    let mut s = Sample::default();
    let (mut idle, mut kernel, mut user) = (zeroed(), zeroed(), zeroed());
    if GetSystemTimes(&mut idle, &mut kernel, &mut user) != 0 {
        let now = (ticks(kernel) + ticks(user), ticks(idle));
        s.cpu = SAMPLE.get().ticks.and_then(|prev| utilization(prev, now));
        s.ticks = Some(now);
    }
    let mut memory: MEMORYSTATUSEX = zeroed();
    memory.dwLength = size_of::<MEMORYSTATUSEX>() as u32;
    if GlobalMemoryStatusEx(&mut memory) != 0 {
        s.ram = Some(memory.dwMemoryLoad);
    }
    SAMPLE.set(s);
}
unsafe fn label(dc: HDC, x: i32, y: i32, size: i32, color: u32, text: &str) {
    let font = CreateFontW(
        -size,
        0,
        0,
        0,
        400,
        0,
        0,
        0,
        1,
        0,
        0,
        4,
        0,
        if size >= 14 {
            w!("Segoe UI Semibold")
        } else {
            w!("Segoe UI")
        },
    );
    let old = SelectObject(dc, font);
    SetTextColor(dc, color);
    let chars: Vec<u16> = text.encode_utf16().collect();
    TextOutW(dc, x, y, chars.as_ptr(), chars.len() as i32);
    SelectObject(dc, old);
    DeleteObject(font);
}
unsafe fn ring(dc: HDC, x: i32, name: &str, value: Option<u32>) {
    label(dc, x, 15, 10, 0xcac4c1, name);
    label(
        dc,
        x,
        27,
        13,
        0xffffff,
        &value.map_or("—".into(), |n| format!("{n}%")),
    );
}

unsafe fn icon(dc: HDC, x: i32, y: i32, size: i32, code: u16) {
    if icons::draw(dc, x, y, size, code) {
        return;
    }
    let f = CreateFontW(
        -size,
        0,
        0,
        0,
        400,
        0,
        0,
        0,
        1,
        0,
        0,
        4,
        0,
        w!("Segoe MDL2 Assets"),
    );
    let old = SelectObject(dc, f);
    SetTextColor(dc, 0xf6f6f6);
    TextOutW(dc, x, y - size / 2, &code, 1);
    SelectObject(dc, old);
    DeleteObject(f);
}
unsafe fn text(dc: HDC, x: i32, y: i32, width: i32, size: i32, color: u32, value: &str) {
    if value.is_empty() {
        return;
    }
    let font = CreateFontW(
        -size,
        0,
        0,
        0,
        400,
        0,
        0,
        0,
        1,
        0,
        0,
        4,
        0,
        if size >= 14 {
            w!("Segoe UI Semibold")
        } else {
            w!("Segoe UI")
        },
    );
    let old = SelectObject(dc, font);
    SetTextAlign(dc, TA_LEFT);
    SetTextColor(dc, color);
    let mut chars: Vec<u16> = value.encode_utf16().take(512).chain([0]).collect();
    let mut rect = RECT {
        left: x,
        top: y,
        right: x + width,
        bottom: y + size + 8,
    };
    DrawTextW(
        dc,
        chars.as_mut_ptr(),
        -1,
        &mut rect,
        DT_SINGLELINE | DT_END_ELLIPSIS | DT_NOPREFIX,
    );
    SelectObject(dc, old);
    DeleteObject(font);
    SetTextAlign(dc, TA_CENTER);
}
unsafe fn bar(dc: HDC, x: i32, y: i32, width: i32, h: i32, color: u32) {
    let brush = GetStockObject(DC_BRUSH);
    SetDCBrushColor(dc, color);
    FillRect(
        dc,
        &RECT {
            left: x,
            top: y,
            right: x + width,
            bottom: y + h,
        },
        brush,
    );
}
fn stamp(s: f64) -> String {
    let n = s as u64;
    format!("{}:{:02}", n / 60, n % 60)
}
fn fraction(x: i32) -> f64 {
    ((x - 62) as f64 / 200.).clamp(0., 1.)
}
fn volume_at(y: i32) -> f32 {
    ((158 - y) as f32 / 98.).clamp(0., 1.)
}
const FULL: i32 = 590;
const TALL: i32 = 226;
const Y: i32 = 310;
const PALE: u32 = 0xc6ef83;
// A DIB stays selected into its memory DC until the capsule changes size.
// Both are owned by the UI thread and released together.
struct Surface {
    dc: HDC,
    bmp: HBITMAP,
    old: HGDIOBJ,
    bits: *mut u32,
    width: i32,
    height: i32,
}
impl Surface {
    unsafe fn new(screen: HDC, width: i32, height: i32) -> Option<Self> {
        let dc = CreateCompatibleDC(screen);
        if dc.is_null() {
            return None;
        }
        let mut info: BITMAPINFO = zeroed();
        info.bmiHeader = BITMAPINFOHEADER {
            biSize: size_of::<BITMAPINFOHEADER>() as u32,
            biWidth: width,
            biHeight: -height,
            biPlanes: 1,
            biBitCount: 32,
            ..zeroed()
        };
        let mut bits = null_mut();
        let bmp = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &mut bits, null_mut(), 0);
        if bmp.is_null() {
            DeleteDC(dc);
            return None;
        }
        let old = SelectObject(dc, bmp);
        if old.is_null() {
            DeleteObject(bmp);
            DeleteDC(dc);
            return None;
        }
        Some(Self {
            dc,
            bmp,
            old,
            bits: bits.cast(),
            width,
            height,
        })
    }
}
impl Drop for Surface {
    fn drop(&mut self) {
        unsafe {
            SelectObject(self.dc, self.old);
            DeleteObject(self.bmp);
            DeleteDC(self.dc);
        }
    }
}
mod scaling;
struct App {
    tray: Option<tray::Tray>,
    alerts: alerts::Alerts,
    vector: Option<vector::Wave>,
    resized: Option<Surface>,
    settings: settings::Settings,
    surface: Option<Surface>,
    menu: menu::AudioMenu,
    placement: placement::Placement,
    monitor: gpu::Monitor,
    hub: hub::Hub,
    dashboard: dashboard::Dashboard,
    feed: media::Feed,
    sound: Option<media::Sound>,
    track: std::sync::Arc<media::Track>,
    waves: [f32; 50],
    open: bool,
    warmth: warmth::Filter,
    feedback: motion::Feedback,
    anim: f32,
    last: Instant,
    drag: Option<(String, f64)>,
    volume_drag: bool,
    flyout: bool,
    remaining: bool,
    paused_until: Option<Instant>,
    render_second: (u64, u64),
}
impl App {
    fn new() -> Self {
        Self {
            tray: None,
            alerts: alerts::Alerts::new(),
            resized: None,
            vector: if std::env::args().any(|s| s == "--direct2d") {
                unsafe { vector::Wave::create().ok() }
            } else {
                None
            },
            settings: settings::Settings::new(),
            surface: None,
            menu: Default::default(),
            placement: placement::Placement::new(),
            monitor: gpu::Monitor::start(),
            hub: hub::Hub::new(),
            dashboard: Default::default(),
            feed: media::Feed::start(),
            sound: media::Sound::connect().ok(),
            track: Default::default(),
            waves: [0.; 50],
            open: false,
            warmth: Default::default(),
            feedback: Default::default(),
            anim: 0.,
            last: Instant::now(),
            drag: None,
            volume_drag: false,
            flyout: false,
            remaining: false,
            paused_until: None,
            render_second: (u64::MAX, u64::MAX),
        }
    }
    fn flip(&mut self) {
        self.menu.visible = false;
        self.settings.visible = false;
        self.open = !self.open;
        self.feedback = Default::default();
        self.monitor.enable(self.open);
        self.dashboard = Default::default();
        self.dashboard.push(SAMPLE.get());
        self.flyout = false;
        self.last = Instant::now();
    }
    fn tick(&mut self) {
        let now = Instant::now();
        let delta = if self.anim != self.open as u8 as f32 && !motion::enabled() {
            1.
        } else {
            now.duration_since(self.last).as_secs_f32() * motion::rate()
                / if self.open { 0.32 } else { 0.22 }
        };
        self.last = now;
        self.anim = (self.anim + if self.open { delta } else { -delta }).clamp(0., 1.);
        let t = self.feed.current();
        if t.id != self.track.id {
            self.waves.fill(0.);
            self.drag = None;
            self.paused_until = None;
        }
        self.track = t;
        if self.paused_until.is_some_and(|until| now > until) {
            self.drag = None;
            self.paused_until = None;
        }
        if self.track.playing
            && !self.placement.hidden
            && (!self.settings.options.reading || self.open)
        {
            let peak = self.sound.as_ref().map_or(0., |s| s.peak().sqrt());
            self.waves.rotate_left(1);
            self.waves[49] = 0.34 * self.waves[48] + 0.66 * peak;
        }
    }
    fn time_labels(&self) -> (u64, u64) {
        let pos = self.track.position();
        (
            pos as u64,
            if self.remaining {
                (self.track.duration - pos) as u64
            } else {
                0
            },
        )
    }
    unsafe fn paint(&mut self, hwnd: HWND) {
        self.render_second = self.time_labels();
        let a = (self.anim.powi(3) * (10. + self.anim * (-15. + 6. * self.anim))).clamp(0., 1.);
        if self.placement.hidden {
            return;
        }
        let side = self.placement.dock.side();
        let (cw, ch) = if side {
            (SIDE_W, SIDE_H)
        } else {
            (WIDTH, HEIGHT)
        };
        let prefs = self.settings.options;
        let cw = if prefs.reading && !side { 148 } else { cw };
        let extent = if self.open {
            motion::expansion(self.anim)
        } else {
            a
        };
        let a = if self.open && self.anim < 1. {
            extent.min(0.9999)
        } else {
            a
        };
        let width = cw + ((FULL - cw) as f32 * extent) as i32;
        let height = ch + ((TALL - ch) as f32 * extent) as i32;
        let screen = GetDC(null_mut());
        if self
            .surface
            .as_ref()
            .is_none_or(|b| b.width != width || b.height != height)
        {
            self.surface = Surface::new(screen, width, height);
        }
        let Some(surface) = &self.surface else {
            ReleaseDC(null_mut(), screen);
            return;
        };
        let (dc, bits) = (surface.dc, surface.bits);
        bar(dc, 0, 0, width, height, 0x060505);
        SetBkMode(dc, TRANSPARENT as i32);
        SetTextAlign(dc, TA_CENTER);
        self.feedback.draw(dc);
        let time = {
            let mut t = zeroed();
            GetLocalTime(&mut t);
            format!("{:02}:{:02}", t.wHour, t.wMinute)
        };
        let stats = SAMPLE.get();
        let t = &self.track;
        let play = if t.playing { 0xe769 } else { 0xe768 };
        let accent = if prefs.tint == 0 && t.accent != 0 {
            t.accent
        } else {
            settings::COLORS[prefs.tint]
        };
        let notice = self
            .alerts
            .notice
            .as_ref()
            .filter(|_| !prefs.silent() && (a == 1. || a == 0.));
        let has_media = !t.title.is_empty();
        let mut strip = None;
        if a == 0. && notice.is_some() && !side {
            if let Some(n) = notice {
                n.draw(dc, false);
            }
        } else if a < 0.5 && prefs.reading && !side {
            icon(dc, width / 2 - 51, height / 2, 19, 0xe82d);
            label(dc, width / 2 + 9, height / 2 - 15, 22, 0xffdfb7, &time);
        } else if a < 0.5 && prefs.reading && side {
            icon(dc, width / 2, height / 2 - 23, 20, 0xe82d);
            label(dc, width / 2, height / 2 + 4, 13, 0xffdfb7, &time);
        } else if a < 0.5 && side {
            SetViewportOrgEx(dc, 0, (height - TALL) / 2, null_mut());
            let mid = width / 2;
            if t.cover.is_none() {
                icon(dc, mid, 33, 21, 0xe8d6);
            }
            for (y, i) in [(75, 0xe892), (114, play), (153, 0xe893)] {
                icon(dc, mid, y, if y == 114 { 22 } else { 16 }, i);
            }
            if has_media {
                wave(dc, mid - 15, 192, &self.waves, accent);
            } else {
                label(dc, mid, 184, 12, 0xffffff, &time);
            }
        } else if a < 0.5 {
            SetViewportOrgEx(dc, (width - WIDTH) / 2, (height - HEIGHT) / 2, null_mut());
            if has_media {
                if t.cover.is_none() {
                    icon(dc, 34, 30, 21, 0xe8d6);
                }
                text(dc, 62, 10, 107, 15, 0xffffff, &t.title);
                text(dc, 62, 30, 107, 12, 0xc6baba, &t.artist);
                wave(dc, 171, 30, &self.waves, accent);
            } else {
                label(dc, 47, 9, 21, 0xffffff, &time);
                label(dc, 47, 35, 10, PALE, "ISLA LAB");
                ring(dc, 112, "CPU", stats.cpu);
                ring(dc, 168, "RAM", stats.ram);
            }
            for (x, i) in [(223, 0xe892), (265, play), (307, 0xe893)] {
                icon(dc, x, 30, if x == 265 { 23 } else { 18 }, i);
            }
        } else {
            SetViewportOrgEx(dc, (width - FULL) / 2, (height - TALL) / 2, null_mut());
            label(dc, 46, 10, 14, 0xececec, &time);
            self.hub.tabs(
                dc,
                !self.settings.visible && !self.menu.visible,
                notice.is_none(),
                accent,
            );
            icon(dc, 295, 19, 16, 0xe70e);
            if let Some(n) = notice {
                n.draw(dc, true);
            }
            if prefs.silent() {
                icon(dc, 315, 19, 14, if prefs.reading { 0xe82d } else { 0xe708 });
            }
            icon(
                dc,
                508,
                19,
                14,
                if self.placement.pinned {
                    0xe77a
                } else {
                    0xe718
                },
            );
            icon(dc, 551, 19, 18, 0xe713);
            bar(dc, 326, 46, 1, 155, 0x302d2d);

            if t.cover.is_none() {
                settings::rounded(dc, 22, 43, 74, 74, 30, 0x302525);
                icon(dc, 59, 80, 28, 0xe8d6);
            }
            text(
                dc,
                110,
                54,
                202,
                18,
                0xffffff,
                if t.title.is_empty() {
                    "Sin reproducción"
                } else {
                    &t.title
                },
            );
            text(dc, 110, 82, 198, 14, 0xc4baba, &t.artist);
            let pos = self
                .drag
                .as_ref()
                .map_or(t.position(), |(_, f)| f * t.duration);
            let f = if t.duration > 0. {
                pos / t.duration
            } else {
                0.
            };
            let end = if t.failed {
                "Error".into()
            } else if t.duration == 0. {
                "—".into()
            } else if self.remaining {
                format!("−{}", stamp(t.duration - pos))
            } else {
                stamp(t.duration)
            };
            label(dc, 37, 136, 11, 0xd8d1d1, &stamp(pos));
            label(dc, 287, 136, 11, 0xd8d1d1, &end);
            let vector_ok = a == 1.
                && self
                    .vector
                    .as_ref()
                    .is_some_and(|wave| wave.draw(dc, &self.waves, f, accent, t.seekable).is_ok());
            if !vector_ok && a == 1. && !self.flyout {
                strip = Some(f);
            } else if !vector_ok {
                for (i, v) in self.waves.iter().enumerate() {
                    let h = 2 + (v * 10.) as i32;
                    bar(
                        dc,
                        62 + i as i32 * 4,
                        143 - h,
                        3,
                        h * 2,
                        if (i as f64 + 0.5) / 50. <= f {
                            accent
                        } else {
                            0x5e5656
                        },
                    );
                }
                if t.seekable {
                    bar(dc, 61 + (200. * f) as i32, 131, 3, 24, 0xffffff);
                }
            }
            let muted = self.sound.as_ref().is_some_and(|s| s.muted());
            for (x, i) in [
                (47, if muted { 0xe74f } else { 0xe995 }),
                (105, 0xe892),
                (162, play),
                (219, 0xe893),
                (277, 0xe7f5),
            ] {
                icon(dc, x, 188, if x == 162 { 29 } else { 21 }, i);
            }
            if self.settings.visible {
                self.settings
                    .draw(dc, &self.placement, self.alerts.status, &self.feedback);
            } else if self.menu.visible {
                self.menu.draw(dc);
            } else {
                if self.hub.tab == 0 {
                    self.dashboard.draw(dc, stats);
                } else {
                    self.hub.draw(dc, &self.alerts);
                }
            }
            if self.flyout {
                let level = self.sound.as_ref().and_then(|s| s.level());
                let n = (98. * level.unwrap_or(0.)) as i32;
                let brush = GetStockObject(DC_BRUSH);
                SetDCBrushColor(dc, 0x272121);
                let old_brush = SelectObject(dc, brush);
                let old_pen = SelectObject(dc, GetStockObject(NULL_PEN));
                RoundRect(dc, 24, 31, 71, 170, 34, 34);
                SelectObject(dc, old_brush);
                SelectObject(dc, old_pen);
                label(
                    dc,
                    47,
                    37,
                    12,
                    0xffffff,
                    &level.map_or("—".into(), |v| format!("{:.0}%", v * 100.)),
                );
                bar(dc, 44, 60, 6, 98, 0x544747);
                bar(dc, 44, 158 - n, 6, n, accent);
                bar(dc, 40, 156 - n, 14, 4, 0xffffff);
            }
        }
        SetViewportOrgEx(dc, 0, 0, null_mut());
        GdiFlush();
        let pixels = std::slice::from_raw_parts_mut(bits as *mut u32, (width * height) as usize);
        if a == 0. && !side && !has_media && !prefs.reading && notice.is_none() {
            dashboard::Dashboard::compact(pixels, width, height, stats);
        }
        if let Some(progress) = strip {
            waveform::draw(pixels, &self.waves, progress, accent, t.seekable);
        }
        prefs.paint_background(pixels, width, height, false);
        if a >= 0.5 {
            if !self.settings.visible && !self.menu.visible {
                match self.hub.tab {
                    0 => self.dashboard.rings(pixels, width, height, stats),
                    5 => dashboard::Dashboard::draw_rings(
                        pixels,
                        width,
                        height,
                        &self.hub.ai.percentages(),
                    ),
                    _ => {}
                }
            }
            if let Some(art) = &t.cover {
                for y in 0i32..74 {
                    for x in 0i32..74 {
                        if self.flyout && (2..49).contains(&x) {
                            continue;
                        }

                        let xx = 22 + x + (width - FULL) / 2;
                        let yy = 43 + y + (height - TALL) / 2;
                        if (0..width).contains(&xx) && (0..height).contains(&yy) {
                            let a = settings::coverage(x, y, 74, 74, 30);
                            let src = art[(74 * y + x) as usize];
                            let dest = &mut pixels[(yy * width + xx) as usize];
                            if a == 1. {
                                *dest = src;
                            } else if a > 0. {
                                *dest = theme::composite(*dest, src, a);
                            }
                        }
                    }
                }
            }
        }
        if a < 0.5 && !prefs.reading && (side || (has_media && notice.is_none())) {
            if let Some(art) = &t.cover {
                let (left, top) = if side {
                    (width / 2 - 18, 15 + (height - TALL) / 2)
                } else {
                    ((width - WIDTH) / 2 + 16, (height - HEIGHT) / 2 + 12)
                };
                for y in 0..36i32 {
                    for x in 0..36i32 {
                        let a = settings::coverage(x, y, 36, 36, 18);
                        if a > 0. {
                            let dest = &mut pixels[((top + y) * width + left + x) as usize];
                            *dest = theme::composite(
                                *dest,
                                art[((74 * y / 36) * 74 + x * 74 / 36) as usize],
                                a,
                            );
                        }
                    }
                }
            }
        }
        if let Some(n) = notice {
            if !side || a == 1. {
                n.composite(pixels, width, a == 1.);
            } else {
                n.side(pixels, width, height);
            }
        }
        for pixel in pixels.iter_mut() {
            if prefs.skin != 2 || *pixel >> 24 != prefs.opacity as u32 * 255 / 100 {
                *pixel = (*pixel & 0xffffff) | 0xfb000000;
            }
        }
        let r = 28;
        for y in 0..r {
            for x in 0..r {
                let d = ((r - x) as f32 - 0.5).hypot((r - y) as f32 - 0.5);
                let opacity = (r as f32 + 0.5 - d).clamp(0., 1.);
                for xx in [x, width - 1 - x] {
                    for yy in [y, height - 1 - y] {
                        match self.placement.dock {
                            Dock::Top if yy == y => continue,
                            Dock::Left if xx == x => continue,
                            Dock::Right if xx != x => continue,
                            _ => {}
                        }
                        let p = &mut pixels[(yy * width + xx) as usize];
                        *p =
                            u32::from_le_bytes(p.to_le_bytes().map(|c| (c as f32 * opacity) as u8));
                    }
                }
            }
        }
        if side && a < 0.5 {
            let reach = (42. * (1. - 2. * a)) as i32;
            for y in 0..reach {
                let t = (y as f32 + 0.5) / reach as f32;
                let span = width as f32 * (t * t * (3. - 2. * t));
                for x in span as i32..width {
                    let xx = if self.placement.dock == Dock::Right {
                        width - 1 - x
                    } else {
                        x
                    };
                    let alpha = (span - x as f32).clamp(0., 1.);
                    for yy in [y, height - 1 - y] {
                        let pixel = &mut pixels[(yy * width + xx) as usize];
                        *pixel = u32::from_le_bytes(
                            pixel.to_le_bytes().map(|v| (v as f32 * alpha) as u8),
                        );
                    }
                }
            }
        }
        #[cfg(test)]
        if hwnd.is_null() {
            if let Some(path) = std::env::var_os("ISLA_LAB_PREVIEW") {
                let rgba: Vec<u8> = pixels
                    .iter()
                    .flat_map(|p| {
                        let [b, g, r, a] = p.to_le_bytes();
                        [r, g, b, a]
                    })
                    .collect();
                image::save_buffer(
                    path,
                    &rgba,
                    width as u32,
                    height as u32,
                    image::ColorType::Rgba8,
                )
                .unwrap();
            }

            ReleaseDC(null_mut(), screen);
            return;
        }
        let (width, height, dc) = scaling::resize(
            &mut self.resized,
            screen,
            dc,
            pixels,
            width,
            height,
            prefs.scale(),
        );
        self.present(hwnd, screen, dc, width, height);
    }
    // Non-timer events always repaint. During steady playback, only the waveform
    // changes between seconds, as long as the session snapshot stays identical.
    unsafe fn paint_strip(&mut self, hwnd: HWND) -> bool {
        if self.vector.is_some()
            || self.settings.options.scale() != 1.
            || self.placement.hidden
            || self.flyout
            || self.drag.is_some()
            || self.volume_drag
            || !self.track.playing
            || self.anim != 1.
            || !self.open
            || self.track.failed
        {
            return false;
        }
        let Some(s) = self.surface.as_ref() else {
            return false;
        };
        if (s.width, s.height) != (FULL, TALL) {
            return false;
        }
        let t = &self.track;
        let pos = t.position();
        let progress = if t.duration > 0. {
            pos / t.duration
        } else {
            0.
        };
        let tint = self.settings.options.tint;
        let accent = if tint == 0 && t.accent != 0 {
            t.accent
        } else {
            settings::COLORS[tint]
        };
        GdiFlush();
        let pixels = std::slice::from_raw_parts_mut(s.bits, (FULL * TALL) as usize);
        waveform::draw(pixels, &self.waves, progress, accent, t.seekable);
        self.settings
            .options
            .paint_background(pixels, FULL, TALL, true);
        let screen = GetDC(null_mut());
        self.present(hwnd, screen, s.dc, FULL, TALL);
        true
    }
    unsafe fn present(&self, hwnd: HWND, screen: HDC, dc: HDC, width: i32, height: i32) {
        let dest = self.placement.origin(width, height);
        let blend = BLENDFUNCTION {
            BlendOp: AC_SRC_OVER as u8,
            BlendFlags: 0,
            SourceConstantAlpha: 255,
            AlphaFormat: AC_SRC_ALPHA as u8,
        };
        let shown = UpdateLayeredWindow(
            hwnd,
            screen,
            &dest,
            &SIZE {
                cx: width,
                cy: height,
            },
            dc,
            &POINT { x: 0, y: 0 },
            0,
            &blend,
            ULW_ALPHA,
        );
        if shown == 0 {
            PostQuitMessage(4);
        }

        ReleaseDC(null_mut(), screen);
    }
}
unsafe fn wave(dc: HDC, x: i32, y: i32, data: &[f32; 50], accent: u32) {
    for (i, p) in data[42..].iter().enumerate() {
        let h = 2 + (p * 10.) as i32;
        settings::rounded(dc, x + i as i32 * 4, y - h, 3, 2 * h, 3, accent);
    }
}
fn media_key(x: i32) -> Option<u8> {
    match x {
        202..=243 => Some(VK_MEDIA_PREV_TRACK as u8),
        244..=285 => Some(VK_MEDIA_PLAY_PAUSE as u8),
        286..=327 => Some(VK_MEDIA_NEXT_TRACK as u8),
        _ => None,
    }
}

thread_local! {static STATE:RefCell<Option<App>>=const{RefCell::new(None)};}
unsafe fn key(k: u8) {
    keybd_event(k, 0, 0, 0);
    keybd_event(k, 0, KEYEVENTF_KEYUP, 0);
}
unsafe extern "system" fn window(hwnd: HWND, msg: u32, w: WPARAM, l: LPARAM) -> LRESULT {
    if msg >= 0xc000 {
        STATE.with(|cell| {
            if let Ok(slot) = cell.try_borrow() {
                if let Some(tray) = slot.as_ref().and_then(|a| a.tray.as_ref()) {
                    if tray.recreated == msg {
                        tray.add();
                    }
                }
            }
        });
    }
    match msg {
        WM_DROPFILES | WM_RBUTTONUP | REVEAL | tray::CALLBACK => {}
        WM_TIMER if w == 2 => {
            DestroyWindow(hwnd);
            return 0;
        }
        WM_CLOSE if editor::active() => {
            editor::request_close();
            if editor::active() {
                return 0;
            }
            return DefWindowProcW(hwnd, msg, w, l);
        }
        WM_DESTROY => {
            PostQuitMessage(0);
            return 0;
        }
        POINTER_LEAVE | WM_DISPLAYCHANGE | WM_TIMER | WM_LBUTTONDOWN | WM_LBUTTONUP
        | WM_MOUSEMOVE | WM_MOUSEWHEEL | WM_CAPTURECHANGED => {}
        _ => return DefWindowProcW(hwnd, msg, w, l),
    }
    STATE.with(|cell| {
        let Ok(mut state) = cell.try_borrow_mut() else {
            return;
        };
        let Some(app) = state.as_mut() else { return };
        let scale = app.settings.options.scale();
        let x = (l as i16 as f32 / scale).round() as i32;
        let y = ((l >> 16) as i16 as f32 / scale).round() as i32;
        match msg {
            tray::CALLBACK => {
                let opts = &mut app.settings.options;
                let cmd = match l as u32 {
                    WM_LBUTTONUP => 1,
                    WM_RBUTTONUP => tray::menu(hwnd, opts.quiet, opts.reading),
                    _ => return,
                };
                match cmd {
                    1 => {
                        PostMessageW(hwnd, REVEAL, 0, 0);
                    }
                    2 | 3 => {
                        if cmd == 2 {
                            opts.quiet = !opts.quiet;
                        } else {
                            opts.reading = !opts.reading;
                        }
                        opts.save();
                        app.alerts.apply(opts.notifications, opts.silent(), false);
                    }
                    4 => {
                        PostMessageW(hwnd, WM_CLOSE, 0, 0);
                    }
                    _ => return,
                }
            }
            REVEAL => {
                app.placement.grace = Instant::now() + Duration::from_secs(4);
                app.placement.hidden = false;
                ShowWindow(hwnd, SW_SHOWNOACTIVATE);
                if !app.settings.visible {
                    app.show_settings(hwnd);
                }
                SetTimer(hwnd, 3, 16, None);
            }
            WM_DROPFILES => {
                app.hub.receive(w as _);
                if !app.open {
                    app.flip();
                    SetTimer(hwnd, 3, 16, None);
                }
                app.settings.visible = false;
                app.menu.visible = false;
            }
            WM_RBUTTONUP => app.show_settings(hwnd),
            WM_DISPLAYCHANGE => {
                app.warmth.clear();
            }
            WM_TIMER if w == 6 => {
                app.warmth.step(hwnd);
                return;
            }
            WM_TIMER if w == 5 => {
                if !app.hub.moving() && !app.feedback.moving() {
                    KillTimer(hwnd, 5);
                }
            }
            WM_TIMER if w == 4 => {
                let refresh = app.alerts.poll(!app.placement.hidden)
                    | app.hub.tick(
                        app.open
                            && !app.settings.visible
                            && !app.menu.visible
                            && !app.placement.hidden,
                        &mut app.alerts,
                        app.settings.options.silent(),
                    );
                let busy = app.settings.visible
                    || app.menu.visible
                    || app.flyout
                    || app.drag.is_some()
                    || app.volume_drag
                    || (app.anim > 0. && app.anim < 1.);
                if !app.placement.visibility(hwnd, busy) && !refresh {
                    return;
                }
                if app.placement.hidden {
                    KillTimer(hwnd, 3);
                    return;
                }
                if app.open || app.track.playing {
                    SetTimer(hwnd, 3, 100, None);
                }
            }
            WM_TIMER if w == 1 => {
                if app.placement.hidden {
                    return;
                }
                sample();
                if app.open {
                    if let Some(v) = app.monitor.read() {
                        app.dashboard.gpu = v;
                    }
                    app.dashboard.push(SAMPLE.get());
                }
                if !app.volume_drag {
                    app.sound = media::Sound::connect().ok();
                }
                if !app.open && app.anim == 0. {
                    app.tick();
                    if app.track.playing && !app.settings.options.reading {
                        SetTimer(hwnd, 3, 115, None);
                    }
                }
            }
            WM_TIMER => {
                let changed = app.menu.update(&app.feed);
                let was_static = !changed
                    && app.anim == 1.
                    && !app.flyout
                    && !app.track.playing
                    && app.drag.is_none();
                let before = app.track.clone();
                let prev_anim = app.anim;
                let was_dragging = app.drag.is_some();
                app.tick();
                if !changed
                    && prev_anim == 1.
                    && !was_dragging
                    && std::sync::Arc::ptr_eq(&before, &app.track)
                    && app.render_second == app.time_labels()
                    && app.paint_strip(hwnd)
                {
                    return;
                }
                if was_static
                    && app.anim == 1.
                    && before.id == app.track.id
                    && before.failed == app.track.failed
                    && before.seekable == app.track.seekable
                    && before.duration == app.track.duration
                    && (before.position() - app.track.position()).abs() < 0.1
                    && !app.track.playing
                {
                    return;
                }
                if app.anim == 0. && !app.open {
                    if app.track.playing && !app.settings.options.reading {
                        SetTimer(hwnd, 3, 115, None);
                    } else {
                        KillTimer(hwnd, 3);
                    }
                } else if app.anim == 1. && app.open {
                    SetTimer(
                        hwnd,
                        3,
                        if app.track.playing || app.flyout {
                            80
                        } else {
                            300
                        },
                        None,
                    );
                }
                if app.flyout && !app.volume_drag {
                    let mut p = zeroed();
                    GetCursorPos(&mut p);
                    ScreenToClient(hwnd, &mut p);
                    p.x = (p.x as f32 / scale) as i32;
                    p.y = (p.y as f32 / scale) as i32;
                    if !(17..=76).contains(&p.x) || !(26..=214).contains(&p.y) {
                        app.flyout = false;
                    }
                }
            }
            WM_LBUTTONDOWN => {
                if app.anim == 1. && y < 32 && (330..486).contains(&x) {
                    app.settings.visible = false;
                    app.menu.visible = false;
                    app.feedback = Default::default();
                    app.hub.select(((x - 330) / 26) as usize);
                    SetTimer(hwnd, 5, 16, None);
                } else if app.anim == 1. && y < 31 && x >= 530 {
                    app.show_settings(hwnd);
                } else if app.anim == 1. && y < 31 && x >= 487 {
                    app.placement.pinned = !app.placement.pinned;
                    app.placement.save();
                } else if app.anim == 0. || (app.anim == 1. && y < 31) {
                    if app.anim == 0.
                        && !app.settings.options.reading
                        && app.alerts.notice.is_none()
                    {
                        let target = if app.placement.dock.side() {
                            match y - (SIDE_H - TALL) / 2 {
                                57..=94 => 223,
                                95..=133 => 265,
                                134..=171 => 307,
                                _ => 0,
                            }
                        } else {
                            x
                        };
                        if let Some(k) = media_key(target) {
                            app.feed.send(Action::Transport(k));
                            return;
                        }
                    }
                    app.placement.start(hwnd);
                } else if app.anim == 1. {
                    if app.settings.visible && x > 326 {
                        app.settings_click(hwnd, x, y);
                        if !app.settings.visible {
                            app.feedback = Default::default();
                        }
                    } else if app.menu.visible && x > 326 {
                        app.menu.click(&app.feed, x, y);
                    } else if x > 326 && app.hub.tab != 0 {
                        app.hub.click(hwnd, x, y, &mut app.alerts);
                    } else if app.flyout && (21..=73).contains(&x) && (49..=169).contains(&y) {
                        app.volume_drag = true;
                        SetCapture(hwnd);
                        if let Some(sound) = &app.sound {
                            sound.set(volume_at(y));
                        }
                    } else if (125..=160).contains(&y) {
                        if (58..=265).contains(&x) && app.track.seekable {
                            app.paused_until = None;
                            app.drag = Some((app.track.id.clone(), fraction(x)));
                            SetCapture(hwnd);
                        } else if (266..=315).contains(&x) {
                            app.remaining = !app.remaining;
                        }
                    } else if (168..=212).contains(&y) {
                        match x {
                            22..=72 => {
                                if let Some(s) = &app.sound {
                                    s.toggle()
                                }
                            }
                            80..=130 => app.feed.send(Action::Transport(VK_MEDIA_PREV_TRACK as u8)),
                            137..=187 => {
                                app.feed.send(Action::Transport(VK_MEDIA_PLAY_PAUSE as u8))
                            }
                            194..=244 => {
                                app.feed.send(Action::Transport(VK_MEDIA_NEXT_TRACK as u8))
                            }
                            252..=302 => {
                                app.settings.visible = false;
                                app.menu.toggle(&app.feed);
                            }
                            _ => {}
                        }
                    }
                }
            }
            POINTER_LEAVE => {
                app.feedback.hover = None;
                app.feedback.since = None;
            }
            WM_MOUSEMOVE => {
                let repaint = app.point(hwnd, x, y);
                if app.hub.drag.is_some() {
                    app.hub.motion(hwnd, x, y);
                    return;
                }
                if app.placement.drag.is_some() {
                    app.placement.update();
                } else if app.volume_drag {
                    if let Some(s) = &app.sound {
                        s.set(volume_at(y));
                    }
                } else if let Some((_, f)) =
                    app.drag.as_mut().filter(|_| app.paused_until.is_none())
                {
                    *f = fraction(x);
                } else if app.anim == 1.
                    && (22..=72).contains(&x)
                    && (170..=209).contains(&y)
                    && !app.flyout
                {
                    app.flyout = true;
                    SetTimer(hwnd, 3, 80, None);
                } else if !repaint {
                    return;
                }
            }
            WM_MOUSEWHEEL if app.open => {
                if let Some(s) = &app.sound {
                    if let Some(v) = s.level() {
                        s.set(v + (w >> 16) as i16 as f32 / 6000.);
                    }
                }
            }
            WM_LBUTTONUP => {
                if app.hub.drag.take().is_some() {
                    ReleaseCapture();
                    return;
                }
                if app.placement.drag.is_some() {
                    if app
                        .placement
                        .finish(app.open, scale, app.settings.options.reading)
                        && !(app.open && app.placement.pinned)
                    {
                        app.flip();
                        SetTimer(hwnd, 3, 16, None);
                    }
                } else if app.volume_drag {
                    app.volume_drag = false;
                } else if let Some((id, f)) =
                    app.drag.as_mut().filter(|_| app.paused_until.is_none())
                {
                    *f = fraction(x);
                    app.feed.send(Action::Seek(id.clone(), *f));
                    app.paused_until = Some(Instant::now() + Duration::from_millis(700));
                }
                if GetCapture() == hwnd {
                    ReleaseCapture();
                }
            }
            WM_CAPTURECHANGED => {
                app.hub.drag = None;
                app.placement.drag = None;
                app.volume_drag = false;
                if app.paused_until.is_none() {
                    app.drag = None;
                }
            }
            _ => return,
        }
        app.warmth.sync(hwnd, app.settings.options);
        app.paint(hwnd);
    });
    0
}
fn main() {
    unsafe {
        let benchmark = std::env::args().any(|a| a == "--bench");
        let class = if benchmark {
            w!("DDIslandRustLabBench")
        } else {
            w!("DDIslandRustLab04")
        };
        if !benchmark {
            let mutex = windows_sys::Win32::System::Threading::CreateMutexW(
                null(),
                0,
                w!("Local\\DDIslandRustLab04"),
            );
            if mutex.is_null() {
                std::process::exit(5);
            }
            if GetLastError() == ERROR_ALREADY_EXISTS {
                let previous = FindWindowW(class, null());
                if !previous.is_null() {
                    PostMessageW(previous, REVEAL, 0, 0);
                }
                CloseHandle(mutex);
                return;
            }
        }
        let instance = GetModuleHandleW(null());
        let wc = WNDCLASSW {
            lpfnWndProc: Some(window),
            hInstance: instance,
            lpszClassName: class,
            hCursor: LoadCursorW(null_mut(), IDC_ARROW),
            ..zeroed()
        };
        if RegisterClassW(&wc) == 0 {
            std::process::exit(1)
        }
        let hwnd = CreateWindowExW(
            WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
            class,
            w!("Isla Lab"),
            WS_POPUP,
            (GetSystemMetrics(SM_CXSCREEN) - WIDTH) / 2,
            310,
            WIDTH,
            HEIGHT,
            null_mut(),
            null_mut(),
            instance,
            null(),
        );
        if hwnd.is_null() {
            std::process::exit(2)
        }
        windows_sys::Win32::UI::Shell::DragAcceptFiles(hwnd, 1);
        if windows::Win32::System::Ole::OleInitialize(None).is_err()
            || windows::Win32::System::WinRT::RoInitialize(
                windows::Win32::System::WinRT::RO_INIT_SINGLETHREADED,
            )
            .is_err()
        {
            std::process::exit(3)
        }
        let mut app = App::new();
        if !benchmark || std::env::args().any(|arg| arg == "--test-tray") {
            app.tray = Some(tray::Tray::new(hwnd));
            let opts = app.settings.options;
            app.alerts.apply(opts.notifications, opts.silent(), false);
        }
        sample();
        if app.placement.pinned || std::env::args().any(|s| s == "--expanded") {
            app.open = true;
            app.monitor.enable(true);
            app.dashboard.push(SAMPLE.get());
            app.anim = 1.;
            SetTimer(hwnd, 3, 80, None);
        }
        app.warmth.sync(hwnd, app.settings.options);
        app.paint(hwnd);
        STATE.with(|cell| *cell.borrow_mut() = Some(app));
        SetTimer(hwnd, 1, 3000, None);
        SetTimer(hwnd, 4, 200, None);
        if std::env::args().any(|s| s == "--bench") {
            SetTimer(hwnd, 2, 35000, None);
        }
        ShowWindow(hwnd, SW_SHOWNOACTIVATE);
        let mut msg = zeroed();
        while GetMessageW(&mut msg, null_mut(), 0, 0) > 0 {
            if editor::keyboard(&msg) {
                continue;
            }
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
        STATE.with(|cell| {
            cell.borrow_mut().take();
        });
        if msg.wParam != 0 {
            std::process::exit(msg.wParam as i32)
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn cpu() {
        assert_eq!(utilization((10, 5), (110, 80)), Some(25));
        assert_eq!(utilization((5, 2), (5, 2)), None);
        assert_eq!(utilization((5, 2), (10, 8)), None);
    }
    #[test]
    fn timeline() {
        assert_eq!(fraction(62), 0.);
        assert_eq!(fraction(212), 0.75);
        assert_eq!(fraction(112), 0.25);
        assert_eq!(fraction(300), 1.);
        assert_eq!(volume_at(109), 0.5);
        assert_eq!(stamp(125.), "2:05");
    }
    #[test]
    fn expanded_preview() {
        if std::env::var_os("ISLA_LAB_PREVIEW").is_none() {
            return;
        }
        media::init();
        let mut app = App::new();
        app.anim = 1.;
        app.open = true;
        unsafe {
            app.paint(null_mut());
        }
        let track = std::sync::Arc::make_mut(&mut app.track);
        track.title = "Horizonte".into();
        track.accent = 0x94afff;
        track.cover = Some(std::sync::Arc::new(dashboard::demo_cover()));
        for i in 0..20 {
            app.dashboard.gpu = Some((i * 11 % 26) + 7);
            app.dashboard.push(Sample {
                cpu: Some((i * 27 % 46) + 10),
                ram: Some(50 + (i * 7 % 14)),
                ticks: None,
            });
        }
        track.artist = "Isla Lab".into();
        track.duration = 244.;
        track.seekable = true;
        track.playing = true;
        app.drag = Some(("demo".into(), 0.4));
        for (i, v) in app.waves.iter_mut().enumerate() {
            *v = (i as f32 * 0.46).sin().abs();
        }
        SAMPLE.set(Sample {
            cpu: Some(36),
            ram: Some(61),
            ticks: None,
        });
        if std::env::var_os("ISLA_MENU_PREVIEW").is_some() {
            app.menu.demo();
        }
        match std::env::var("ISLA_VIEW").unwrap_or_default().as_str() {
            "idle" => {
                app.open = false;
                app.anim = 0.;
                app.track = Default::default();
            }
            "plain" => {
                let t = std::sync::Arc::make_mut(&mut app.track);
                t.cover = None;
                t.title = "Somebody Else".into();
                t.artist = "The 1975".into();
                t.playing = false;
                t.accent = 0xf5f3f1;
            }
            "hover" => app.feedback.hover = Some((162, 188, 42)),
            "files" => app.hub.demo(1),
            "notes" => app.hub.demo(2),
            "timer" => app.hub.demo(3),
            "history" => {
                app.hub.demo(4);
                app.alerts
                    .history
                    .push_back(("12:42".into(), "Correo".into()));
            }
            "ai" => app.hub.demo(5),
            "example" => {
                app.open = false;
                app.anim = 0.;
                app.alerts.notice = alerts::example();
                assert!(app
                    .alerts
                    .notice
                    .as_ref()
                    .is_some_and(|n| n.pixels.is_some()));
            }
            "design" | "custom" | "amoled" => {
                app.settings.visible = true;
                app.settings.page = 2;
                app.settings.options.skin = match std::env::var("ISLA_VIEW").unwrap().as_str() {
                    "custom" => 3,
                    "amoled" => 1,
                    _ => 2,
                };
            }
            "warm" => {
                app.settings.visible = true;
                app.settings.page = 1;
                app.settings.options.reading = true;
                app.settings.options.warmth = 2;
            }
            "web" => {
                app.hub.demo(4);
                app.hub.history.web = true;
                for name in [
                    "github.com/GianSSource/dd-island",
                    "docs.rs/windows",
                    "example.org/",
                ] {
                    app.hub
                        .history
                        .pages
                        .push_back(("12:42".into(), format!("https://{name}")));
                }
            }
            "style" => {
                app.settings.visible = true;
                app.settings.page = 1;
                app.settings.options.quiet = true;
            }
            "reading" => {
                app.settings.options.reading = true;
                app.anim = 0.;
                app.open = false;
            }
            "notice" => {
                app.anim = 0.;
                app.open = false;
                app.alerts.notice = Some(alerts::Notice {
                    name: "Mensajes".into(),
                    pixels: None,
                    expires: Instant::now() + Duration::from_secs(4),
                });
            }
            "compact" => {
                app.open = false;
                app.anim = 0.;
            }
            "side" => {
                app.open = false;
                app.anim = 0.;
                app.placement.dock = Dock::Left;
            }
            "settings" => {
                app.settings.visible = true;
                app.placement.smart = true;
            }
            _ => {}
        }
        unsafe { app.paint(null_mut()) }
    }
    #[test]
    fn controls() {
        assert_eq!(media_key(112), None);
        assert_eq!(media_key(265), Some(VK_MEDIA_PLAY_PAUSE as u8));
        assert_eq!(media_key(307), Some(VK_MEDIA_NEXT_TRACK as u8));
    }
}
