use std::ffi::c_void;
use std::sync::atomic::{AtomicBool, AtomicIsize, AtomicUsize, Ordering};
use std::sync::Mutex;

use windows::Win32::Foundation::{HWND, LPARAM, LRESULT, POINT, RECT, WPARAM};
use windows::Win32::Graphics::Dwm::{
    DwmSetWindowAttribute, DWMWCP_ROUND, DWMWA_BORDER_COLOR, DWMWA_USE_IMMERSIVE_DARK_MODE,
    DWMWA_WINDOW_CORNER_PREFERENCE,
};
use windows::Win32::Graphics::Gdi::{
    GetMonitorInfoW, MonitorFromWindow, ScreenToClient, MONITORINFO, MONITOR_DEFAULTTONEAREST,
};
use windows::Win32::System::Memory::{
    SetProcessWorkingSetSizeEx, SETPROCESSWORKINGSETSIZEEX_FLAGS,
};
use windows::Win32::System::Threading::GetCurrentProcess;
use windows::Win32::UI::Input::KeyboardAndMouse::{
    GetAsyncKeyState, ReleaseCapture, SetCapture, VK_LBUTTON,
};
use windows::Win32::UI::WindowsAndMessaging::{
    CallWindowProcW, GetClientRect, GetCursorPos, GetWindowRect, PostMessageW, SetWindowLongPtrW,
    SetWindowPos, GWLP_WNDPROC, HTBOTTOM, HTBOTTOMLEFT, HTBOTTOMRIGHT, HTLEFT, HTRIGHT, HTTOP,
    HTTOPLEFT, HTTOPRIGHT, MINMAXINFO, SWP_NOACTIVATE, SWP_NOSIZE, SWP_NOZORDER, WM_CAPTURECHANGED,
    WM_ENTERSIZEMOVE, WM_EXITSIZEMOVE, WM_GETMINMAXINFO, WM_LBUTTONUP, WM_MOUSEMOVE,
    WM_NCLBUTTONDOWN, WNDPROC,
};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum ResizeEdge {
    North,
    South,
    East,
    West,
    NorthWest,
    NorthEast,
    SouthWest,
    SouthEast,
}

impl ResizeEdge {
    fn to_hit_test(self) -> usize {
        let code = match self {
            Self::North => HTTOP,
            Self::South => HTBOTTOM,
            Self::East => HTRIGHT,
            Self::West => HTLEFT,
            Self::NorthWest => HTTOPLEFT,
            Self::NorthEast => HTTOPRIGHT,
            Self::SouthWest => HTBOTTOMLEFT,
            Self::SouthEast => HTBOTTOMRIGHT,
        };
        code as usize
    }
}

#[derive(Clone, Copy)]
enum DragKind {
    Move,
    Resize(ResizeEdge),
}

#[derive(Clone, Copy)]
struct DragSession {
    kind: DragKind,
    start_cursor: POINT,
    start_rect: RECT,
}

static DRAG_SESSION: Mutex<Option<DragSession>> = Mutex::new(None);
static HOOKED_HWND: AtomicUsize = AtomicUsize::new(0);
static PREV_WNDPROC: AtomicIsize = AtomicIsize::new(0);
static IS_IN_SIZEMOVE: AtomicBool = AtomicBool::new(false);

fn start_non_modal_session(hwnd_raw: u64, kind: DragKind) -> bool {
    if hwnd_raw == 0 {
        return false;
    }
    let hwnd = HWND(hwnd_raw as *mut c_void);
    let mut pt = POINT::default();
    let mut rc = RECT::default();
    unsafe {
        if GetCursorPos(&mut pt).is_err() || GetWindowRect(hwnd, &mut rc).is_err() {
            return false;
        }
    }
    if let Ok(mut guard) = DRAG_SESSION.lock() {
        *guard = Some(DragSession {
            kind,
            start_cursor: pt,
            start_rect: rc,
        });
    }
    unsafe {
        let _ = SetCapture(hwnd);
    }
    true
}

fn end_non_modal_session() {
    if let Ok(mut guard) = DRAG_SESSION.lock() {
        *guard = None;
    }
    unsafe {
        let _ = ReleaseCapture();
    }
}

/// Initiates non-modal Win32 borderless window drag-resizing so the UI/animation loop never freezes.
pub fn begin_drag_resize(hwnd_raw: u64, edge: ResizeEdge) {
    if start_non_modal_session(hwnd_raw, DragKind::Resize(edge)) {
        return;
    }
    if hwnd_raw == 0 {
        return;
    }
    let hwnd = HWND(hwnd_raw as *mut c_void);
    let ht = edge.to_hit_test();
    unsafe {
        let _ = ReleaseCapture();
        let _ = PostMessageW(hwnd, WM_NCLBUTTONDOWN, WPARAM(ht), LPARAM(0));
    }
}

