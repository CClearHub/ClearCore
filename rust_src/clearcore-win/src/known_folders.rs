use std::path::PathBuf;

use windows::core::{GUID, PWSTR};
use windows::Win32::System::Com::CoTaskMemFree;
use windows::Win32::UI::Shell::{SHGetKnownFolderPath, KNOWN_FOLDER_FLAG};

use crate::error::{WinError, WinResult};
use crate::registry::{read_registry_dword, HKeyRoot};

// Known Folder GUIDs matching Windows Shell & ClearCore _source/ClearCoreEngine.cs
const FOLDERID_DOCUMENTS: GUID = GUID::from_u128(0xFDD39AD0_238F_46F9_ADB4_6C85480369C7);
const FOLDERID_SAVED_GAMES: GUID = GUID::from_u128(0x4C5C32FF_BB9D_43B0_B5B4_2D72E54EAAA4);
const FOLDERID_LOCAL_APPDATA_LOW: GUID = GUID::from_u128(0xA520A1A4_1780_4FF6_BD18_167343C5AF16);
const FOLDERID_PUBLIC: GUID = GUID::from_u128(0xDFDF76A2_C82A_4D63_906A_5644AC457385);
const FOLDERID_ROAMING_APPDATA: GUID = GUID::from_u128(0x3EB685DB_65F9_4CF6_A03A_E3EF65729F3D);
const FOLDERID_LOCAL_APPDATA: GUID = GUID::from_u128(0xF1B32785_6FBA_4FCF_9D55_7B8E7F157091);
const FOLDERID_PROGRAM_DATA: GUID = GUID::from_u128(0x62AB5D82_FDC1_4DC3_A9DD_070D1D495D97);
const FOLDERID_PROFILE: GUID = GUID::from_u128(0x5E6C858F_0E22_4760_9AFE_EA3317B67173);

struct PwstrGuard(PWSTR);

impl Drop for PwstrGuard {
    fn drop(&mut self) {
        if !self.0.is_null() {
            // SAFETY: SHGetKnownFolderPath allocates the buffer via CoTaskMemAlloc.
            unsafe {
                CoTaskMemFree(Some(self.0 .0 as *const core::ffi::c_void));
            }
        }
    }
}

fn known_folder_path(folder_id: &GUID, fallback: impl FnOnce() -> Option<PathBuf>) -> WinResult<PathBuf> {
    // SAFETY: SHGetKnownFolderPath with valid GUID and None token queries current user's known folder.
    let res = unsafe { SHGetKnownFolderPath(folder_id, KNOWN_FOLDER_FLAG(0), None) };
    match res {
        Ok(raw) => {
            let guard = PwstrGuard(raw);
            // SAFETY: raw is a valid NUL-terminated UTF-16 string returned by SHGetKnownFolderPath.
            let s = unsafe { guard.0.to_string() }.map_err(|e| WinError::Utf16 {
                op: "SHGetKnownFolderPath",
                message: e.to_string(),
            })?;
            if !s.trim().is_empty() {
                return Ok(PathBuf::from(s));
            }
            fallback().ok_or(WinError::InvalidArg {
                op: "known_folder_path",
                message: "Empty path returned and no fallback available".to_string(),
            })
        }
        Err(err) => {
            if let Some(fb) = fallback() {
                Ok(fb)
            } else {
                Err(WinError::WinApi {
                    op: "SHGetKnownFolderPath",
                    source: err,
                })
            }
        }
    }
}

pub fn user_profile_dir() -> WinResult<PathBuf> {
    known_folder_path(&FOLDERID_PROFILE, || std::env::var_os("USERPROFILE").map(PathBuf::from))
}

pub fn documents_dir() -> WinResult<PathBuf> {
    known_folder_path(&FOLDERID_DOCUMENTS, || {
        user_profile_dir().ok().map(|p| p.join("Documents"))
    })
}

pub fn saved_games_dir() -> WinResult<PathBuf> {
    known_folder_path(&FOLDERID_SAVED_GAMES, || {
        user_profile_dir().ok().map(|p| p.join("Saved Games"))
    })
}

pub fn roaming_appdata_dir() -> WinResult<PathBuf> {
    known_folder_path(&FOLDERID_ROAMING_APPDATA, || {
        std::env::var_os("APPDATA").map(PathBuf::from)
    })
}

pub fn local_appdata_dir() -> WinResult<PathBuf> {
    known_folder_path(&FOLDERID_LOCAL_APPDATA, || {
        std::env::var_os("LOCALAPPDATA").map(PathBuf::from)
    })
}

pub fn local_appdata_low_dir() -> WinResult<PathBuf> {
    known_folder_path(&FOLDERID_LOCAL_APPDATA_LOW, || {
        user_profile_dir()
            .ok()
            .map(|p| p.join("AppData").join("LocalLow"))
    })
}

pub fn program_data_dir() -> WinResult<PathBuf> {
    known_folder_path(&FOLDERID_PROGRAM_DATA, || {
        std::env::var_os("PROGRAMDATA").map(PathBuf::from)
    })
}

pub fn public_dir() -> WinResult<PathBuf> {
    known_folder_path(&FOLDERID_PUBLIC, || {
        std::env::var_os("PUBLIC").map(PathBuf::from)
    })
}

pub fn program_files_dir() -> Option<PathBuf> {
    std::env::var_os("ProgramFiles").map(PathBuf::from)
}

pub fn program_files_x86_dir() -> Option<PathBuf> {
    std::env::var_os("ProgramFiles(x86)").map(PathBuf::from)
}

/// Checks HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme.
pub fn is_system_light_theme() -> bool {
    matches!(
        read_registry_dword(
            HKeyRoot::Hkcu,
            r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme",
        ),
        Ok(Some(1))
    )
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn known_folders_resolve_non_empty() {
        let profile = user_profile_dir().expect("user_profile_dir");
        assert!(!profile.as_os_str().is_empty());

        let docs = documents_dir().expect("documents_dir");
        assert!(!docs.as_os_str().is_empty());

        let roaming = roaming_appdata_dir().expect("roaming_appdata_dir");
        assert!(!roaming.as_os_str().is_empty());

        let local = local_appdata_dir().expect("local_appdata_dir");
        assert!(!local.as_os_str().is_empty());

        let low = local_appdata_low_dir().expect("local_appdata_low_dir");
        assert!(!low.as_os_str().is_empty());

        let saved = saved_games_dir().expect("saved_games_dir");
        assert!(!saved.as_os_str().is_empty());

        let pd = program_data_dir().expect("program_data_dir");
        assert!(!pd.as_os_str().is_empty());
    }
}
