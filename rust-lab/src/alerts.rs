use super::*;
use std::sync::mpsc;
use windows::{
    Foundation::Size,
    Storage::Streams::DataReader,
    UI::Notifications::{
        Management::{
            UserNotificationListener as Listener, UserNotificationListenerAccessStatus as Access,
        },
        NotificationKinds,
    },
};
pub struct Notice {
    pub name: String,
    pub pixels: Option<Vec<u8>>,
    pub expires: Instant,
}
pub struct Alerts {
    pub history: std::collections::VecDeque<(String, String)>,
    pub notice: Option<Notice>,
    pub status: &'static str,
    rx: Option<mpsc::Receiver<Result<Notice, &'static str>>>,
    active: bool,
    stop: Option<mpsc::Sender<()>>,
    pending: Option<windows::Foundation::IAsyncOperation<Access>>,
}
fn logo(app: &windows::ApplicationModel::AppInfo) -> Option<Vec<u8>> {
    let stream = app
        .DisplayInfo()
        .ok()?
        .GetLogo(Size {
            Width: 48.,
            Height: 48.,
        })
        .ok()?
        .OpenReadAsync()
        .ok()?
        .get()
        .ok()?;
    let n = stream.Size().ok()?;
    if !(1..=2_000_000).contains(&n) {
        return None;
    }
    let reader = DataReader::CreateDataReader(&stream.GetInputStreamAt(0).ok()?).ok()?;
    if reader.LoadAsync(n as u32).ok()?.get().ok()? != n as u32 {
        return None;
    }
    let mut bytes = vec![0; n as usize];
    reader.ReadBytes(&mut bytes).ok()?;
    let mut decoder = image::ImageReader::new(std::io::Cursor::new(bytes))
        .with_guessed_format()
        .ok()?;
    let mut limits = image::Limits::default();
    limits.max_image_width = Some(2048);
    limits.max_image_height = Some(2048);
    decoder.limits(limits);
    let source = decoder.decode().ok()?.to_rgba8();
    // Windows tiles often include generous transparent padding.
    let (mut x0, mut y0, mut x1, mut y1) = (source.width(), source.height(), 0, 0);
    for (x, y, pixel) in source.enumerate_pixels() {
        if pixel[3] >= 24 {
            x0 = x0.min(x);
            y0 = y0.min(y);
            x1 = x1.max(x + 1);
            y1 = y1.max(y + 1);
        }
    }
    if x1 <= x0 || y1 <= y0 {
        return None;
    }
    let crop = image::imageops::crop_imm(&source, x0, y0, x1 - x0, y1 - y0).to_image();
    let icon = image::DynamicImage::ImageRgba8(crop)
        .resize(24, 24, image::imageops::FilterType::Triangle)
        .to_rgba8();
    let mut tile = image::RgbaImage::new(24, 24);
    image::imageops::overlay(
        &mut tile,
        &icon,
        ((24 - icon.width()) / 2).into(),
        ((24 - icon.height()) / 2).into(),
    );
    Some(tile.into_raw())
}
fn watch(
    tx: &mpsc::Sender<Result<Notice, &'static str>>,
    stop: mpsc::Receiver<()>,
) -> windows::core::Result<()> {
    media::init();
    let listener = Listener::Current()?;
    let mut newest = 0;
    let mut first = true;
    loop {
        if listener.GetAccessStatus()? != Access::Allowed {
            let _ = tx.send(Err("Sin permiso"));
            break;
        }
        let items = listener
            .GetNotificationsAsync(NotificationKinds::Toast)?
            .get()?;
        let mut incoming = None;
        for i in 0..items.Size()? {
            let Ok(item) = items.GetAt(i) else { continue };
            let Ok(date) = item.CreationTime() else {
                continue;
            };
            if date.UniversalTime > newest {
                newest = date.UniversalTime;
                incoming = Some(item);
            }
        }
        if !first {
            if let Some(item) = incoming {
                let app = item.AppInfo().ok();
                let name = app
                    .as_ref()
                    .and_then(|a| a.DisplayInfo().ok()?.DisplayName().ok())
                    .map(|n| n.to_string())
                    .filter(|s| !s.is_empty())
                    .unwrap_or_else(|| "Windows".into());
                let pixels = app.as_ref().and_then(logo);
                if tx
                    .send(Ok(Notice {
                        name,
                        pixels,
                        expires: Instant::now() + Duration::from_secs(4),
                    }))
                    .is_err()
                {
                    break;
                }
            }
        }
        first = false;
        if !matches!(
            stop.recv_timeout(Duration::from_secs(2)),
            Err(mpsc::RecvTimeoutError::Timeout)
        ) {
            break;
        }
    }
    Ok(())
}
impl Alerts {
    pub fn new() -> Self {
        Self {
            notice: None,
            history: Default::default(),
            status: "",
            rx: None,
            active: false,
            stop: None,
            pending: None,
        }
    }
    pub fn apply(&mut self, on: bool, quiet: bool, ask: bool) {
        self.pending = None;
        self.stop = None;
        self.rx = None;
        self.notice = None;
        if !on {
            self.history.clear();
        }
        self.active = on && !quiet;
        self.status = if on && quiet { "En pausa" } else { "" };
        if !self.active {
            return;
        }
        let Ok(listener) = Listener::Current() else {
            self.status = "No disponible";
            return;
        };
        if listener.GetAccessStatus().ok() != Some(Access::Allowed) {
            if !ask {
                self.status = "Sin permiso";
                return;
            }
            let Ok(operation) = listener.RequestAccessAsync() else {
                self.status = "Sin permiso";
                return;
            };
            self.status = "Permiso…";
            self.pending = Some(operation);
            return;
        }
        let (tx, rx) = mpsc::channel();
        let (stop, stopped) = mpsc::channel();
        self.stop = Some(stop);
        self.rx = Some(rx);
        std::thread::spawn(move || {
            if watch(&tx, stopped).is_err() {
                let _ = tx.send(Err("No disponible"));
            }
        });
    }
    pub fn poll(&mut self, visible: bool) -> bool {
        if let Some(op) = &self.pending {
            if op.Status().ok() != Some(windows::Foundation::AsyncStatus::Started) {
                self.pending = None;
                self.apply(self.active, false, false);
                return true;
            }
        }
        if let Some(result) = self.rx.as_ref().and_then(|rx| rx.try_iter().last()) {
            match result {
                Ok(n) => {
                    let mut t = unsafe { zeroed() };
                    unsafe {
                        GetLocalTime(&mut t);
                    }
                    self.history
                        .push_front((format!("{:02}:{:02}", t.wHour, t.wMinute), n.name.clone()));
                    self.history.truncate(40);
                    if visible && n.expires > Instant::now() {
                        self.notice = Some(n);
                    }
                }
                Err(reason) => {
                    self.status = reason;
                    self.stop = None;
                    self.rx = None;
                }
            }
            return true;
        }
        if self
            .notice
            .as_ref()
            .is_some_and(|n| Instant::now() >= n.expires || !visible)
        {
            self.notice = None;
            return true;
        }
        false
    }
}
impl Notice {
    pub unsafe fn draw(&self, dc: HDC, expanded: bool) {
        if expanded {
            settings::rounded(dc, 70, 3, 210, 32, 22, 0x252120);
            text(dc, 108, 9, 164, 13, 0xf4eeee, &self.name);
        } else {
            text(dc, 60, 9, 249, 15, 0xffffff, &self.name);
            text(dc, 60, 30, 249, 12, PALE, "Nueva notificación");
        }
        if self.pixels.is_none() {
            icon(
                dc,
                if expanded { 89 } else { 32 },
                if expanded { 19 } else { 30 },
                18,
                0xe7e7,
            );
        }
    }
    pub fn composite(&self, frame: &mut [u32], width: i32, expanded: bool) {
        let Some(icon) = &self.pixels else { return };
        let (x, y) = if expanded { (77, 7) } else { (20, 18) };
        for (i, p) in icon.chunks_exact(4).enumerate() {
            let index = (y + i / 24) * width as usize + x + i % 24;
            let old = frame[index].to_le_bytes();
            let mix = |fg: u8, bg: u8| {
                ((fg as u32 * p[3] as u32 + bg as u32 * (255 - p[3] as u32)) / 255) as u8
            };
            frame[index] =
                u32::from_le_bytes([mix(p[2], old[0]), mix(p[1], old[1]), mix(p[0], old[2]), 0]);
        }
    }
}
impl Notice {
    pub fn side(&self, frame: &mut [u32], w: i32, h: i32) {
        let top = (h - 24) / 2;
        for y in 0..24 {
            for x in 0..24 {
                let k = ((top + y) * w + w / 2 - 12 + x) as usize;
                let offset = ((y * 24 + x) * 4) as usize;
                frame[k] = if let Some(bytes) = &self.pixels {
                    let p = &bytes[offset..offset + 4];
                    if p[3] < 64 {
                        0x101010
                    } else {
                        u32::from_be_bytes([0, p[0], p[1], p[2]])
                    }
                } else if (x - 12) * (x - 12) + (y - 12) * (y - 12) < 45 {
                    0x83efc6
                } else {
                    0x09090c
                };
            }
        }
    }
}
#[cfg(test)]
pub fn example() -> Option<Notice> {
    let app = windows::ApplicationModel::AppInfo::GetFromAppUserModelId(
        &windows::core::HSTRING::from("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
    )
    .ok()?;
    Some(Notice {
        name: app.DisplayInfo().ok()?.DisplayName().ok()?.to_string(),
        pixels: logo(&app),
        expires: Instant::now() + Duration::from_secs(4),
    })
}
#[test]
fn muted_or_expired_notifications_do_not_reappear() {
    let mut a = Alerts::new();
    let sample = || Notice {
        name: "Prueba".into(),
        pixels: None,
        expires: Instant::now(),
    };
    a.notice = Some(sample());
    assert!(a.poll(true));
    assert!(a.notice.is_none());
    a.notice = Some(sample());
    a.apply(true, true, false);
    assert!(a.notice.is_none() && a.rx.is_none());
    a.apply(false, false, false);
    assert!(!a.active);
}
