use super::*;
const COLORS: [u32; 3] = [PALE, 0xffaeba, 0xffcb71];
const N: usize = 20;
#[derive(Default)]
pub struct Dashboard {
    pub gpu: Option<u32>,
    history: [[Option<u32>; N]; 3],
}
impl Dashboard {
    pub fn push(&mut self, s: Sample) {
        for (series, value) in self.history.iter_mut().zip([s.cpu, s.ram, self.gpu]) {
            series.rotate_left(1);
            series[N - 1] = value;
        }
    }
    pub fn rings(&self, frame: &mut [u32], width: i32, height: i32, stats: Sample) {
        Self::draw_rings(frame, width, height, &[stats.cpu, stats.ram, self.gpu]);
        for (i, series) in self.history.iter().enumerate() {
            let [r, g, b, _] = COLORS[i].to_le_bytes();
            for (j, pair) in series.windows(2).enumerate() {
                let [Some(a), Some(bv)] = pair else { continue };
                for dx in 0..=3 {
                    let x = (width - FULL) / 2 + 351 + 78 * i as i32 + j as i32 * 3 + dx;
                    if !(0..width).contains(&x) {
                        continue;
                    }
                    let t = dx as f32 / 3.;
                    let v = *a as f32 + (*bv as f32 - *a as f32) * t * t * (3. - 2. * t);
                    let line = 199. - v * 0.25;
                    let slope = (*bv as f32 - *a as f32) * 0.5 * t * (1. - t);
                    let normal = (1. + slope * slope).sqrt();
                    for y in 172..201 {
                        let yy = y + (height - TALL) / 2;
                        if !(0..height).contains(&yy) {
                            continue;
                        }
                        let dist = y as f32 - line;
                        let alpha = (1.15 - dist.abs() / normal)
                            .clamp(0., 1.)
                            .max(if dist > 0. {
                                0.24 * (201 - y) as f32 / (201. - line)
                            } else {
                                0.
                            });
                        let mix = |c: u8| (5. + (c as f32 - 5.) * alpha) as u8;
                        frame[(yy * width + x) as usize] =
                            u32::from_le_bytes([mix(b), mix(g), mix(r), 0]);
                    }
                }
            }
        }
    }
    pub fn compact(frame: &mut [u32], width: i32, height: i32, stats: Sample) {
        Self::render(frame, width, height, &[stats.cpu, stats.ram], true)
    }
    pub fn draw_rings(frame: &mut [u32], width: i32, height: i32, values: &[Option<u32>]) {
        Self::render(frame, width, height, values, false)
    }
    fn render(frame: &mut [u32], width: i32, height: i32, values: &[Option<u32>], compact: bool) {
        use std::sync::OnceLock;
        let radius = if compact { 21. } else { 29. };
        let stroke = if compact { 2. } else { 3. };
        // Rasterize only pixels touched by the track. Angles and coverage
        // are invariant across frames, including during window resizing.
        static MASK: OnceLock<Vec<(i32, i32, f32, f32)>> = OnceLock::new();
        static SMALL: OnceLock<Vec<(i32, i32, f32, f32)>> = OnceLock::new();
        let mask = if compact { &SMALL } else { &MASK }.get_or_init(|| {
            let mut out = Vec::new();
            for y in -32..=32 {
                for x in -32..=32 {
                    let (dx, dy) = (x as f32, y as f32);
                    let alpha = (stroke - (dx.hypot(dy) - radius).abs()).clamp(0., 1.);
                    if alpha > 0. {
                        out.push((x, y, dx.atan2(-dy).rem_euclid(std::f32::consts::TAU), alpha));
                    }
                }
            }
            out
        });
        let center_y = if compact {
            30
        } else {
            111 + (height - TALL) / 2
        };
        for (i, n) in values.iter().copied().enumerate() {
            let center_x = (if compact {
                112 + 56 * i as i32 - (width - FULL) / 2
            } else if values.len() == 2 {
                402 + 110 * i as i32
            } else {
                380 + 78 * i as i32
            }) + (width - FULL) / 2;
            let end = n.unwrap_or(0) as f32 * std::f32::consts::TAU / 100.;
            let (sn, cs) = end.sin_cos();
            let [r, g, b, _] = COLORS[i].to_le_bytes();
            for &(x, y, angle, a) in mask.iter() {
                let xx = x + center_x;
                if xx < 0 || xx >= width || !(0..height).contains(&(center_y + y)) {
                    continue;
                }
                let dx = x as f32;
                let dy = y as f32;
                let k = if end == 0. {
                    0.
                } else if angle <= end {
                    1.
                } else {
                    let d1 = dx * dx + (dy + radius).powi(2);
                    let d2 = (dx - radius * sn).powi(2) + (dy + radius * cs).powi(2);
                    let d = d1.min(d2);
                    if d >= 9. {
                        0.
                    } else {
                        (stroke - d.sqrt()).clamp(0., 1.)
                    }
                };
                let mix =
                    |base: f32, color: u8| (5. + a * (base - 5. + (color as f32 - base) * k)) as u8;
                frame[((center_y + y) * width + xx) as usize] =
                    u32::from_le_bytes([mix(54., b), mix(47., g), mix(45., r), 0]);
            }
        }
    }
    pub unsafe fn draw(&self, dc: HDC, s: Sample) {
        text(dc, 348, 44, 150, 15, 0xf8f6f5, "Rendimiento");
        label(dc, 539, 47, 11, 0xbab3b0, "60 s");
        for (i, (name, value)) in [("CPU", s.cpu), ("RAM", s.ram), ("GPU", self.gpu)]
            .into_iter()
            .enumerate()
        {
            let x = 380 + i as i32 * 78;

            label(
                dc,
                x,
                100,
                16,
                0xffffff,
                &value.map_or("—".into(), |n| format!("{n}%")),
            );
            label(dc, x, 149, 12, 0xded9d7, name);
        }
    }
}
#[cfg(test)]
pub fn demo_cover() -> Vec<u32> {
    let mut pixels = vec![];
    for y in 0..74 {
        for x in 0..74 {
            let k = y as f32 / 74.;
            let mut rgb = ((106. + 149. * k) as u32) << 16
                | ((80. + 70. * k) as u32) << 8
                | (167. - 100. * k) as u32;
            if (x - 45) * (x - 45) + (y - 31) * (y - 31) < 144 {
                rgb = 0xffdfaa;
            }
            for (i, c) in [0x9f526b, 0x563462, 0x272642, 0x111529].iter().enumerate() {
                if y as f32
                    > 37.
                        + 6. * i as f32
                        + 6. * (x as f32 / 12. + i as f32 * 2.).sin()
                        + 2. * (x as f32 / 4.).cos()
                {
                    rgb = *c;
                }
            }
            pixels.push(rgb);
        }
    }
    pixels
}
#[test]
fn history_expires() {
    let mut panel = Dashboard::default();
    panel.push(Sample {
        cpu: Some(100),
        ..Default::default()
    });
    for _ in 0..N {
        panel.push(Default::default());
    }
    assert!(panel.history[0].iter().all(Option::is_none));
}
