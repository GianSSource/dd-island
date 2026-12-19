//! Draw 50 rounded bars directly into the existing top-down BGRA surface.
//! Only the 207 x 28 strip is touched. All coordinates are logical pixels.
use super::FULL;
const BG: u32 = 0xfb050506;
fn ink(color: u32) -> u32 {
    let [r, g, b, _] = color.to_le_bytes();
    u32::from_le_bytes([b, g, r, 251])
}
fn tip(color: u32) -> u32 {
    let [b, g, r, _] = color.to_le_bytes();
    u32::from_le_bytes([b / 2 + 6, g / 2 + 4, r / 2 + 4, 251])
}
fn stroke(frame: &mut [u32], x: usize, h: usize, c: u32) {
    let faded = tip(c);
    for y in 143 - h..143 + h {
        let at = y * FULL as usize + x;
        let edge = if y == 143 - h || y + 1 == 143 + h {
            faded
        } else {
            c
        };
        frame[at..at + 3].copy_from_slice(&[edge, c, edge]);
    }
}
pub fn draw(frame: &mut [u32], bars: &[f32; 50], progress: f64, accent: u32, seek: bool) {
    for row in frame.chunks_exact_mut(FULL as usize).skip(129).take(28) {
        row[59..266].fill(BG);
    }
    let played = ink(accent);
    let track = ink(0x504e4d);
    let end = progress.clamp(0., 1.) * 200.;
    for (i, v) in bars.iter().enumerate() {
        let h = 2 + (v.clamp(0., 1.) * 10.).round() as usize;
        stroke(
            frame,
            62 + i * 4,
            h,
            if ((i * 4 + 2) as f64) <= end {
                played
            } else {
                track
            },
        );
    }
    if seek {
        stroke(frame, 61 + end.round() as usize, 12, ink(0xffffff));
    }
}
#[test]
fn endpoints_and_damage_bounds() {
    let mut frame = vec![0; FULL as usize * super::TALL as usize];
    for (fraction, x) in [(0., 62), (0.5, 162), (1., 262)] {
        draw(&mut frame, &[1.; 50], fraction, super::PALE, true);
        assert_eq!(frame[143 * FULL as usize + x], ink(0xffffff));
        for (i, p) in frame.iter().enumerate() {
            let (x, y) = (i % FULL as usize, i / FULL as usize);
            assert_eq!(*p != 0, (59..266).contains(&x) && (129..157).contains(&y));
        }
    }
}
