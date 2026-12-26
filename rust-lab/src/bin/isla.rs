#![windows_subsystem = "windows"]
#[allow(dead_code, unused_imports)]
#[path = "../media.rs"]
mod media;
#[allow(dead_code)]
#[path = "../sound.rs"]
mod sound;
#[allow(dead_code)]
#[path = "../tray.rs"]
mod tray;
use std::{
    fs::File,
    io::{Read, Seek, SeekFrom},
    mem::{size_of, zeroed},
    process::Command,
    ptr::{null, null_mut},
    time::{Duration, Instant},
};
use windows_sys::Win32::System::Power::*;
use windows_sys::{
    core::w,
    Win32::{
        Foundation::*,
        Graphics::Gdi::*,
        System::{
            LibraryLoader::GetModuleHandleW, Registry::*, SystemInformation::*, Threading::*,
        },
        UI::{Input::KeyboardAndMouse::*, WindowsAndMessaging::*},
    },
};
const W: usize = 264;
const H: usize = 54;
const FRAME: usize = W * H * 4;
unsafe fn key(k: u8) {
    keybd_event(k, 0, 0, 0);
    keybd_event(k, 0, KEYEVENTF_KEYUP, 0);
}
fn sibling(s: &str) -> std::path::PathBuf {
    std::env::current_exe().unwrap().with_file_name(s)
}
fn layer(f: &mut File, offset: usize, n: usize) -> std::io::Result<Vec<u8>> {
    let mut pixels = vec![0; n];
    f.seek(SeekFrom::Start(offset as u64))?;
    f.read_exact(&mut pixels)?;
    Ok(pixels)
}
fn render(
    f: &mut File,
    shape: usize,
    track: &media::Track,
    minute: usize,
    status: usize,
) -> std::io::Result<Vec<u8>> {
    let mode = if track.cover.is_some() {
        2
    } else if !track.title.is_empty() {
        1
    } else {
        0
    };
    let mut p = layer(f, (shape * 3 + mode) * FRAME, FRAME)?;
    let top = 8 + 10 * shape;
    for (x, width, offset) in [
        (
            49 + if mode == 0 {
                18
            } else if mode == 2 {
                30
            } else {
                0
            },
            40,
            6 * FRAME + minute * 40 * 96,
        ),
        (
            170 - if mode == 0 { 18 } else { 0 },
            64,
            6 * FRAME + 1440 * 40 * 96 + status * 64 * 96,
        ),
    ] {
        let data = layer(f, offset, width * 96)?;
        for (y, row) in data.chunks_exact(width * 4).enumerate() {
            let i = ((top + y) * W + x) * 4;
            p[i..i + row.len()].copy_from_slice(row);
        }
    }
    if let Some(rgb) = &track.cover {
        for y in 0..25usize {
            for x in 0..25usize {
                let dx = x.abs_diff(12).saturating_sub(6);
                let dy = y.abs_diff(12).saturating_sub(6);
                let a = (6.5 - ((dx * dx + dy * dy) as f32).sqrt()).clamp(0., 1.);
                let i = ((top + y) * W + 34 + x) * 4;
                let c = rgb[((2 * y + 1) * 74 / 50) * 74 + (2 * x + 1) * 74 / 50].to_le_bytes();
                for k in 0..3 {
                    p[i + k] = (p[i + k] as f32 * (1. - a) + c[k] as f32 * a) as u8;
                }
            }
        }
    }
    Ok(p)
}
fn wave(p: &mut [u8], shape: usize, level: f32, t: f32, accent: u32) {
    for b in 0..6 {
        let h = (level.sqrt() * (4. + 5. * (t + b as f32 * 0.9).sin().abs())) as usize;
        for y in 19 + 10 * shape - h..21 + 10 * shape + h {
            for x in 135 + 4 * b..137 + 4 * b {
                let i = (y * W + x) * 4;
                let c = if accent == 0 {
                    0xc5b8ff
                } else {
                    accent.swap_bytes() >> 8
                };
                p[i..i + 4].copy_from_slice(&(0xff000000 | c).to_le_bytes());
            }
        }
    }
}
unsafe fn setting(name: &str, default: u32) -> u32 {
    let key: Vec<_> = name.encode_utf16().chain([0]).collect();
    let mut v = 0u32;
    if RegGetValueW(
        HKEY_CURRENT_USER,
        w!("Software\\DDIsland"),
        key.as_ptr(),
        RRF_RT_REG_DWORD,
        null_mut(),
        (&mut v as *mut u32).cast(),
        &mut 4,
    ) == 0
    {
        v
    } else {
        default
    }
}
unsafe fn paint(hwnd: HWND, p: &[u8], position: i32) {
    let mut area: RECT = zeroed();
    SystemParametersInfoW(SPI_GETWORKAREA, 0, (&mut area as *mut RECT).cast(), 0);
    let pos = POINT {
        x: area.left + (area.right - area.left - 660) * position / 2 + 198,
        y: area.top,
    };
    let size = SIZE {
        cx: W as i32,
        cy: H as i32,
    };
    let mut info: BITMAPINFO = zeroed();
    info.bmiHeader.biSize = size_of::<BITMAPINFOHEADER>() as u32;
    info.bmiHeader.biWidth = size.cx;
    info.bmiHeader.biHeight = -size.cy;
    info.bmiHeader.biPlanes = 1;
    info.bmiHeader.biBitCount = 32;
    let dc = CreateCompatibleDC(null_mut());
    let mut bits = null_mut();
    let bmp = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &mut bits, null_mut(), 0);
    if !bits.is_null() {
        std::ptr::copy_nonoverlapping(p.as_ptr(), bits.cast(), FRAME);
        let old = SelectObject(dc, bmp);
        let blend = BLENDFUNCTION {
            BlendOp: 0,
            BlendFlags: 0,
            SourceConstantAlpha: 255,
            AlphaFormat: 1,
        };
        UpdateLayeredWindow(
            hwnd,
            null_mut(),
            &pos,
            &size,
            dc,
            &POINT { x: 0, y: 0 },
            0,
            &blend,
            ULW_ALPHA,
        );
        SelectObject(dc, old);
    }
    DeleteObject(bmp);
    DeleteDC(dc);
}
fn launch(arg: &str) -> bool {
    let mut cmd = Command::new(sibling("Isla-WPF.exe"));
    if !arg.is_empty() {
        cmd.arg(arg);
    }
    cmd.spawn().is_ok()
}
unsafe extern "system" fn proc(hwnd: HWND, msg: u32, w: WPARAM, l: LPARAM) -> LRESULT {
    match msg {
        WM_CLOSE => PostQuitMessage(0),
        WM_LBUTTONUP => PostQuitMessage(1),
        WM_RBUTTONUP => PostQuitMessage(2),
        tray::CALLBACK => match l as u32 {
            WM_LBUTTONUP => PostQuitMessage(1),
            WM_RBUTTONUP => {
                let m = CreatePopupMenu();
                AppendMenuW(m, MF_STRING, 2, w!("Ajustes"));
                AppendMenuW(m, MF_STRING, 3, w!("Salir de Isla"));
                let mut pt = zeroed();
                GetCursorPos(&mut pt);
                SetForegroundWindow(hwnd);
                let id = TrackPopupMenu(
                    m,
                    TPM_RETURNCMD | TPM_RIGHTBUTTON,
                    pt.x,
                    pt.y,
                    0,
                    hwnd,
                    null(),
                );
                DestroyMenu(m);
                if id != 0 {
                    PostQuitMessage(if id == 2 { 2 } else { 0 });
                }
            }
            _ => {}
        },
        _ => return DefWindowProcW(hwnd, msg, w, l),
    }
    0
}

