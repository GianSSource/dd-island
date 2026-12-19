use std::ptr::null;
use windows::{
    core::Result,
    Win32::{
        Media::Audio::{Endpoints::*, *},
        System::Com::*,
    },
};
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
