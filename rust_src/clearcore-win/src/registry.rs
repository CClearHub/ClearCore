use std::collections::BTreeSet;
use std::os::windows::process::CommandExt;
use std::path::Path;
use std::process::Command;

use windows::core::{PCWSTR, PWSTR};
use windows::Win32::Foundation::{ERROR_FILE_NOT_FOUND, ERROR_NO_MORE_ITEMS};
use windows::Win32::System::Registry::{
    RegCloseKey, RegDeleteValueW, RegEnumKeyExW, RegEnumValueW, RegOpenKeyExW, RegQueryValueExW,
    HKEY, HKEY_CLASSES_ROOT, HKEY_CURRENT_USER, HKEY_LOCAL_MACHINE, HKEY_USERS, KEY_READ,
    KEY_SET_VALUE, KEY_WOW64_32KEY, KEY_WOW64_64KEY, REG_DWORD, REG_EXPAND_SZ, REG_SAM_FLAGS,
    REG_SZ, REG_VALUE_TYPE,
};

use crate::error::{to_wide_null, utf16_slice_to_string, WinError, WinResult};

const CREATE_NO_WINDOW: u32 = 0x0800_0000;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum HKeyRoot {
    Hkcu,
    Hklm,
    Hkcr,
    Hku,
}

impl HKeyRoot {
    fn as_hkey(self) -> HKEY {
        match self {
            HKeyRoot::Hkcu => HKEY_CURRENT_USER,
            HKeyRoot::Hklm => HKEY_LOCAL_MACHINE,
            HKeyRoot::Hkcr => HKEY_CLASSES_ROOT,
            HKeyRoot::Hku => HKEY_USERS,
        }
    }
}

struct HKeyGuard(HKEY);

impl Drop for HKeyGuard {
    fn drop(&mut self) {
        if !self.0.is_invalid() {
            // SAFETY: self.0 was opened by RegOpenKeyExW and is valid.
            unsafe {
                let _ = RegCloseKey(self.0);
            }
        }
    }
}

/// Normalizes registry prefixes matching ClearCore's `NormalizeRegistryKey`.
pub fn normalize_registry_key(raw: &str) -> String {
    let mut k = raw.trim().replace('/', "\\");
    while k.ends_with('\\') {
        k.pop();
    }
    let upper = k.to_ascii_uppercase();
    if upper.starts_with(r"HKCU\") {
        format!(r"HKEY_CURRENT_USER\{}", &k[5..])
    } else if upper == "HKCU" {
        "HKEY_CURRENT_USER".to_string()
    } else if upper.starts_with(r"HKLM\") {
        format!(r"HKEY_LOCAL_MACHINE\{}", &k[5..])
    } else if upper == "HKLM" {
        "HKEY_LOCAL_MACHINE".to_string()
    } else if upper.starts_with(r"HKCR\") {
        format!(r"HKEY_CLASSES_ROOT\{}", &k[5..])
    } else if upper == "HKCR" {
        "HKEY_CLASSES_ROOT".to_string()
    } else if upper.starts_with(r"HKU\") {
        format!(r"HKEY_USERS\{}", &k[4..])
    } else if upper == "HKU" {
        "HKEY_USERS".to_string()
    } else {
        k
    }
}

pub fn split_hive_and_subkey(raw: &str) -> Option<(HKeyRoot, String)> {
    let norm = normalize_registry_key(raw);
    let (hive, sub) = norm.split_once('\\')?;
    let root = match hive.to_ascii_uppercase().as_str() {
        "HKEY_CURRENT_USER" => HKeyRoot::Hkcu,
        "HKEY_LOCAL_MACHINE" => HKeyRoot::Hklm,
        "HKEY_CLASSES_ROOT" => HKeyRoot::Hkcr,
        "HKEY_USERS" => HKeyRoot::Hku,
        _ => return None,
    };
    Some((root, sub.to_string()))
}

fn open_key_with_sam(root: HKeyRoot, subkey: &str, sam: u32) -> WinResult<Option<HKeyGuard>> {
    let wide = to_wide_null(subkey);
    let mut hkey = HKEY::default();
    // SAFETY: wide is NUL-terminated UTF-16 and hkey receives opened handle on ERROR_SUCCESS.
    let status = unsafe {
        RegOpenKeyExW(
            root.as_hkey(),
            PCWSTR(wide.as_ptr()),
            0,
            REG_SAM_FLAGS(sam),
            &mut hkey,
        )
    };
    if status.is_ok() {
        Ok(Some(HKeyGuard(hkey)))
    } else if status == ERROR_FILE_NOT_FOUND {
        Ok(None)
    } else {
        Err(WinError::Registry {
            key: subkey.to_string(),
            message: format!("Win32 error {}", status.0),
        })
    }
}