fn main() {
    unsafe { run() }
}
unsafe fn run() {
    let arg = std::env::args().nth(1).unwrap_or_default();
    let bench = arg == "--bench";
    let mut file = match File::open(sibling("compact.bin")) {
        Ok(f) => f,
        Err(_) => {
            launch(&arg);
            return;
        }
    };
    if arg == "--preview" {
        let mut track = media::Track::default();
        track.title = "Demo".into();
        let mut p = render(&mut file, 1, &track, 628, 358).unwrap();
        for c in p.chunks_exact_mut(4) {
            c.swap(0, 2);
            if c[3] > 0 {
                for i in 0..3 {
                    c[i] = (c[i] as u32 * 255 / c[3] as u32).min(255) as u8;
                }
            }
        }
        image::save_buffer(
            std::env::args()
                .nth(2)
                .map(std::path::PathBuf::from)
                .unwrap_or_else(|| sibling("native.png")),
            &p,
            W as u32,
            H as u32,
            image::ColorType::Rgba8,
        )
        .unwrap();
        return;
    }
    if !bench {
        let lock = CreateMutexW(null(), 0, w!("Local\\DDIslandNativeCompact"));
        if lock.is_null() || GetLastError() == ERROR_ALREADY_EXISTS {
            return;
        }
        for name in [w!("IslaDesktopGian"), w!("Local\\DDIslandRustLab04")] {
            let handle = OpenMutexW(SYNCHRONIZATION_SYNCHRONIZE, 0, name);
            if !handle.is_null() {
                CloseHandle(handle);
                return;
            }
        }
        if !arg.is_empty()
            || ["Dock", "Reading", "Pinned", "SmartHide", "Skin", "Color"]
                .iter()
                .any(|k| setting(k, 0) != 0)
            || setting("Scale", 1) != 1
            || RegGetValueW(
                HKEY_CURRENT_USER,
                w!("Software\\DDIsland"),
                w!("Monitor"),
                RRF_RT_ANY,
                null_mut(),
                null_mut(),
                null_mut(),
            ) == 0
        {
            launch(&arg);
            return;
        }
    }
    let shape = setting("Shape", 0).min(1) as usize;
    let position = setting("Position", 1).min(2) as i32;
    let auto_hide = setting("AutoHide", 1) == 1;
    let hover = setting("Hover", 1) == 1;
    let mut cls: WNDCLASSW = zeroed();
    cls.hInstance = GetModuleHandleW(null());
    cls.lpszClassName = w!("DDIslandCompact");
    cls.lpfnWndProc = Some(proc);
    cls.hCursor = LoadCursorW(null_mut(), IDC_HAND);
    RegisterClassW(&cls);
    let hwnd = CreateWindowExW(
        WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_NOACTIVATE,
        cls.lpszClassName,
        w!("Isla"),
        WS_POPUP,
        0,
        0,
        0,
        0,
        null_mut(),
        null_mut(),
        cls.hInstance,
        null(),
    );
    if hwnd.is_null() {
        if !bench {
            launch("");
        }
        return;
    }
    let icon = (!bench).then(|| tray::Tray::new(hwnd));
    media::init();
    let feed = media::Feed::start();
    let audio = media::Sound::connect().ok();
    let start = Instant::now();
    let mut entered = None;
    let mut cache = None;
    let mut base = vec![];
    let mut animated = false;
    let mut msg: MSG = zeroed();
    SetTimer(hwnd, 1, 100, None);
    PostMessageW(hwnd, WM_TIMER, 1, 0);
    while GetMessageW(&mut msg, null_mut(), 0, 0) > 0 {
        if icon.as_ref().is_some_and(|i| i.recreated == msg.message) {
            icon.as_ref().unwrap().add();
        }
        if msg.message != WM_TIMER {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
            continue;
        }
        if bench && start.elapsed() > Duration::from_secs(10) {
            return;
        }
        let mut pt = zeroed();
        GetCursorPos(&mut pt);
        if hover && WindowFromPoint(pt) == hwnd {
            if entered.get_or_insert_with(Instant::now).elapsed() >= Duration::from_millis(260) {
                PostQuitMessage(1);
            }
        } else {
            entered = None;
        }
        if !bench && auto_hide {
            let front = GetForegroundWindow();
            let mut rect: RECT = zeroed();
            if !front.is_null()
                && front != GetShellWindow()
                && front != GetDesktopWindow()
                && GetWindowRect(front, &mut rect) != 0
                && rect.left <= 0
                && rect.top <= 0
                && rect.right >= GetSystemMetrics(SM_CXSCREEN)
                && rect.bottom >= GetSystemMetrics(SM_CYSCREEN)
            {
                PostQuitMessage(3);
                continue;
            }
        }
        let mut now: SYSTEMTIME = zeroed();
        GetLocalTime(&mut now);
        let minute = (60 * now.wHour + now.wMinute) as usize;
        let mut power: SYSTEM_POWER_STATUS = zeroed();
        let status = if GetSystemPowerStatus(&mut power) != 0
            && power.BatteryFlag & 128 == 0
            && power.BatteryLifePercent <= 100
        {
            372 + power.BatteryLifePercent as usize + 101 * usize::from(power.ACLineStatus == 1)
        } else {
            ((now.wMonth - 1) * 31 + now.wDay - 1) as usize
        };
        let track = feed.current();
        let key = (
            minute,
            status,
            track.title.clone(),
            track.cover.as_ref().map(std::sync::Arc::as_ptr),
        );
        let changed = cache.as_ref() != Some(&key);
        if changed {
            let Ok(frame) = render(&mut file, shape, &track, minute, status) else {
                if !bench {
                    launch("");
                }
                return;
            };
            base = frame;
            cache = Some(key);
        }
        if changed || animated || track.playing {
            let mut frame = base.clone();
            if track.playing {
                wave(
                    &mut frame,
                    shape,
                    audio.as_ref().map_or(0., |a| a.peak()).clamp(0., 1.),
                    start.elapsed().as_secs_f32() * 7.,
                    track.accent,
                );
            }
            paint(hwnd, &frame, position);
            if !bench {
                ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            }
            animated = track.playing;
        }
    }
    drop(icon);
    if !bench && msg.wParam != 0 {
        // Keep the last native frame visible until WPF paints its first one.
        let name = format!("Local\\DDIsland.Ready.{}", std::process::id());
        let wide: Vec<_> = name.encode_utf16().chain([0]).collect();
        let ready = CreateEventW(null(), 1, 0, wide.as_ptr());
        let mut child = Command::new(sibling("Isla-WPF.exe"));
        match msg.wParam {
            1 => {
                child.arg("--expand");
            }
            2 => {
                child.arg("--panel");
            }
            _ => {}
        }
        if child.env("DD_ISLAND_READY", &name).spawn().is_ok() && !ready.is_null() {
            WaitForSingleObject(ready, 3000);
        }
        if !ready.is_null() {
            CloseHandle(ready);
        }
    }
}
