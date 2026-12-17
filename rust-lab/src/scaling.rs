use super::*;
// Interpolate premultiplied BGRA without allocating a second image each frame.
fn blend(a: u32, b: u32, k: u32) -> u32 {
    let pair = |x: u32, y: u32| (((x & 0xff00ff) * (256 - k) + (y & 0xff00ff) * k) >> 8) & 0xff00ff;
    pair(a, b) | (pair(a >> 8, b >> 8) << 8)
}
pub unsafe fn resize(
    buffer: &mut Option<Surface>,
    screen: HDC,
    dc: HDC,
    pixels: &[u32],
    w: i32,
    h: i32,
    scale: f32,
) -> (i32, i32, HDC) {
    if scale == 1. {
        *buffer = None;
        return (w, h, dc);
    }
    let (sw, sh) = (
        (w as f32 * scale).round() as i32,
        (h as f32 * scale).round() as i32,
    );
    if buffer
        .as_ref()
        .is_none_or(|b| b.width != sw || b.height != sh)
    {
        *buffer = Surface::new(screen, sw, sh);
    }
    let Some(dest) = buffer else {
        return (w, h, dc);
    };
    let target = std::slice::from_raw_parts_mut(dest.bits, (sw * sh) as usize);
    let (w, h, sw, sh) = (w as usize, h as usize, sw as usize, sh as usize);
    let dx = (w - 1) * 65536 / (sw - 1);
    let dy = (h - 1) * 65536 / (sh - 1);
    for y in 0..sh {
        let row = ((y * dy) >> 16).min(h - 2) * w;
        let ky = ((y * dy >> 8) & 255) as u32;
        for x in 0..sw {
            let pos = row + ((x * dx) >> 16).min(w - 2);
            let kx = ((x * dx >> 8) & 255) as u32;
            let a = blend(pixels[pos], pixels[pos + 1], kx);
            let b = blend(pixels[pos + w], pixels[pos + w + 1], kx);
            target[y * sw + x] = blend(a, b, ky);
        }
    }
    (sw as i32, sh as i32, dest.dc)
}
#[test]
fn alpha() {
    assert_eq!(blend(0xff000000, 0xffffffff, 128), 0xff7f7f7f);
}