/// Checks if a registry key exists in either 64-bit view or 32-bit WOW6432Node view.
pub fn registry_key_exists(raw_key: &str) -> bool {
    let Some((root, subkey)) = split_hive_and_subkey(raw_key) else {
        return false;
    };
    if matches!(
        open_key_with_sam(root, &subkey, KEY_READ.0 | KEY_WOW64_64KEY.0),
        Ok(Some(_))
    ) {
        return true;
    }
    matches!(
        open_key_with_sam(root, &subkey, KEY_READ.0 | KEY_WOW64_32KEY.0),
        Ok(Some(_))
    )
}

/// Enumerates immediate subkey names under `root\subkey`.
pub fn list_subkeys(root: HKeyRoot, subkey: &str) -> WinResult<Vec<String>> {
    let mut unique = BTreeSet::new();
    for wow in [KEY_WOW64_64KEY.0, KEY_WOW64_32KEY.0] {
        let Some(guard) = open_key_with_sam(root, subkey, KEY_READ.0 | wow)? else {
            continue;
        };
        let mut idx = 0u32;
        loop {
            let mut buf = vec![0u16; 256];
            let mut len = buf.len() as u32;
            // SAFETY: buf receives the subkey name up to `len` UTF-16 code units.
            let status = unsafe {
                RegEnumKeyExW(
                    guard.0,
                    idx,
                    PWSTR(buf.as_mut_ptr()),
                    &mut len,
                    None,
                    PWSTR::null(),
                    None,
                    None,
                )
            };
            if status == ERROR_NO_MORE_ITEMS {
                break;
            }
            if status.is_ok() {
                unique.insert(String::from_utf16_lossy(&buf[..len as usize]));
                idx += 1;
            } else {
                break;
            }
        }
    }
    Ok(unique.into_iter().collect())
}

/// Enumerates value names under `root\subkey`.
pub fn list_value_names(root: HKeyRoot, subkey: &str) -> WinResult<Vec<String>> {
    let Some(guard) = open_key_with_sam(root, subkey, KEY_READ.0)? else {
        return Ok(Vec::new());
    };
    let mut names = Vec::new();
    let mut idx = 0u32;
    loop {
        let mut buf = vec![0u16; 512];
        let mut len = buf.len() as u32;
        // SAFETY: buf receives the value name up to `len` UTF-16 chars.
        let status = unsafe {
            RegEnumValueW(
                guard.0,
                idx,
                PWSTR(buf.as_mut_ptr()),
                &mut len,
                None,
                None,
                None,
                None,
            )
        };
        if status == ERROR_NO_MORE_ITEMS {
            break;
        }
        if status.is_ok() {
            names.push(String::from_utf16_lossy(&buf[..len as usize]));
            idx += 1;
        } else {
            break;
        }
    }
    Ok(names)
}

/// Deletes a named registry value under `root\subkey` if present.
pub fn delete_registry_value(root: HKeyRoot, subkey: &str, value_name: &str) -> WinResult<()> {
    let Some(guard) = open_key_with_sam(root, subkey, KEY_SET_VALUE.0)? else {
        return Ok(());
    };
    let wide_val = to_wide_null(value_name);
    // SAFETY: guard.0 has KEY_SET_VALUE permission and wide_val is NUL-terminated.
    let status = unsafe { RegDeleteValueW(guard.0, PCWSTR(wide_val.as_ptr())) };
    if status.is_ok() || status == ERROR_FILE_NOT_FOUND {
        Ok(())
    } else {
        Err(WinError::Registry {
            key: format!(r"{subkey}\{value_name}"),
            message: format!("Win32 error {}", status.0),
        })
    }
}

