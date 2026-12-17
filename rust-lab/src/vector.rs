use windows::core::Result;
use windows::Win32::Foundation::RECT;
use windows::Win32::Graphics::{
    Direct2D::{Common::*, *},
    Dxgi::Common::DXGI_FORMAT_B8G8R8A8_UNORM,
    Gdi::HDC,
};

pub struct Wave {
    dc: ID2D1DCRenderTarget,
    brush: ID2D1SolidColorBrush,
}
fn color(c: u32) -> D2D1_COLOR_F {
    let [r, g, b, _] = c.to_le_bytes();
    D2D1_COLOR_F {
        r: r as f32 / 255.,
        g: g as f32 / 255.,
        b: b as f32 / 255.,
        a: 1.,
    }
}
impl Wave {
    pub unsafe fn create() -> Result<Self> {
        let factory: ID2D1Factory = D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, None)?;
        let dc = factory.CreateDCRenderTarget(&D2D1_RENDER_TARGET_PROPERTIES {
            pixelFormat: D2D1_PIXEL_FORMAT {
                format: DXGI_FORMAT_B8G8R8A8_UNORM,
                alphaMode: D2D1_ALPHA_MODE_IGNORE,
            },
            dpiX: 96.,
            dpiY: 96.,
            ..Default::default()
        })?;
        let brush = dc.CreateSolidColorBrush(&color(0xffffff), None)?;
        Ok(Self { dc, brush })
    }
    pub unsafe fn draw(
        &self,
        dc: super::HDC,
        waves: &[f32; 50],
        f: f64,
        accent: u32,
        seek: bool,
    ) -> Result<()> {
        self.dc.BindDC(
            HDC(dc),
            &RECT {
                left: 59,
                top: 129,
                right: 266,
                bottom: 157,
            },
        )?;
        self.dc.BeginDraw();
        self.dc.Clear(Some(&color(0x0c0909)));
        let line = |x: f32, h: f32, c: u32| {
            self.brush.SetColor(&color(c));
            self.dc.FillRoundedRectangle(
                &D2D1_ROUNDED_RECT {
                    rect: D2D_RECT_F {
                        left: x,
                        top: 14. - h,
                        right: x + 2.8,
                        bottom: 14. + h,
                    },
                    radiusX: 1.4,
                    radiusY: 1.4,
                },
                &self.brush,
            );
        };
        for (i, v) in waves.iter().enumerate() {
            line(
                3. + 4. * i as f32,
                2. + v * 10.,
                if (i as f64 + 0.5) / 50. <= f {
                    accent
                } else {
                    0x5e5656
                },
            );
        }
        if seek {
            line(2. + 200. * f as f32, 12., 0xffffff);
        }
        self.dc.EndDraw(None, None)
    }
}
#[test]
fn render_wave() {
    unsafe {
        let wave = Wave::create().unwrap();
        let screen = super::GetDC(std::ptr::null_mut());
        let surface = super::Surface::new(screen, 590, 226).unwrap();
        wave.draw(surface.dc, &[0.5; 50], 0.5, super::PALE, true)
            .unwrap();
        super::ReleaseDC(std::ptr::null_mut(), screen);
    }
}
