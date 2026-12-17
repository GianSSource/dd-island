use std::{
    ptr::null,
    sync::{mpsc, Arc, Mutex},
    time::{Duration, Instant, SystemTime, UNIX_EPOCH},
};
use windows::{
    core::Result,
    Media::Control::*,
    Storage::Streams::DataReader,
    Win32::{
        Media::Audio::{Endpoints::*, *},
        System::{Com::*, WinRT::*},
    },
};
type Manager = GlobalSystemMediaTransportControlsSessionManager;
type Session = GlobalSystemMediaTransportControlsSession;
type Metadata = GlobalSystemMediaTransportControlsSessionMediaProperties;
const SECOND: f64 = 10_000_000.0;

pub struct Sound {
    volume: IAudioEndpointVolume,
    meter: IAudioMeterInformation,
}
impl Sound {
    pub fn connect() -> Result<Self> {
        unsafe {
            let catalog: IMMDeviceEnumerator =
                CoCreateInstance(&MMDeviceEnumerator, None, CLSCTX_ALL)?;
            let device = catalog.GetDefaultAudioEndpoint(eRender, eMultimedia)?;
            Ok(Self {
                volume: device.Activate(CLSCTX_ALL, None)?,
                meter: device.Activate(CLSCTX_ALL, None)?,
            })
        }
    }
    pub fn level(&self) -> Option<f32> {
        unsafe { self.volume.GetMasterVolumeLevelScalar().ok() }
    }
    pub fn muted(&self) -> bool {
        unsafe { self.volume.GetMute().is_ok_and(|x| x.as_bool()) }
    }
    pub fn toggle(&self) {
        unsafe {
            let _ = self.volume.SetMute(!self.muted(), null());
        }
    }
    pub fn set(&self, n: f32) {
        unsafe {
            let _ = self
                .volume
                .SetMasterVolumeLevelScalar(n.clamp(0., 1.), null());
        }
    }
    pub fn peak(&self) -> f32 {
        unsafe { self.meter.GetPeakValue().unwrap_or_default().clamp(0., 1.) }
    }
}
pub fn init() -> bool {
    unsafe { RoInitialize(RO_INIT_MULTITHREADED).is_ok() }
}

