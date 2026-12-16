use std::path::{Path, PathBuf};

use windows::core::{Interface, PCWSTR};
use windows::Win32::Storage::FileSystem::{
    GetFileVersionInfoSizeW, GetFileVersionInfoW, VerQueryValueW,
};
use windows::Win32::System::Com::{
    CoCreateInstance, CoInitializeEx, CoUninitialize, IPersistFile, CLSCTX_INPROC_SERVER,
    COINIT_APARTMENTTHREADED, STGM_READ,
};
use windows::Win32::UI::Shell::{IShellLinkW, ShellLink, SLGP_RAWPATH};

use crate::error::{to_wide_null, utf16_slice_to_string, WinError, WinResult};

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct ShortcutInfo {
    pub target_path: String,
    pub arguments: String,
}

#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct PeVersionInfo {
    pub product_name: String,
    pub company_name: String,
    pub original_filename: String,
    pub internal_name: String,
    pub file_description: String,
}

struct ComGuard(bool);

impl Drop for ComGuard {
    fn drop(&mut self) {
        if self.0 {
            // SAFETY: Paired with successful CoInitializeEx on this thread.
            unsafe {
                CoUninitialize();
            }
        }
    }
}

/// Resolves a Windows `.lnk` shortcut via COM `IShellLinkW` / `IPersistFile`.
pub fn resolve_shortcut(lnk_path: &Path) -> WinResult<ShortcutInfo> {
    if !lnk_path
        .extension()
        .and_then(|e| e.to_str())
        .is_some_and(|e| e.eq_ignore_ascii_case("lnk"))
    {
        return Ok(ShortcutInfo {
            target_path: lnk_path.to_string_lossy().to_string(),
            arguments: String::new(),
        });
    }

    // SAFETY: Initializes STA COM on current thread; guard ensures balanced CoUninitialize.
    let hr = unsafe { CoInitializeEx(None, COINIT_APARTMENTTHREADED) };
    let guard = ComGuard(hr.is_ok());

    // SAFETY: Standard ShellLink CLSID creation.
    let link: IShellLinkW = unsafe { CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER) }
        .map_err(|e| WinError::WinApi {
            op: "CoCreateInstance(ShellLink)",
            source: e,
        })?;
    let persist: IPersistFile = link.cast().map_err(|e| WinError::WinApi {
        op: "IShellLinkW::cast::<IPersistFile>",
        source: e,
    })?;

    let wide_lnk = to_wide_null(&lnk_path.to_string_lossy());
    // SAFETY: wide_lnk is NUL-terminated UTF-16 path.
    unsafe { persist.Load(PCWSTR(wide_lnk.as_ptr()), STGM_READ) }.map_err(|e| WinError::WinApi {
        op: "IPersistFile::Load",
        source: e,
    })?;

    let mut path_buf = vec![0u16; 1024];
    // SAFETY: path_buf is writable UTF-16 buffer.
    unsafe { link.GetPath(&mut path_buf, std::ptr::null_mut(), SLGP_RAWPATH.0 as u32) }.map_err(
        |e| WinError::WinApi {
            op: "IShellLinkW::GetPath",
            source: e,
        },
    )?;

    let mut args_buf = vec![0u16; 2048];
    // SAFETY: args_buf is writable UTF-16 buffer.
    let _ = unsafe { link.GetArguments(&mut args_buf) };
    drop(guard);

    let mut target = utf16_slice_to_string(&path_buf);
    if target.is_empty() {
        target = PathBuf::from(lnk_path).to_string_lossy().to_string();
    }

    Ok(ShortcutInfo {
        target_path: target,
        arguments: utf16_slice_to_string(&args_buf),
    })
}

