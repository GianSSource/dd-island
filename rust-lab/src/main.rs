#![windows_subsystem = "windows"]
use std::{
    cell::Cell,
    mem::{size_of, zeroed},
    ptr::{null, null_mut},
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
    let font = CreateFontW(-size, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, w!("Segoe UI"));
    let old = SelectObject(dc, font);
    SetTextColor(dc, color);
    let chars: Vec<u16> = text.encode_utf16().collect();
    TextOutW(dc, x, y, chars.as_ptr(), chars.len() as i32);
    SelectObject(dc, old);
    DeleteObject(font);
}
unsafe fn ring(dc: HDC, x: i32, name: &str, value: Option<u32>, color: u32) {
    for (n, c) in [(100, 0x403732), (value.unwrap_or(0), color)] {
        if n == 0 {
            continue;
        }
        let pen = CreatePen(PS_SOLID, 3, c);
        let old = SelectObject(dc, pen);
        MoveToEx(dc, x, 9, null_mut());
        AngleArc(dc, x, 30, 21, 90.0, -3.6 * n as f32);
        SelectObject(dc, old);
        DeleteObject(pen);
    }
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
unsafe fn draw(hwnd: HWND) {
    let mut ps = zeroed();
    let out = BeginPaint(hwnd, &mut ps);
    let dc = CreateCompatibleDC(out);
    let bmp = CreateCompatibleBitmap(out, WIDTH, HEIGHT);
    let old = SelectObject(dc, bmp);
    let bg = CreateSolidBrush(0x100d0c);
    FillRect(
        dc,
        &RECT {
            left: 0,
            top: 0,
            right: WIDTH,
            bottom: HEIGHT,
        },
        bg,
    );
    DeleteObject(bg);
    SetBkMode(dc, TRANSPARENT as i32);
    SetTextAlign(dc, TA_CENTER);
    let mut time = zeroed();
    GetLocalTime(&mut time);
    label(
        dc,
        47,
        9,
        21,
        0xffffff,
        &format!("{:02}:{:02}", time.wHour, time.wMinute),
    );
    label(dc, 47, 35, 10, 0xc6ef83, "ISLA LAB");
    let s = SAMPLE.get();
    ring(dc, 112, "CPU", s.cpu, 0xc6ef83);
    ring(dc, 168, "RAM", s.ram, 0xffaeba);
    for (x, icon) in [(223, "\u{e892}"), (265, "\u{e768}"), (307, "\u{e893}")] {
        let font = CreateFontW(
            -18,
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
            5,
            0,
            w!("Segoe MDL2 Assets"),
        );
        let prev = SelectObject(dc, font);
        SetTextColor(dc, 0xffffff);
        TextOutW(
            dc,
            x,
            21,
            icon.encode_utf16().collect::<Vec<_>>().as_ptr(),
            1,
        );
        SelectObject(dc, prev);
        DeleteObject(font);
    }
    BitBlt(out, 0, 0, WIDTH, HEIGHT, dc, 0, 0, SRCCOPY);
    SelectObject(dc, old);
    DeleteObject(bmp);
    DeleteDC(dc);
    EndPaint(hwnd, &ps);
}
fn media_key(x: i32) -> Option<u8> {
    match x {
        202..=243 => Some(VK_MEDIA_PREV_TRACK as u8),
        244..=285 => Some(VK_MEDIA_PLAY_PAUSE as u8),
        286..=327 => Some(VK_MEDIA_NEXT_TRACK as u8),
        _ => None,
    }
}
unsafe extern "system" fn window(hwnd: HWND, msg: u32, w: WPARAM, l: LPARAM) -> LRESULT {
    match msg {
        WM_TIMER if w == 2 => {
            DestroyWindow(hwnd);
        }
        WM_TIMER => {
            sample();
            InvalidateRect(hwnd, null(), 0);
        }
        WM_PAINT => draw(hwnd),
        WM_LBUTTONUP => {
            if let Some(key) = media_key(l as i16 as i32) {
                keybd_event(key, 0, 0, 0);
                keybd_event(key, 0, KEYEVENTF_KEYUP, 0);
            }
        }
        WM_RBUTTONUP => {
            DestroyWindow(hwnd);
        }
        WM_DESTROY => PostQuitMessage(0),
        _ => return DefWindowProcW(hwnd, msg, w, l),
    }
    0
}
fn main() {
    unsafe {
        let class = w!("DDIslandRustLab");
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
            WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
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
        let region = CreateRoundRectRgn(0, 0, WIDTH + 1, HEIGHT + 1, HEIGHT, HEIGHT);
        if SetWindowRgn(hwnd, region, 0) == 0 {
            DeleteObject(region);
        }
        sample();
        SetTimer(hwnd, 1, 3000, None);
        if std::env::args().any(|s| s == "--bench") {
            SetTimer(hwnd, 2, 35000, None);
        }
        ShowWindow(hwnd, SW_SHOWNOACTIVATE);
        let mut msg = zeroed();
        while GetMessageW(&mut msg, null_mut(), 0, 0) > 0 {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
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
    fn controls() {
        assert_eq!(media_key(112), None);
        assert_eq!(media_key(265), Some(VK_MEDIA_PLAY_PAUSE as u8));
        assert_eq!(media_key(307), Some(VK_MEDIA_NEXT_TRACK as u8));
    }
}