/// Reads a string value (`REG_SZ` or `REG_EXPAND_SZ`), checking 64-bit view first then 32-bit view.
pub fn read_registry_string(root: HKeyRoot, subkey: &str, value_name: &str) -> WinResult<Option<String>> {
    for wow in [KEY_WOW64_64KEY.0, KEY_WOW64_32KEY.0] {
        let Some(guard) = open_key_with_sam(root, subkey, KEY_READ.0 | wow)? else {
            continue;
        };
        let wide_val = to_wide_null(value_name);
        let mut reg_type = REG_VALUE_TYPE::default();
        let mut bytes_len: u32 = 0;

        // SAFETY: Query buffer size first with lpdata = None.
        let status_len = unsafe {
            RegQueryValueExW(
                guard.0,
                PCWSTR(wide_val.as_ptr()),
                None,
                Some(&mut reg_type),
                None,
                Some(&mut bytes_len),
            )
        };
        if status_len == ERROR_FILE_NOT_FOUND || bytes_len == 0 {
            continue;
        }
        if status_len.is_err() {
            return Err(WinError::Registry {
                key: format!(r"{subkey}\{value_name}"),
                message: format!("Query size failed: Win32 {}", status_len.0),
            });
        }
        if reg_type != REG_SZ && reg_type != REG_EXPAND_SZ {
            continue;
        }

        let u16_len = (bytes_len as usize).div_ceil(2);
        let mut buf = vec![0u16; u16_len];
        // SAFETY: buf has capacity bytes_len bytes.
        let status_data = unsafe {
            RegQueryValueExW(
                guard.0,
                PCWSTR(wide_val.as_ptr()),
                None,
                Some(&mut reg_type),
                Some(buf.as_mut_ptr() as *mut u8),
                Some(&mut bytes_len),
            )
        };
        if status_data.is_ok() {
            return Ok(Some(utf16_slice_to_string(&buf)));
        }
    }
    Ok(None)
}

/// Reads a `REG_DWORD` value from the given key.
pub fn read_registry_dword(root: HKeyRoot, subkey: &str, value_name: &str) -> WinResult<Option<u32>> {
    let Some(guard) = open_key_with_sam(root, subkey, KEY_READ.0)? else {
        return Ok(None);
    };
    let wide_val = to_wide_null(value_name);
    let mut reg_type = REG_VALUE_TYPE::default();
    let mut val: u32 = 0;
    let mut len: u32 = std::mem::size_of::<u32>() as u32;
    // SAFETY: val is a 4-byte stack buffer matching len.
    let status = unsafe {
        RegQueryValueExW(
            guard.0,
            PCWSTR(wide_val.as_ptr()),
            None,
            Some(&mut reg_type),
            Some((&mut val as *mut u32).cast::<u8>()),
            Some(&mut len),
        )
    };
    if status == ERROR_FILE_NOT_FOUND {
        return Ok(None);
    }
    if status.is_err() {
        return Err(WinError::Registry {
            key: format!(r"{subkey}\{value_name}"),
            message: format!("Win32 error {}", status.0),
        });
    }
    if reg_type == REG_DWORD {
        Ok(Some(val))
    } else {
        Ok(None)
    }
}

/// Exports a registry branch using `reg.exe export <key> <dest> /y` silently.
pub fn export_registry_key(raw_key: &str, dest_reg_file: &Path) -> WinResult<()> {
    let norm = normalize_registry_key(raw_key);
    let out = Command::new("reg.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .args(["export", &norm, &dest_reg_file.to_string_lossy(), "/y"])
        .output()
        .map_err(|e| WinError::Io {
            op: "reg.exe export",
            source: e,
        })?;
    if !out.status.success() {
        return Err(WinError::CommandFailed {
            program: "reg.exe export".to_string(),
            code: out.status.code().unwrap_or(-1),
            stderr: String::from_utf8_lossy(&out.stderr).trim().to_string(),
        });
    }
    Ok(())
}

/// Imports a `.reg` file using `reg.exe import <file>` silently.
pub fn import_registry_file(reg_file: &Path) -> WinResult<()> {
    let out = Command::new("reg.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .args(["import", &reg_file.to_string_lossy()])
        .output()
        .map_err(|e| WinError::Io {
            op: "reg.exe import",
            source: e,
        })?;
    if !out.status.success() {
        return Err(WinError::CommandFailed {
            program: "reg.exe import".to_string(),
            code: out.status.code().unwrap_or(-1),
            stderr: String::from_utf8_lossy(&out.stderr).trim().to_string(),
        });
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn normalize_registry_key_expands_short_hives() {
        assert_eq!(
            normalize_registry_key("HKCU/Software/Valve/Steam/"),
            r"HKEY_CURRENT_USER\Software\Valve\Steam"
        );
        assert_eq!(
            normalize_registry_key("hklm\\SOFTWARE\\Windhawk"),
            r"HKEY_LOCAL_MACHINE\SOFTWARE\Windhawk"
        );
    }

    #[test]
    fn known_windows_registry_key_and_subkeys_exist() {
        assert!(registry_key_exists(
            r"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion"
        ));
        let subs = list_subkeys(HKeyRoot::Hklm, r"SOFTWARE\Microsoft").expect("list_subkeys");
        assert!(!subs.is_empty());
    }
}
