use super::*;
use windows_sys::Win32::UI::Controls::Dialogs::*;
pub unsafe fn pick(hwnd: HWND, current: u32) -> Option<u32> {
    let mut colors = [0xffffff; 16];
    let mut cc: CHOOSECOLORW = zeroed();
    cc.lStructSize = size_of::<CHOOSECOLORW>() as u32;
    cc.hwndOwner = hwnd;
    cc.rgbResult = current;
    cc.lpCustColors = colors.as_mut_ptr();
    cc.Flags = CC_RGBINIT | CC_FULLOPEN;
    if ChooseColorW(&mut cc) != 0 {
        Some(cc.rgbResult)
    } else {
        None
    }
}
pub fn composite(dst: u32, src: u32, coverage: f32) -> u32 {
    let bg = dst.to_le_bytes();
    let fg = (src | 0xff000000).to_le_bytes();
    u32::from_le_bytes(std::array::from_fn(|i| {
        (bg[i] as f32 + (fg[i] as f32 - bg[i] as f32) * coverage).round() as u8
    }))
}
fn gradient(t: f32, opacity: u8) -> u32 {
    let (from, to, k) = if t < 0.52 {
        ([48., 46., 70.], [19., 23., 37.], t / 0.52)
    } else {
        ([19., 23., 37.], [28., 43., 50.], (t - 0.52) / 0.48)
    };
    let a = (opacity as u32 * 255 / 100) as u8;
    let channel = |i: usize| ((from[i] + (to[i] - from[i]) * k) * a as f32 / 255.).round() as u8;
    u32::from_le_bytes([channel(2), channel(1), channel(0), a])
}
impl settings::Options {
    pub fn swatch(self) -> u32 {
        match self.skin {
            0 => 0x070505,
            1 => 0,
            2 => 0x462e30,
            _ => {
                let [r, g, b, _] = self.custom.to_le_bytes();
                let max = r.max(g).max(b).max(70) as u32;
                let scale = |c: u8| (c as u32 * 70 / max) as u8;
                u32::from_le_bytes([scale(r), scale(g), scale(b), 0])
            }
        }
    }
    // Replace only the matte, before covers and notification icons are composited.
    // The partial waveform redraw uses the same absolute gradient coordinates.
    pub fn paint_background(self, frame: &mut [u32], width: i32, height: i32, strip: bool) {
        if self.skin == 0 {
            return;
        }
        let [r, g, b, _] = self.swatch().to_le_bytes();
        let flat = u32::from_le_bytes([b, g, r, 255]);
        let w = width as usize;
        let ys = if strip { 129..157 } else { 0..height as usize };
        let xs = if strip { 59..266 } else { 0..w };
        let scale = 1. / (9. * width as f32 + 10. * height as f32);
        for y in ys {
            for x in xs.clone() {
                let p = &mut frame[y * w + x];
                if *p & 0xffffff == 0x050506 {
                    *p = if self.skin == 2 {
                        gradient((x * 9 + y * 10) as f32 * scale, self.opacity)
                    } else {
                        flat
                    }
                }
            }
        }
    }
}
#[test]
fn strip_matches_full() {
    let mut opts = settings::Options::default();
    for skin in 1..=3 {
        opts.skin = skin;
        let mut a = vec![0xfb050506; (FULL * TALL) as usize];
        let mut b = a.clone();
        opts.paint_background(&mut a, FULL, TALL, false);
        opts.paint_background(&mut b, FULL, TALL, true);
        for y in 129..157 {
            let start = y * FULL as usize + 59;
            assert_eq!(a[start..start + 207], b[start..start + 207]);
        }
        assert_eq!(b[0], 0xfb050506);
    }
}