/// Initiates non-modal Win32 caption drag-move so holding/dragging the window never pauses animation.
pub fn begin_drag_move(hwnd_raw: u64) {
    let _ = start_non_modal_session(hwnd_raw, DragKind::Move);
}

/// Returns `true` while the OS is executing a modal drag-move or resize loop (`WM_ENTERSIZEMOVE`..`WM_EXITSIZEMOVE`).
pub fn is_in_size_move() -> bool {
    IS_IN_SIZEMOVE.load(Ordering::Relaxed)
}

/// Polls cursor position normalized `[0.0..1.0]` inside the window client area without driving UI event rebuilds.
pub fn cursor_norm_in_window(hwnd_raw: u64) -> Option<(f32, f32)> {
    if hwnd_raw == 0 {
        return None;
    }
    let hwnd = HWND(hwnd_raw as *mut c_void);
    let mut pt = POINT::default();
    let mut rc = RECT::default();
    unsafe {
        if GetCursorPos(&mut pt).is_err() || !ScreenToClient(hwnd, &mut pt).as_bool() {
            return None;
        }
        if GetClientRect(hwnd, &mut rc).is_err() {
            return None;
        }
    }
    let w = rc.right - rc.left;
    let h = rc.bottom - rc.top;
    if w <= 1 || h <= 1 || pt.x < 0 || pt.y < 0 || pt.x > w || pt.y > h {
        return None;
    }
    Some((
        ((pt.x as f32) / (w as f32)).clamp(0.0, 1.0),
        ((pt.y as f32) / (h as f32)).clamp(0.0, 1.0),
    ))
}

/// Advises Windows to trim temporary startup/shader-compiler pages from the Working Set without affecting live allocations.
pub fn trim_working_set() {
    unsafe {
        let _ = SetProcessWorkingSetSizeEx(
            GetCurrentProcess(),
            usize::MAX,
            usize::MAX,
            SETPROCESSWORKINGSETSIZEEX_FLAGS(0),
        );
    }
}

/// Applies Windows 11 DWM rounded window corners, dark/light immersive mode, and crisp native outer border.
pub fn apply_dwm_window_chrome(hwnd_raw: u64, is_dark: bool) {
    if hwnd_raw == 0 {
        return;
    }
    let hwnd = HWND(hwnd_raw as *mut c_void);
    let corner_pref: i32 = DWMWCP_ROUND.0;
    let dark_val: i32 = i32::from(is_dark);
    // COLORREF = 0x00BBGGRR: subtle crisp native window border (#3F4452 dark, #CBD5E1 light)
    let border_col: u32 = if is_dark { 0x0052_443F } else { 0x00E1_D5CB };
    unsafe {
        let _ = DwmSetWindowAttribute(
            hwnd,
            DWMWA_WINDOW_CORNER_PREFERENCE,
            (&raw const corner_pref).cast::<c_void>(),
            std::mem::size_of::<i32>() as u32,
        );
        let _ = DwmSetWindowAttribute(
            hwnd,
            DWMWA_USE_IMMERSIVE_DARK_MODE,
            (&raw const dark_val).cast::<c_void>(),
            std::mem::size_of::<i32>() as u32,
        );
        let _ = DwmSetWindowAttribute(
            hwnd,
            DWMWA_BORDER_COLOR,
            (&raw const border_col).cast::<c_void>(),
            std::mem::size_of::<u32>() as u32,
        );
    }
}

