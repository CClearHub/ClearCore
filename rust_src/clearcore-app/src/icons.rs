use std::sync::OnceLock;

use iced::widget::svg::{self, Handle, Svg};
use iced::{Color, Element};

pub const PLUS: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M19,13 H13 V19 H11 V13 H5 V11 H11 V5 H13 V11 H19 Z"/></svg>"##;

pub const SEARCH: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M15.5,14 H14.71 L14.43,13.73 C15.41,12.59 16,11.11 16,9.5 C16,5.91 13.09,3 9.5,3 C5.91,3 3,5.91 3,9.5 C3,13.09 5.91,16 9.5,16 C11.11,16 12.59,15.41 13.73,14.43 L14,14.71 V15.5 L19,20.49 L20.49,19 L15.5,14 Z M9.5,14 C7.01,14 5,11.99 5,9.5 C5,7.01 7.01,5 9.5,5 C11.99,5 14,7.01 14,9.5 C14,11.99 11.99,14 9.5,14 Z"/></svg>"##;

pub const RESTORE: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M13,3 C8.03,3 4,7.03 4,12 H1 L4.89,15.89 L4.96,16.03 L9,12 H6 C6,8.13 9.13,5 13,5 C16.87,5 20,8.13 20,12 C20,15.87 16.87,19 13,19 C11.07,19 9.32,18.21 8.06,16.94 L6.64,18.36 C8.27,19.99 10.51,21 13,21 C17.97,21 22,16.97 22,12 C22,7.03 17.97,3 13,3 Z M12,8 V13 L16.28,15.54 L17,14.33 L13.5,12.25 V8 H12 Z"/></svg>"##;

pub const BOLT: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M13,2 L4,14 H11 L10,22 L20,10 H13 Z"/></svg>"##;

pub const FOLDER: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M10,4 H4 C2.9,4 2,4.9 2,6 V18 C2,19.1 2.9,20 4,20 H20 C21.1,20 22,19.1 22,18 V8 C22,6.9 21.1,6 20,6 H12 L10,4 Z"/></svg>"##;

pub const FOLDER_OPEN: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M20,6 H12 L10,4 H4 C2.9,4 2,4.9 2,6 V18 C2,19.1 2.9,20 4,20 H20 C21.1,20 22,19.1 22,18 V8 C22,6.9 21.1,6 20,6 Z M20,18 H4 V8 H20 V18 Z"/></svg>"##;

pub const PACKAGE_BOX: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M21,16.5 C21,16.88 20.79,17.21 20.47,17.38 L12.57,21.82 C12.41,21.94 12.21,22 12,22 C11.79,22 11.59,21.94 11.43,21.82 L3.53,17.38 C3.21,17.21 3,16.88 3,16.5 V7.5 C3,7.12 3.21,6.79 3.53,6.62 L11.43,2.18 C11.59,2.06 11.79,2 12,2 C12.21,2 12.41,2.06 12.57,2.18 L20.47,6.62 C20.79,6.79 21,7.12 21,7.5 V16.5 Z M12,4.15 L6.04,7.5 L12,10.85 L17.96,7.5 L12,4.15 Z M5,15.91 L11,19.29 V12.58 L5,9.21 V15.91 Z M19,15.91 V9.21 L13,12.58 V19.29 L19,15.91 Z"/></svg>"##;