#[derive(Clone, Default)]
pub struct Track {
    pub id: String,
    pub title: String,
    pub artist: String,
    pub playing: bool,
    pub seekable: bool,
    pub duration: f64,
    pub cover: Option<Arc<Vec<u32>>>,
    pub accent: u32,
    pub failed: bool,
    origin: i64,
    position: f64,
    rate: f64,
    sampled: Option<Instant>,
}
impl Track {
    pub fn position(&self) -> f64 {
        (self.position + self.sampled.map_or(0., |t| t.elapsed().as_secs_f64()) * self.rate)
            .clamp(0., self.duration)
    }
}
fn cover(meta: &Metadata) -> Option<(Arc<Vec<u32>>, u32)> {
    let stream = meta.Thumbnail().ok()?.OpenReadAsync().ok()?.get().ok()?;
    let len = stream.Size().ok()?;
    if !(1..=8_000_000).contains(&len) {
        return None;
    }
    let reader = DataReader::CreateDataReader(&stream.GetInputStreamAt(0).ok()?).ok()?;
    if reader.LoadAsync(len as u32).ok()?.get().ok()? != len as u32 {
        return None;
    }
    let mut bytes = vec![0; len as usize];
    reader.ReadBytes(&mut bytes).ok()?;
    let mut decoder = image::ImageReader::new(std::io::Cursor::new(bytes))
        .with_guessed_format()
        .ok()?;
    let mut limits = image::Limits::default();
    limits.max_image_width = Some(4096);
    limits.max_image_height = Some(4096);
    limits.max_alloc = Some(96 * 1024 * 1024);
    decoder.limits(limits);
    let rgb = decoder
        .decode()
        .ok()?
        .resize_to_fill(74, 74, image::imageops::FilterType::Triangle)
        .to_rgb8();
    let mut sums = [0u32; 3];
    let pixels = rgb
        .pixels()
        .map(|p| {
            for (s, v) in sums.iter_mut().zip(p.0) {
                *s += v as u32;
            }
            u32::from_be_bytes([0, p[0], p[1], p[2]])
        })
        .collect();
    let [r, g, b] = sums.map(|x| (100 + x / 5476 * 3 / 4).min(255));
    Some((Arc::new(pixels), r | (g << 8) | (b << 16)))
}
fn read(s: &Session, prev: &Track) -> Result<Track> {
    let meta = s.TryGetMediaPropertiesAsync()?.get()?;
    let title = meta.Title()?.to_string();
    let artist = meta.Artist()?.to_string();
    let source = s.SourceAppUserModelId()?.to_string();
    let id = format!("{source}\0{title}\0{artist}");
    let (cover, accent) = if id == prev.id {
        (prev.cover.clone(), prev.accent)
    } else {
        cover(&meta)
            .map(|(a, b)| (Some(a), b))
            .unwrap_or((None, 0xc6ef83))
    };
    let info = s.GetPlaybackInfo()?;
    let playing =
        info.PlaybackStatus()? == GlobalSystemMediaTransportControlsSessionPlaybackStatus::Playing;
    let mut t = Track {
        id,
        title,
        artist,
        playing,
        cover,
        accent,
        ..Default::default()
    };
    if let Ok(timeline) = s.GetTimelineProperties() {
        t.origin = timeline.StartTime()?.Duration;
        t.duration = (timeline.EndTime()?.Duration.saturating_sub(t.origin) as f64 / SECOND)
            .clamp(0., 864000.);
        t.seekable = t.duration > 0. && info.Controls()?.IsPlaybackPositionEnabled()?;
        if playing {
            t.rate = info.PlaybackRate().and_then(|v| v.Value()).unwrap_or(1.);
        }
        let stamp = timeline.LastUpdatedTime()?.UniversalTime as f64 / SECOND - 11644473600.;
        let now = SystemTime::now()
            .duration_since(UNIX_EPOCH)
            .unwrap_or_default()
            .as_secs_f64();
        let age = if stamp > 0. {
            (now - stamp).max(0.)
        } else {
            0.
        };
        t.position =
            timeline.Position()?.Duration.saturating_sub(t.origin) as f64 / SECOND + age * t.rate;
        t.sampled = Some(Instant::now());
    }
    Ok(t)
}
pub struct Feed {
    snapshot: Arc<Mutex<Track>>,
    seek: mpsc::Sender<(String, f64)>,
}
impl Feed {
    pub fn start() -> Self {
        let snapshot = Arc::new(Mutex::new(Track::default()));
        let out = snapshot.clone();
        let (seek, rx) = mpsc::channel::<(String, f64)>();
        std::thread::spawn(move || {
            if !init() {
                return;
            }
            let mut manager = None;
            let mut last = Track::default();
            let mut request: Option<(String, f64)> = None;
            loop {
                if manager.is_none() {
                    manager = Manager::RequestAsync().and_then(|r| r.get()).ok();
                }
                let session = manager.as_ref().and_then(|m| m.GetCurrentSession().ok());
                let mut next = session
                    .as_ref()
                    .and_then(|s| read(s, &last).ok())
                    .unwrap_or_default();
                if let (Some((id, f)), Some(s)) = (request.take(), session) {
                    if next.seekable && id == next.id {
                        let pos = f.clamp(0., 1.) * next.duration;
                        let ticks = next.origin.saturating_add((pos * SECOND) as i64);
                        if s.TryChangePlaybackPositionAsync(ticks)
                            .and_then(|r| r.get())
                            .unwrap_or(false)
                        {
                            next.position = pos;
                            next.sampled = Some(Instant::now());
                        } else {
                            next.failed = true;
                        }
                    }
                }
                last = next;
                *out.lock().unwrap() = last.clone();
                match rx.recv_timeout(Duration::from_millis(1500)) {
                    Ok(r) => request = Some(r),
                    Err(mpsc::RecvTimeoutError::Disconnected) => break,
                    _ => {}
                }
            }
        });
        Self { snapshot, seek }
    }
    pub fn current(&self) -> Track {
        self.snapshot.lock().unwrap().clone()
    }
    pub fn seek(&self, id: String, f: f64) {
        let _ = self.seek.send((id, f));
    }
}