/// Reads PE FileVersionInfo strings (`ProductName`, `CompanyName`, `OriginalFilename`, `InternalName`, `FileDescription`).
pub fn read_pe_version_info(exe_path: &Path) -> WinResult<PeVersionInfo> {
    let wide_path = to_wide_null(&exe_path.to_string_lossy());
    let mut dummy: u32 = 0;
    // SAFETY: Queries required buffer size for PE version resource.
    let size = unsafe { GetFileVersionInfoSizeW(PCWSTR(wide_path.as_ptr()), Some(&mut dummy)) };
    if size == 0 {
        return Ok(PeVersionInfo::default());
    }

    let mut data = vec![0u8; size as usize];
    // SAFETY: data has exact size returned by GetFileVersionInfoSizeW.
    unsafe {
        GetFileVersionInfoW(
            PCWSTR(wide_path.as_ptr()),
            0,
            size,
            data.as_mut_ptr().cast(),
        )
    }
    .map_err(|e| WinError::WinApi {
        op: "GetFileVersionInfoW",
        source: e,
    })?;

    #[repr(C)]
    #[derive(Clone, Copy)]
    struct LangCodePage {
        language: u16,
        code_page: u16,
    }

    let mut trans_ptr: *mut core::ffi::c_void = std::ptr::null_mut();
    let mut trans_len: u32 = 0;
    let trans_sub = to_wide_null(r"\VarFileInfo\Translation");
    // SAFETY: Queries translation table inside data buffer.
    let ok_trans = unsafe {
        VerQueryValueW(
            data.as_ptr().cast(),
            PCWSTR(trans_sub.as_ptr()),
            &mut trans_ptr,
            &mut trans_len,
        )
    };

    let (lang, cp) = if ok_trans.as_bool()
        && !trans_ptr.is_null()
        && trans_len as usize >= std::mem::size_of::<LangCodePage>()
    {
        // SAFETY: trans_ptr points inside `data` to aligned LangCodePage array.
        let lcp = unsafe { *(trans_ptr.cast::<LangCodePage>()) };
        (lcp.language, lcp.code_page)
    } else {
        (0x0409, 0x04B0)
    };

    let query_field = |field: &str| -> String {
        for (l, c) in [(lang, cp), (0x0409, 0x04B0), (0x0409, 0x04E4)] {
            let sub = to_wide_null(&format!(r"\StringFileInfo\{l:04x}{c:04x}\{field}"));
            let mut val_ptr: *mut core::ffi::c_void = std::ptr::null_mut();
            let mut val_chars: u32 = 0;
            // SAFETY: VerQueryValueW returns pointer into `data` valid for `val_chars` UTF-16 chars.
            let ok = unsafe {
                VerQueryValueW(
                    data.as_ptr().cast(),
                    PCWSTR(sub.as_ptr()),
                    &mut val_ptr,
                    &mut val_chars,
                )
            };
            if ok.as_bool() && !val_ptr.is_null() && val_chars > 0 {
                // SAFETY: val_ptr points to valid UTF-16 string of length val_chars inside `data`.
                let slice = unsafe {
                    std::slice::from_raw_parts(val_ptr.cast::<u16>(), val_chars as usize)
                };
                let s = utf16_slice_to_string(slice).trim().to_string();
                if !s.is_empty() {
                    return s;
                }
            }
        }
        String::new()
    };

    Ok(PeVersionInfo {
        product_name: query_field("ProductName"),
        company_name: query_field("CompanyName"),
        original_filename: query_field("OriginalFilename"),
        internal_name: query_field("InternalName"),
        file_description: query_field("FileDescription"),
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn read_pe_version_from_notepad_works() {
        let sys_root = std::env::var("SystemRoot").unwrap_or_else(|_| r"C:\Windows".to_string());
        let notepad = Path::new(&sys_root).join("System32").join("notepad.exe");
        if notepad.exists() {
            let vi = read_pe_version_info(&notepad).expect("notepad version info");
            assert!(
                !vi.product_name.is_empty() || !vi.original_filename.is_empty(),
                "expected non-empty version fields for notepad.exe"
            );
        }
    }
}