fn handle_non_modal_drag_move(hwnd: HWND) -> bool {
    let session = match DRAG_SESSION.lock() {
        Ok(guard) => *guard,
        Err(_) => None,
    };
    let Some(sess) = session else {
        return false;
    };

    let lbtn_down = unsafe { (GetAsyncKeyState(i32::from(VK_LBUTTON.0)) as u16 & 0x8000) != 0 };
    if !lbtn_down {
        end_non_modal_session();
        return false;
    }

    let mut cur = POINT::default();
    if unsafe { GetCursorPos(&mut cur) }.is_err() {
        return false;
    }
    let dx = cur.x - sess.start_cursor.x;
    let dy = cur.y - sess.start_cursor.y;

    match sess.kind {
        DragKind::Move => {
            unsafe {
                let _ = SetWindowPos(
                    hwnd,
                    None,
                    sess.start_rect.left + dx,
                    sess.start_rect.top + dy,
                    0,
                    0,
                    SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE,
                );
            }
        }
        DragKind::Resize(edge) => {
            const MIN_W: i32 = 900;
            const MIN_H: i32 = 620;
            let mut l = sess.start_rect.left;
            let mut t = sess.start_rect.top;
            let mut r = sess.start_rect.right;
            let mut b = sess.start_rect.bottom;

            if matches!(
                edge,
                ResizeEdge::West | ResizeEdge::NorthWest | ResizeEdge::SouthWest
            ) {
                l = (sess.start_rect.left + dx).min(r - MIN_W);
            }
            if matches!(
                edge,
                ResizeEdge::East | ResizeEdge::NorthEast | ResizeEdge::SouthEast
            ) {
                r = (sess.start_rect.right + dx).max(l + MIN_W);
            }
            if matches!(
                edge,
                ResizeEdge::North | ResizeEdge::NorthWest | ResizeEdge::NorthEast
            ) {
                t = (sess.start_rect.top + dy).min(b - MIN_H);
            }
            if matches!(
                edge,
                ResizeEdge::South | ResizeEdge::SouthWest | ResizeEdge::SouthEast
            ) {
                b = (sess.start_rect.bottom + dy).max(t + MIN_H);
            }

            unsafe {
                let _ = SetWindowPos(
                    hwnd,
                    None,
                    l,
                    t,
                    (r - l).max(MIN_W),
                    (b - t).max(MIN_H),
                    SWP_NOZORDER | SWP_NOACTIVATE,
                );
            }
        }
    }
    true
}

unsafe extern "system" fn work_area_wndproc(
    hwnd: HWND,
    msg: u32,
    wparam: WPARAM,
    lparam: LPARAM,
) -> LRESULT {
    match msg {
        WM_ENTERSIZEMOVE => IS_IN_SIZEMOVE.store(true, Ordering::Relaxed),
        WM_EXITSIZEMOVE => IS_IN_SIZEMOVE.store(false, Ordering::Relaxed),
        WM_MOUSEMOVE => {
            if handle_non_modal_drag_move(hwnd) {
                return LRESULT(0);
            }
        }
        WM_LBUTTONUP => {
            let was_active = DRAG_SESSION
                .lock()
                .ok()
                .and_then(|mut g| g.take())
                .is_some();
            if was_active {
                let _ = unsafe { ReleaseCapture() };
            }
        }
        WM_CAPTURECHANGED if lparam.0 != hwnd.0 as isize => {
            if let Ok(mut guard) = DRAG_SESSION.lock() {
                *guard = None;
            }
        }
        _ => {}
    }

    let prev_raw = PREV_WNDPROC.load(Ordering::Relaxed);
    let prev: WNDPROC = if prev_raw != 0 {
        Some(std::mem::transmute::<isize, unsafe extern "system" fn(HWND, u32, WPARAM, LPARAM) -> LRESULT>(prev_raw))
    } else {
        None
    };

    let res = unsafe { CallWindowProcW(prev, hwnd, msg, wparam, lparam) };
    if msg == WM_GETMINMAXINFO && lparam.0 != 0 {
        let mon = unsafe { MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST) };
        let mut mi = MONITORINFO {
            cbSize: std::mem::size_of::<MONITORINFO>() as u32,
            ..Default::default()
        };
        if unsafe { GetMonitorInfoW(mon, &mut mi).as_bool() } {
            let work = mi.rcWork;
            let mon_rect = mi.rcMonitor;
            let mmi = unsafe { &mut *(lparam.0 as *mut MINMAXINFO) };
            mmi.ptMaxPosition = POINT {
                x: work.left - mon_rect.left,
                y: work.top - mon_rect.top,
            };
            mmi.ptMaxSize = POINT {
                x: (work.right - work.left).max(320),
                y: (work.bottom - work.top).max(240),
            };
        }
    }
    res
}

/// Installs an idempotent subclass hook on a frameless Win32 HWND so `Maximize` respects the Windows taskbar (`rcWork`).
pub fn install_work_area_maximize_hook(hwnd_raw: u64) {
    if hwnd_raw == 0 {
        return;
    }
    let cur = hwnd_raw as usize;
    if HOOKED_HWND
        .compare_exchange(0, cur, Ordering::SeqCst, Ordering::SeqCst)
        .is_err()
    {
        return;
    }
    let hwnd = HWND(hwnd_raw as *mut c_void);
    let new_proc = work_area_wndproc as *const () as isize;
    let old = unsafe { SetWindowLongPtrW(hwnd, GWLP_WNDPROC, new_proc) };
    PREV_WNDPROC.store(old, Ordering::SeqCst);
    apply_dwm_window_chrome(hwnd_raw, true);
}
