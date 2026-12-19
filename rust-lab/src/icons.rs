//! The same 24-unit Lucide paths as Visuals.cs, rasterized offline at 2x.
use super::*;
const MASKS: &[u8; 21 * 48 * 48] = include_bytes!("lucide.alpha");
const CODES: [u16; 21] = [
    0xe9d9, 0xe8b7, 0xe70b, 0xe916, 0xe7ed, 0xe945, 0xe718, 0xe713, 0xe995, 0xe7f5, 0xe892, 0xe893,
    0xe768, 0xe769, 0xe8d6, 0xe708, 0xe82d, 0xe73e, 0xe711, 0xe70e, 0xe74f,
];
thread_local! {static CACHE:RefCell<Vec<(u16,i32,Surface)>>=const{RefCell::new(Vec::new())};}
fn raster(index: usize, size: usize, mut put: impl FnMut(usize, u32)) {
    let mask = &MASKS[index * 2304..][..2304];
    for y in 0..size {
        for x in 0..size {
            let mut sum = 0u32;
            for dy in 0..6 {
                for dx in 0..6 {
                    let sx = ((x * 6 + dx) * 2 + 1) * 4 / size;
                    let mut sy = ((y * 6 + dy) * 2 + 1) * 4 / size;
                    if CODES[index] == 0xe70e {
                        sy = 47 - sy;
                    }
                    sum += mask[sy * 48 + sx] as u32;
                }
            }
            let alpha = (sum + 18) / 36;
            let rgb = match CODES[index] {
                0xe8d6 => 0xbdbbcf,
                0xe995 | 0xe7f5 | 0xe74f => 0xc6c6d0,
                _ => 0xf7f7fb,
            };
            let mut pixel = alpha << 24;
            for k in [0, 8, 16] {
                pixel |= (((rgb >> k) & 255u32) * alpha / 255) << k;
            }
            put(y * size + x, pixel);
        }
    }
}
pub unsafe fn draw(dc: HDC, x: i32, y: i32, size: i32, code: u16) -> bool {
    let Some(index) = CODES.iter().position(|c| *c == code) else {
        return false;
    };
    CACHE.with_borrow_mut(|cache| {
        if !cache.iter().any(|(c, s, _)| *c == code && *s == size) {
            let Some(surface) = Surface::new(dc, size, size) else {
                return false;
            };
            raster(index, size as usize, |i, v| *surface.bits.add(i) = v);
            cache.push((code, size, surface));
        }
        let src = &cache
            .iter()
            .find(|(c, s, _)| *c == code && *s == size)
            .unwrap()
            .2;
        GdiAlphaBlend(
            dc,
            x - size / 2,
            y - size / 2,
            size,
            size,
            src.dc,
            0,
            0,
            size,
            size,
            BLENDFUNCTION {
                BlendOp: 0,
                BlendFlags: 0,
                SourceConstantAlpha: 255,
                AlphaFormat: 1,
            },
        ) != 0
    })
}
#[test]
fn all_icons_have_ink() {
    for i in 0..CODES.len() {
        for size in [12, 17, 22, 30] {
            let mut coverage = 0;
            raster(i, size, |_, v| coverage += v >> 24);
            assert!(coverage > 5 * 255, "{}", CODES[i]);
        }
    }
}
