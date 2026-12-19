use super::*;
thread_local! {static SPEED:Cell<usize>=const{Cell::new(2)};}
pub fn set_speed(value: usize) {
    SPEED.set(value.min(3));
}
pub fn rate() -> f32 {
    [1., 1. / 1.4, 1., 1. / 0.68][SPEED.get()]
}
pub fn elapsed(start: Instant) -> f32 {
    start.elapsed().as_secs_f32() * rate()
}
pub fn enabled() -> bool {
    if SPEED.get() == 0 {
        return false;
    }
    let mut on = 1i32;
    unsafe {
        SystemParametersInfoW(
            SPI_GETCLIENTAREAANIMATION,
            0,
            (&mut on as *mut i32).cast(),
            0,
        );
    }
    on != 0
}
// Same BackEase amplitude as Motion.cs. Only geometry may overshoot.
pub fn expansion(t: f32) -> f32 {
    if t <= 0. {
        return 0.;
    }
    if t >= 1. {
        return 1.;
    }
    let u = 1. - t;
    1. - u * u * u + 0.55 * u * u * (std::f32::consts::PI * u).sin()
}
#[derive(Default)]
pub struct Feedback {
    pub hover: Option<(i32, i32, i32)>,
    pub since: Option<Instant>,
    pub toggle: Option<(bool, usize, Instant)>,
}
impl Feedback {
    pub fn moving(&self) -> bool {
        self.since.is_some_and(|t| elapsed(t) < 0.12)
            || self.toggle.is_some_and(|(_, _, t)| elapsed(t) < 0.165)
    }
    pub fn switch(&self, more: bool, i: usize, on: bool) -> f32 {
        let k = self
            .toggle
            .filter(|(page, row, _)| *page == more && *row == i)
            .map_or(1., |(_, _, t)| {
                1. - (1. - elapsed(t) / 0.165).max(0.).powi(3)
            });
        if on {
            k
        } else {
            1. - k
        }
    }
    pub unsafe fn draw(&self, dc: HDC) {
        if let Some((x, y, w)) = self.hover {
            let t = self.since.map_or(1., |s| (elapsed(s) / 0.12).min(1.));
            let h = if w > 50 { 24 } else { w };
            let inset = (3. * (1. - t).powi(3)).round() as i32;
            settings::rounded(
                dc,
                x - w / 2 + inset,
                y - h / 2 + inset,
                w - 2 * inset,
                h - 2 * inset,
                h,
                0x282423,
            );
        }
    }
}
impl App {
    fn target(&self, x: i32, y: i32) -> Option<(i32, i32, i32)> {
        if self.anim == 0. && !self.settings.options.reading && self.alerts.notice.is_none() {
            if self.placement.dock.side() {
                let mid = y - (SIDE_H - TALL) / 2;
                return [75, 114, 153]
                    .into_iter()
                    .find(|v: &i32| (*v - mid).abs() <= 18)
                    .map(|v| (SIDE_W / 2, v + (SIDE_H - TALL) / 2, 32));
            }
            if media_key(x).is_some() {
                return Some((223 + 42 * ((x - 202) / 42), 30, 34));
            }
        }
        if self.anim != 1. {
            return None;
        }
        if y < 31 {
            return match x {
                330..=485 => Some((343 + 26 * ((x - 330) / 26), 19, 24)),
                487..=529 => Some((508, 19, 26)),
                530.. => Some((551, 19, 26)),
                _ => None,
            };
        }
        if (168..=212).contains(&y) {
            for v in [47i32, 105, 162, 219, 277] {
                if (v - x).abs() <= 25 {
                    return Some((v, 188, if v == 162 { 42 } else { 36 }));
                }
            }
        }
        if self.settings.visible && (342..570).contains(&x) {
            if self.settings.page == 1 && (61..=137).contains(&y) {
                return Some((455, 74 + 26 * ((y - 61) / 26), 226));
            }
            if self.settings.page == 0 && (90..=179).contains(&y) {
                return Some((455, 103 + 30 * ((y - 89) / 30).min(2), 226));
            }
            if y < 60 && x >= 534 {
                return Some((551, 48, 22));
            }
        }
        None
    }
    pub unsafe fn point(&mut self, hwnd: HWND, x: i32, y: i32) -> bool {
        let target = self.target(x, y);
        if target == self.feedback.hover {
            return false;
        }
        self.feedback.hover = target;
        self.feedback.since = None;
        if target.is_some() {
            let mut track = TRACKMOUSEEVENT {
                cbSize: size_of::<TRACKMOUSEEVENT>() as u32,
                dwFlags: TME_LEAVE,
                hwndTrack: hwnd,
                dwHoverTime: 0,
            };
            TrackMouseEvent(&mut track);
            if enabled() {
                self.feedback.since = Some(Instant::now());
                SetTimer(hwnd, 5, 16, None);
            }
        }
        true
    }
}
#[test]
fn overshoot_settles() {
    assert_eq!(expansion(0.), 0.);
    assert_eq!(expansion(1.), 1.);
    assert!(expansion(0.8) > 1.);
    for i in 0..=100 {
        assert!((0.0..=1.08).contains(&expansion(i as f32 / 100.)))
    }
}