pub const SETTINGS: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M19.14,12.94 C19.18,12.64 19.2,12.33 19.2,12 C19.2,11.67 19.18,11.36 19.14,11.06 L21.16,9.48 C21.34,9.34 21.39,9.07 21.28,8.87 L19.36,5.55 C19.24,5.35 18.99,5.27 18.77,5.35 L16.38,6.31 C15.88,5.93 15.35,5.61 14.76,5.37 L14.4,2.83 C14.36,2.6 14.16,2.44 13.92,2.44 H10.08 C9.84,2.44 9.64,2.6 9.6,2.83 L9.24,5.37 C8.65,5.61 8.12,5.94 7.62,6.31 L5.23,5.35 C5.01,5.27 4.76,5.35 4.64,5.55 L2.72,8.87 C2.6,9.08 2.66,9.34 2.84,9.48 L4.86,11.06 C4.82,11.36 4.8,11.68 4.8,12 C4.8,12.32 4.82,12.64 4.86,12.94 L2.84,14.52 C2.66,14.66 2.61,14.93 2.72,15.13 L4.64,18.45 C4.76,18.65 5.01,18.73 5.23,18.65 L7.62,17.69 C8.12,18.07 8.65,18.39 9.24,18.63 L9.6,21.17 C9.64,21.4 9.84,21.56 10.08,21.56 H13.92 C14.16,21.56 14.36,21.4 14.4,21.17 L14.76,18.63 C15.35,18.39 15.88,18.06 16.38,17.69 L18.77,18.65 C18.99,18.73 19.24,18.65 19.36,18.45 L21.28,15.13 C21.4,14.92 21.34,14.66 21.16,14.52 L19.14,12.94 Z M12,15.6 C10.01,15.6 8.4,13.99 8.4,12 C8.4,10.01 10.01,8.4 12,8.4 C13.99,8.4 15.6,10.01 15.6,12 C15.6,13.99 13.99,15.6 12,15.6 Z"/></svg>"##;

pub const PALETTE: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M12,2 C6.49,2 2,6.49 2,12 C2,17.51 6.49,22 12,22 C13.38,22 14.5,20.88 14.5,19.5 C14.5,18.89 14.27,18.32 13.89,17.88 C13.52,17.46 13.31,16.92 13.31,16.35 C13.31,15.05 14.36,14 15.66,14 H17.5 C19.99,14 22,11.99 22,9.5 C22,5.36 17.52,2 12,2 Z M6.5,12 C5.67,12 5,11.33 5,10.5 C5,9.67 5.67,9 6.5,9 C7.33,9 8,9.67 8,10.5 C8,11.33 7.33,12 6.5,12 Z M9.5,8 C8.67,8 8,7.33 8,6.5 C8,5.67 8.67,5 9.5,5 C10.33,5 11,5.67 11,6.5 C11,7.33 10.33,8 9.5,8 Z M14.5,8 C13.67,8 13,7.33 13,6.5 C13,5.67 13.67,5 14.5,5 C15.33,5 16,5.67 16,6.5 C16,7.33 15.33,8 14.5,8 Z M17.5,12 C16.67,12 16,11.33 16,10.5 C16,9.67 16.67,9 17.5,9 C18.33,9 19,9.67 19,10.5 C19,11.33 18.33,12 17.5,12 Z"/></svg>"##;

pub const CLOSE: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M19,6.41 L17.59,5 L12,10.59 L6.41,5 L5,6.41 L10.59,12 L5,17.59 L6.41,19 L12,13.41 L17.59,19 L19,17.59 L13.41,12 Z"/></svg>"##;

pub const INFO_OUTLINE: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><circle cx="12" cy="12" r="9.5" fill="none" stroke="#FFFFFF" stroke-width="1.6"/><path fill="#FFFFFF" d="M12.9,16.8 H11.1 V10.8 H12.9 V16.8 Z M12.9,8.8 H11.1 V7.0 H12.9 V8.8 Z"/></svg>"##;

pub const CHEVRON_DOWN: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 12 12"><path fill="none" stroke="#FFFFFF" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" d="M2,4 L6,8 L10,4"/></svg>"##;

pub const CHEVRON_UP: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 12 12"><path fill="none" stroke="#FFFFFF" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" d="M2,8 L6,4 L10,8"/></svg>"##;

pub const GAMEPAD: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M21,6 H3 C1.9,6 1,6.9 1,8 V16 C1,17.1 1.9,18 3,18 H21 C22.1,18 23,17.1 23,16 V8 C23,6.9 22.1,6 21,6 Z M11,13 H8 V16 H6 V13 H3 V11 H6 V8 H8 V11 H11 V13 Z M15.5,15 C14.67,15 14,14.33 14,13.5 C14,12.67 14.67,12 15.5,12 C16.33,12 17,12.67 17,13.5 C17,14.33 16.33,15 15.5,15 Z M19.5,12 C18.67,12 18,11.33 18,10.5 C18,9.67 18.67,9 19.5,9 C20.33,9 21,9.67 21,10.5 C21,11.33 20.33,12 19.5,12 Z"/></svg>"##;

