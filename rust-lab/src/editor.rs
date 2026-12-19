use super::*;
use std::{
    fs,
    io::{self, Read, Write},
    path::{Path, PathBuf},
};
const LIMIT: usize = 256 * 1024;
const CLASS: *const u16 = w!("DDIslandNotes07");
struct Document {
    path: PathBuf,
    original: Option<String>,
}
thread_local! {
 static DOC:RefCell<Option<Document>>=const{RefCell::new(None)};
 static WINDOW:Cell<HWND>=const{Cell::new(null_mut())};
}
fn load(path: &Path) -> io::Result<Option<String>> {
    let mut s = String::new();
    match fs::File::open(path) {
        Ok(f) => {
            f.take(LIMIT as u64 + 1).read_to_string(&mut s)?;
        }
        Err(e) if e.kind() == io::ErrorKind::NotFound => return Ok(None),
        Err(e) => return Err(e),
    }
    if s.len() > LIMIT || s.contains('\0') {
        return Err(io::ErrorKind::InvalidData.into());
    }
    Ok(Some(s))
}
impl Document {
    fn save(&self, value: &str) -> io::Result<()> {
        if value.len() > LIMIT {
            return Err(io::ErrorKind::InvalidData.into());
        }
        if load(&self.path)? != self.original {
            return Err(io::ErrorKind::AlreadyExists.into());
        }
        fs::create_dir_all(self.path.parent().ok_or(io::ErrorKind::InvalidInput)?)?;
        let tmp = self
            .path
            .with_extension(format!("{}.tmp", std::process::id()));
        let mut f = fs::OpenOptions::new()
            .write(true)
            .create_new(true)
            .open(&tmp)?;
        let result = (|| {
            f.write_all(value.as_bytes())?;
            f.sync_all()?;
            drop(f);
            fs::rename(&tmp, &self.path)
        })();
        if result.is_err() {
            let _ = fs::remove_file(tmp);
        }
        result
    }
}
pub unsafe fn request_close() {
    SendMessageW(WINDOW.get(), WM_CLOSE, 0, 0);
}
pub fn active() -> bool {
    !WINDOW.get().is_null()
}
pub unsafe fn keyboard(msg: &MSG) -> bool {
    active()
        && (msg.hwnd == WINDOW.get() || IsChild(WINDOW.get(), msg.hwnd) != 0)
        && IsDialogMessageW(WINDOW.get(), msg) != 0
}
unsafe fn save(hwnd: HWND) -> io::Result<()> {
    let edit = GetDlgItem(hwnd, 100);
    let len = GetWindowTextLengthW(edit);
    let mut buf = vec![0; len as usize + 1];
    if GetWindowTextW(edit, buf.as_mut_ptr(), len + 1) != len {
        return Err(io::ErrorKind::InvalidData.into());
    }
    let value = String::from_utf16(&buf[..len as usize]).map_err(|_| io::ErrorKind::InvalidData)?;
    DOC.with_borrow(|doc| doc.as_ref().ok_or(io::ErrorKind::NotFound)?.save(&value))
}
unsafe extern "system" fn proc(hwnd: HWND, msg: u32, wp: WPARAM, lp: LPARAM) -> LRESULT {
    match msg {
        WM_COMMAND if wp as u16 == 1 => {
            match save(hwnd) {
                Ok(()) => {
                    DestroyWindow(hwnd);
                }
                Err(e) => {
                    let reason = match e.kind() {
                        io::ErrorKind::AlreadyExists => w!(
                            "El archivo cambió. Copia tus cambios antes de volver a abrir la nota."
                        ),
                        io::ErrorKind::InvalidData => {
                            w!("La nota supera 256 KiB o contiene texto no válido.")
                        }
                        _ => w!("No se pudo guardar. El borrador sigue abierto."),
                    };
                    MessageBoxW(hwnd, reason, w!("Notas rápidas"), MB_ICONWARNING);
                }
            }
            0
        }
        WM_COMMAND if wp as u16 == 2 => {
            SendMessageW(hwnd, WM_CLOSE, 0, 0);
            0
        }
        WM_CLOSE => {
            if SendMessageW(GetDlgItem(hwnd, 100), 0x00B8, 0, 0) == 0
                || MessageBoxW(
                    hwnd,
                    w!("¿Descartar los cambios sin guardar?"),
                    w!("Notas rápidas"),
                    MB_YESNO | MB_DEFBUTTON2 | MB_ICONQUESTION,
                ) == IDYES
            {
                DestroyWindow(hwnd);
            }
            0
        }
        WM_DESTROY => {
            WINDOW.set(null_mut());
            DOC.set(None);
            0
        }
        _ => DefWindowProcW(hwnd, msg, wp, lp),
    }
}
pub unsafe fn open(owner: HWND, path: PathBuf) -> Option<()> {
    if active() {
        SetForegroundWindow(WINDOW.get());
        return Some(());
    }
    let original = load(&path).ok()?;
    let content: Vec<u16> = original
        .as_deref()
        .unwrap_or("")
        .trim_start_matches('\u{feff}')
        .replace("\r\n", "\n")
        .replace('\n', "\r\n")
        .encode_utf16()
        .chain([0])
        .collect();
    let instance = GetModuleHandleW(null());
    let wc = WNDCLASSW {
        lpfnWndProc: Some(proc),
        hInstance: instance,
        lpszClassName: CLASS,
        hCursor: LoadCursorW(null_mut(), IDC_ARROW),
        hbrBackground: (COLOR_BTNFACE + 1) as _,
        ..zeroed()
    };
    RegisterClassW(&wc);
    let mut rect: RECT = RECT {
        left: 0,
        top: 0,
        right: 440,
        bottom: 280,
    };
    let style = WS_POPUP | WS_CAPTION | WS_SYSMENU;
    AdjustWindowRect(&mut rect, style, 0);
    let mut pos = zeroed();
    GetWindowRect(owner, &mut pos);
    let monitor = MonitorFromWindow(owner, MONITOR_DEFAULTTONEAREST);
    let mut info: MONITORINFO = zeroed();
    info.cbSize = size_of::<MONITORINFO>() as u32;
    GetMonitorInfoW(monitor, &mut info);
    let area = info.rcWork;
    let width = rect.right - rect.left;
    let height = rect.bottom - rect.top;
    let x = ((pos.left + pos.right - width) / 2)
        .min(area.right - width)
        .max(area.left);
    let y = (pos.bottom + 6).min(area.bottom - height).max(area.top);
    let win = CreateWindowExW(
        WS_EX_TOOLWINDOW,
        CLASS,
        w!("Isla  ·  Notas rápidas"),
        style,
        x,
        y,
        width,
        height,
        owner,
        null_mut(),
        instance,
        null(),
    );
    if win.is_null() {
        return None;
    }
    let child = |class, title, style, x, y, width, height, id: usize| {
        let h = CreateWindowExW(
            0,
            class,
            title,
            WS_VISIBLE | WS_CHILD | WS_TABSTOP | style,
            x,
            y,
            width,
            height,
            win,
            id as _,
            instance,
            null(),
        );
        SendMessageW(h, WM_SETFONT, GetStockObject(DEFAULT_GUI_FONT) as usize, 1);
        h
    };
    let edit = child(
        w!("EDIT"),
        content.as_ptr(),
        WS_BORDER | WS_VSCROLL | (ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN) as u32,
        12,
        12,
        416,
        215,
        100,
    );
    let cancel = child(w!("BUTTON"), w!("Cancelar"), 0, 216, 238, 100, 30, 2);
    let ok = child(
        w!("BUTTON"),
        w!("Guardar"),
        BS_DEFPUSHBUTTON as u32,
        326,
        238,
        102,
        30,
        1,
    );
    if edit.is_null() || ok.is_null() || cancel.is_null() {
        DestroyWindow(win);
        return None;
    }
    SendMessageW(edit, 0x00C5, LIMIT, 0);
    WINDOW.set(win);
    DOC.set(Some(Document { path, original }));
    ShowWindow(win, SW_SHOW);
    SetForegroundWindow(win);
    SetFocus(edit);
    Some(())
}
#[test]
fn editor_controls() {
    if std::env::var_os("ISLA_TEST_EDITOR").is_none() {
        return;
    }
    let path = std::env::temp_dir().join(format!(
        "isla-ui-{}-{}.txt",
        std::process::id(),
        std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .unwrap()
            .as_nanos()
    ));
    unsafe {
        open(null_mut(), path.clone()).unwrap();
        let hwnd = WINDOW.get();
        assert!(!hwnd.is_null());
        SetWindowTextW(
            GetDlgItem(hwnd, 100),
            w!("Prueba rápida 🎵\r\nSegunda línea"),
        );
        SendMessageW(hwnd, WM_COMMAND, 1, 0);
        assert!(!active());
        let saved = fs::read_to_string(&path).unwrap();
        assert_eq!(saved, "Prueba rápida 🎵\r\nSegunda línea");
        open(null_mut(), path.clone()).unwrap();
        let hwnd = WINDOW.get();
        SendMessageW(hwnd, WM_COMMAND, 2, 0);
        assert!(!active());
        assert_eq!(fs::read_to_string(&path).unwrap(), saved);
        fs::remove_file(path).unwrap();
    }
}
#[test]
fn notes_roundtrip_and_conflict() {
    let path = std::env::temp_dir().join(format!(
        "isla-test-{}-{}.txt",
        std::process::id(),
        std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .unwrap()
            .as_nanos()
    ));
    let doc = Document {
        path: path.clone(),
        original: None,
    };
    let s = "línea 🎵\r\n".repeat(400);
    doc.save(&s).unwrap();
    assert_eq!(load(&path).unwrap().as_deref(), Some(s.as_str()));
    assert!(doc.save("otra").is_err());
    let doc = Document {
        path: path.clone(),
        original: Some(s),
    };
    assert!(doc.save(&"x".repeat(LIMIT + 1)).is_err());
    doc.save("final").unwrap();
    assert_eq!(fs::read_to_string(&path).unwrap(), "final");
    fs::remove_file(path).unwrap();
}
