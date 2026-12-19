use super::*;
#[derive(Default)]
pub struct Filter {
    window: HWND,
    alpha: u8,
    target: u8,
}
impl Drop for Filter {
    fn drop(&mut self) {
        unsafe { self.clear() }
    }
}
impl Filter {
    pub unsafe fn clear(&mut self) {
        if !self.window.is_null() {
            DestroyWindow(self.window);
            self.window = null_mut();
        }
        self.alpha = 0;
        self.target = 0;
    }
    unsafe fn create(&mut self) -> bool {
        let class = w!("DDIslandWarmth09");
        let instance = GetModuleHandleW(null());
        let mut wc: WNDCLASSW = zeroed();
        if GetClassInfoW(instance, class, &mut wc) == 0 {
            let brush = CreateSolidBrush(0x208bff);
            wc = WNDCLASSW {
                lpfnWndProc: Some(DefWindowProcW),
                lpszClassName: class,
                hInstance: instance,
                hbrBackground: brush,
                ..zeroed()
            };
            if RegisterClassW(&wc) == 0 {
                DeleteObject(brush);
                return false;
            }
        }
        self.window = CreateWindowExW(
            WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
            class,
            w!("Isla · Lectura"),
            WS_POPUP,
            GetSystemMetrics(SM_XVIRTUALSCREEN),
            GetSystemMetrics(SM_YVIRTUALSCREEN),
            GetSystemMetrics(SM_CXVIRTUALSCREEN),
            GetSystemMetrics(SM_CYVIRTUALSCREEN),
            null_mut(),
            null_mut(),
            instance,
            null(),
        );
        !self.window.is_null()
    }
    pub unsafe fn sync(&mut self, owner: HWND, opts: settings::Options) {
        if owner.is_null() || cfg!(test) {
            return;
        }
        let target = if opts.reading {
            [0, 23, 46, 69][opts.warmth]
        } else {
            0
        };
        if target == self.target {
            return;
        }
        if target > 0 && self.window.is_null() && !self.create() {
            return;
        }
        self.target = target;
        if motion::enabled() {
            SetTimer(owner, 6, 20, None);
        } else {
            self.alpha = target;
        }
        self.step(owner);
    }
    pub unsafe fn step(&mut self, owner: HWND) {
        self.alpha = if self.alpha < self.target {
            self.alpha.saturating_add(6).min(self.target)
        } else {
            self.alpha.saturating_sub(6).max(self.target)
        };
        if self.alpha == self.target {
            KillTimer(owner, 6);
        }
        if self.alpha == 0 {
            self.clear();
            return;
        }
        if SetLayeredWindowAttributes(self.window, 0, self.alpha, LWA_ALPHA) == 0 {
            self.clear();
            KillTimer(owner, 6);
            return;
        }
        if IsWindowVisible(self.window) == 0 {
            ShowWindow(self.window, SW_SHOWNOACTIVATE);
        }
    }
}
#[test]
fn layer_lifecycle() {
    if std::env::var_os("ISLA_TEST_LAYER").is_none() {
        return;
    }
    unsafe {
        let mut layer = Filter::default();
        assert!(layer.create());
        let h = layer.window;
        let flags = GetWindowLongW(h, GWL_EXSTYLE) as u32;
        let required = WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE;
        assert_eq!(flags & required, required);
        layer.clear();
        assert_eq!(IsWindow(h), 0);
    }
}