pub const MONITOR: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M21,2 H3 C1.9,2 1,2.9 1,4 V16 C1,17.1 1.9,18 3,18 H10 V20 H8 V22 H16 V20 H14 V18 H21 C22.1,18 23,17.1 23,16 V4 C23,2.9 22.1,2 21,2 Z M21,16 H3 V4 H21 V16 Z"/></svg>"##;

pub const TRASH: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M6,19 C6,20.1 6.9,21 8,21 H16 C17.1,21 18,20.1 18,19 V7 H6 V19 Z M19,4 H15.5 L14.5,3 H9.5 L8.5,4 H5 V6 H19 V4 Z"/></svg>"##;

pub const KEY: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M12.65,10 C11.83,7.67 9.61,6 7,6 C3.69,6 1,8.69 1,12 C1,15.31 3.69,18 7,18 C9.61,18 11.83,16.33 12.65,14 H17 V18 H21 V14 H23 V10 H12.65 Z M7,14 C5.9,14 5,13.1 5,12 C5,10.9 5.9,10 7,10 C8.1,10 9,10.9 9,12 C9,13.1 8.1,14 7,14 Z"/></svg>"##;

pub const REFRESH: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M17.65,6.35 C16.2,4.9 14.21,4 12,4 C7.58,4 4.01,7.58 4.01,12 C4.01,16.42 7.58,20 12,20 C15.73,20 18.84,17.45 19.73,14 H17.65 C16.83,16.33 14.61,18 12,18 C8.69,18 6,15.31 6,12 C6,8.69 8.69,6 12,6 C13.66,6 15.14,6.69 16.22,7.78 L13,11 H20 V4 L17.65,6.35 Z"/></svg>"##;

pub const WARNING: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M1,21 H23 L12,2 L1,21 Z M13,18 H11 V16 H13 V18 Z M13,14 H11 V10 H13 V14 Z"/></svg>"##;

pub const CHECK_CIRCLE: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M12,2 C6.48,2 2,6.48 2,12 C2,17.52 6.48,22 12,22 C17.52,22 22,17.52 22,12 C22,6.48 17.52,2 12,2 Z M10,17 L5,12 L6.41,10.59 L10,14.17 L17.59,6.58 L19,8 L10,17 Z"/></svg>"##;

pub const DOWNLOAD: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="none" stroke="#FFFFFF" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" d="M12,3.5 V14.5 M7.5,10.5 L12,15 L16.5,10.5 M4,15.5 V18 C4,19.1 4.9,20 6,20 H18 C19.1,20 20,19.1 20,18 V15.5"/></svg>"##;

pub const SUN: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><circle cx="12" cy="12" r="4.2" fill="#FFFFFF"/><path fill="none" stroke="#FFFFFF" stroke-width="2" stroke-linecap="round" d="M12,2.5 V5 M12,19 V21.5 M2.5,12 H5 M19,12 H21.5 M5.3,5.3 L7.1,7.1 M16.9,16.9 L18.7,18.7 M18.7,5.3 L16.9,7.1 M7.1,16.9 L5.3,18.7"/></svg>"##;

pub const MOON: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#FFFFFF" d="M12.3,3.1 C7.5,3.3 3.7,7.3 3.7,12.1 C3.7,17.1 7.7,21.1 12.7,21.1 C16.6,21.1 19.9,18.6 21.1,15.1 C19.8,15.6 18.4,15.9 16.9,15.9 C12.4,15.9 8.7,12.2 8.7,7.7 C8.7,6.0 9.2,4.4 10.1,3.1 Z"/></svg>"##;

pub const WIN_MIN: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 12 12"><path fill="none" stroke="#FFFFFF" stroke-width="1.3" stroke-linecap="round" d="M2,6 H10"/></svg>"##;

pub const WIN_MAX: &[u8] = br##"<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 12 12"><rect x="2" y="2" width="8" height="8" rx="1" fill="none" stroke="#FFFFFF" stroke-width="1.3"/></svg>"##;

