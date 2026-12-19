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
        Self::draw_rings(frame, width, height, &[stats.cpu, stats.ram, self.gpu])
    }
    pub fn draw_rings(frame: &mut [u32], width: i32, height: i32, values: &[Option<u32>]) {
        use std::sync::OnceLock;
        // Rasterize only pixels touched by the track. Angles and coverage
        // are invariant across frames, including during window resizing.
        static MASK: OnceLock<Vec<(i32, i32, f32, f32)>> = OnceLock::new();
        let mask = MASK.get_or_init(|| {
            let mut out = Vec::new();
            for y in -32..=32 {
                for x in -32..=32 {
                    let (dx, dy) = (x as f32, y as f32);
                    let alpha = (3. - (dx.hypot(dy) - 29.).abs()).clamp(0., 1.);
                    if alpha > 0. {
                        out.push((x, y, dx.atan2(-dy).rem_euclid(std::f32::consts::TAU), alpha));
                    }
                }
            }
            out
        });
        let center_y = 111 + (height - TALL) / 2;
        for (i, n) in values.iter().copied().enumerate() {
            let center_x = (if values.len() == 2 {
                402 + 110 * i as i32
            } else {
                380 + 78 * i as i32
            }) + (width - FULL) / 2;
            let end = n.unwrap_or(0) as f32 * std::f32::consts::TAU / 100.;
            let (sn, cs) = end.sin_cos();
            let [r, g, b, _] = COLORS[i].to_le_bytes();
            for &(x, y, angle, a) in mask.iter() {
                let xx = x + center_x;
                if xx < 0 || xx >= width {
                    continue;
                }
                let dx = x as f32;
                let dy = y as f32;
                let k = if end == 0. {
                    0.
                } else if angle <= end {
                    1.
                } else {
                    let d1 = dx * dx + (dy + 29.).powi(2);
                    let d2 = (dx - 29. * sn).powi(2) + (dy + 29. * cs).powi(2);
                    let d = d1.min(d2);
                    if d >= 9. {
                        0.
                    } else {
                        (3. - d.sqrt()).clamp(0., 1.)
                    }
                };
                let mix = |base: f32, color: u8| {
                    (10. + a * (base - 10. + (color as f32 - base) * k)) as u8
                };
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
            let c = COLORS[i];
            label(
                dc,
                x,
                100,
                16,
                0xffffff,
                &value.map_or("—".into(), |n| format!("{n}%")),
            );
            label(dc, x, 149, 12, 0xded9d7, name);
            bar(dc, x - 29, 199, 58, 1, 0x2d2725);
            let pen = CreatePen(PS_SOLID, 1, c);
            let old = SelectObject(dc, pen);
            let mut started = false;
            for (j, n) in self.history[i].iter().enumerate() {
                if let Some(n) = n {
                    let xx = x - 29 + 3 * j as i32;
                    let yy = 197 - (*n as i32 * 25) / 100;
                    if started {
                        LineTo(dc, xx, yy);
                    } else {
                        MoveToEx(dc, xx, yy, null_mut());
                    }
                    started = true;
                    if j == N - 1 {
                        bar(dc, xx - 1, yy - 1, 3, 3, c);
                    }
                } else {
                    started = false;
                }
            }
            SelectObject(dc, old);
            DeleteObject(pen);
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