fn cached_svg_handle(bytes: &'static [u8]) -> Handle {
    static CACHE: OnceLock<[(&'static [u8], Handle); 25]> = OnceLock::new();
    let entries = CACHE.get_or_init(|| {
        [
            (PLUS, Handle::from_memory(PLUS)),
            (SEARCH, Handle::from_memory(SEARCH)),
            (RESTORE, Handle::from_memory(RESTORE)),
            (BOLT, Handle::from_memory(BOLT)),
            (FOLDER, Handle::from_memory(FOLDER)),
            (FOLDER_OPEN, Handle::from_memory(FOLDER_OPEN)),
            (PACKAGE_BOX, Handle::from_memory(PACKAGE_BOX)),
            (SETTINGS, Handle::from_memory(SETTINGS)),
            (PALETTE, Handle::from_memory(PALETTE)),
            (CLOSE, Handle::from_memory(CLOSE)),
            (INFO_OUTLINE, Handle::from_memory(INFO_OUTLINE)),
            (CHEVRON_DOWN, Handle::from_memory(CHEVRON_DOWN)),
            (CHEVRON_UP, Handle::from_memory(CHEVRON_UP)),
            (GAMEPAD, Handle::from_memory(GAMEPAD)),
            (MONITOR, Handle::from_memory(MONITOR)),
            (TRASH, Handle::from_memory(TRASH)),
            (KEY, Handle::from_memory(KEY)),
            (REFRESH, Handle::from_memory(REFRESH)),
            (WARNING, Handle::from_memory(WARNING)),
            (CHECK_CIRCLE, Handle::from_memory(CHECK_CIRCLE)),
            (DOWNLOAD, Handle::from_memory(DOWNLOAD)),
            (SUN, Handle::from_memory(SUN)),
            (MOON, Handle::from_memory(MOON)),
            (WIN_MIN, Handle::from_memory(WIN_MIN)),
            (WIN_MAX, Handle::from_memory(WIN_MAX)),
        ]
    });
    let ptr = bytes.as_ptr();
    for (k, h) in entries {
        if std::ptr::eq(k.as_ptr(), ptr) {
            return h.clone();
        }
    }
    Handle::from_memory(bytes)
}

pub fn svg_icon<'a, M: 'a>(bytes: &'static [u8], size: f32, color: Color) -> Element<'a, M> {
    Svg::new(cached_svg_handle(bytes))
        .width(size)
        .height(size)
        .style(move |_, _| svg::Style { color: Some(color) })
        .into()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn all_svg_icons_are_valid_xml() {
        let icons: &[(&str, &[u8])] = &[
            ("PLUS", PLUS),
            ("SEARCH", SEARCH),
            ("RESTORE", RESTORE),
            ("BOLT", BOLT),
            ("FOLDER", FOLDER),
            ("FOLDER_OPEN", FOLDER_OPEN),
            ("PACKAGE_BOX", PACKAGE_BOX),
            ("SETTINGS", SETTINGS),
            ("PALETTE", PALETTE),
            ("CLOSE", CLOSE),
            ("INFO_OUTLINE", INFO_OUTLINE),
            ("CHEVRON_DOWN", CHEVRON_DOWN),
            ("CHEVRON_UP", CHEVRON_UP),
            ("GAMEPAD", GAMEPAD),
            ("MONITOR", MONITOR),
            ("TRASH", TRASH),
            ("KEY", KEY),
            ("REFRESH", REFRESH),
            ("WARNING", WARNING),
            ("CHECK_CIRCLE", CHECK_CIRCLE),
            ("DOWNLOAD", DOWNLOAD),
            ("SUN", SUN),
            ("MOON", MOON),
            ("WIN_MIN", WIN_MIN),
            ("WIN_MAX", WIN_MAX),
        ];

        for (name, bytes) in icons {
            assert!(!bytes.is_empty(), "{name} is empty");
            let text = std::str::from_utf8(bytes).expect("valid utf8 svg");
            assert!(
                text.contains("xmlns=\"http://www.w3.org/2000/svg\""),
                "{name} missing xmlns"
            );
            assert!(text.contains("viewBox="), "{name} missing viewBox");
            assert!(
                text.contains("<path") || text.contains("<rect") || text.contains("<circle"),
                "{name} missing vector geometry"
            );
            assert!(text.ends_with("</svg>"), "{name} missing closing tag");
        }
    }
}
