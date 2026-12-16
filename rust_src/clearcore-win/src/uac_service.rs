use std::os::windows::process::CommandExt;
use std::path::{Path, PathBuf};
use std::process::Command;

use windows::core::PCWSTR;
use windows::Win32::Foundation::{CloseHandle, HANDLE};
use windows::Win32::Security::{GetTokenInformation, TokenElevation, TOKEN_ELEVATION, TOKEN_QUERY};
use windows::Win32::Storage::FileSystem::{GetDriveTypeW, GetLogicalDrives};
use windows::Win32::System::Threading::{GetCurrentProcess, OpenProcessToken};
use windows::Win32::UI::Shell::ShellExecuteW;
use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;

use crate::error::{to_wide_null, WinError, WinResult};

const CREATE_NO_WINDOW: u32 = 0x0800_0000;
const DRIVE_FIXED: u32 = 3;

struct HandleGuard(HANDLE);

impl Drop for HandleGuard {
    fn drop(&mut self) {
        if !self.0.is_invalid() {
            // SAFETY: handle was opened by OpenProcessToken.
            unsafe {
                let _ = CloseHandle(self.0);
            }
        }
    }
}

/// Checks whether the current process holds an elevated administrator token.
pub fn is_running_as_administrator() -> WinResult<bool> {
    let mut token = HANDLE::default();
    // SAFETY: OpenProcessToken queries the current pseudo-handle for TOKEN_QUERY access.
    unsafe { OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &mut token) }.map_err(|e| {
        WinError::WinApi {
            op: "OpenProcessToken",
            source: e,
        }
    })?;
    let guard = HandleGuard(token);

    let mut elevation = TOKEN_ELEVATION::default();
    let mut ret_len: u32 = 0;
    // SAFETY: elevation struct matches TokenElevation size.
    unsafe {
        GetTokenInformation(
            guard.0,
            TokenElevation,
            Some((&mut elevation as *mut TOKEN_ELEVATION).cast()),
            std::mem::size_of::<TOKEN_ELEVATION>() as u32,
            &mut ret_len,
        )
    }
    .map_err(|e| WinError::WinApi {
        op: "GetTokenInformation",
        source: e,
    })?;

    Ok(elevation.TokenIsElevated != 0)
}

/// Prompts UAC elevation to launch `exe_path` with optional `args`.
pub fn launch_elevated(exe_path: &Path, args: Option<&str>) -> WinResult<()> {
    let verb = to_wide_null("runas");
    let file = to_wide_null(&exe_path.to_string_lossy());
    let params = args.map(to_wide_null);
    let params_ptr = params
        .as_ref()
        .map_or(PCWSTR::null(), |v| PCWSTR(v.as_ptr()));

    // SAFETY: NUL-terminated UTF-16 strings passed to ShellExecuteW.
    let hinst = unsafe {
        ShellExecuteW(
            None,
            PCWSTR(verb.as_ptr()),
            PCWSTR(file.as_ptr()),
            params_ptr,
            PCWSTR::null(),
            SW_SHOWNORMAL,
        )
    };
    if (hinst.0 as isize) <= 32 {
        return Err(WinError::InvalidArg {
            op: "ShellExecuteW(runas)",
            message: format!("UAC launch failed with code {}", hinst.0 as isize),
        });
    }
    Ok(())
}

/// Queries whether a Windows service (e.g. `WindhawkService`) is currently in RUNNING state.
pub fn is_service_running(service_name: &str) -> WinResult<bool> {
    let out = Command::new("sc.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .args(["query", service_name])
        .output()
        .map_err(|e| WinError::Io {
            op: "sc.exe query",
            source: e,
        })?;
    if !out.status.success() {
        return Ok(false);
    }
    let text = String::from_utf8_lossy(&out.stdout).to_ascii_uppercase();
    Ok(text.contains("RUNNING"))
}

/// Starts or stops a Windows service using `sc.exe` (requires admin privileges for protected services).
pub fn control_service(service_name: &str, start: bool) -> WinResult<()> {
    let action = if start { "start" } else { "stop" };
    let out = Command::new("sc.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .args([action, service_name])
        .output()
        .map_err(|e| WinError::Io {
            op: "sc.exe control",
            source: e,
        })?;
    if !out.status.success() {
        return Err(WinError::CommandFailed {
            program: format!("sc.exe {action} {service_name}"),
            code: out.status.code().unwrap_or(-1),
            stderr: String::from_utf8_lossy(&out.stderr).trim().to_string(),
        });
    }
    Ok(())
}

/// Returns all fixed drives currently available (e.g. `C:\`, `D:\`).
pub fn get_ready_fixed_drives() -> Vec<PathBuf> {
    let mut drives = Vec::new();
    // SAFETY: GetLogicalDrives takes no parameters and returns a bitmask of drive letters A..Z.
    let mask = unsafe { GetLogicalDrives() };
    for i in 0..26u8 {
        if (mask & (1u32 << i)) == 0 {
            continue;
        }
        let letter = (b'A' + i) as char;
        let root = format!(r"{letter}:\");
        let wide = to_wide_null(&root);
        // SAFETY: wide is NUL-terminated drive root path.
        let dtype = unsafe { GetDriveTypeW(PCWSTR(wide.as_ptr())) };
        if dtype == DRIVE_FIXED {
            let p = PathBuf::from(&root);
            if p.exists() {
                drives.push(p);
            }
        }
    }
    drives
}

/// Checks if any of the given process image names (e.g. `"chrome.exe"`) are currently running.
pub fn find_running_processes(exe_names: &[&str]) -> WinResult<Vec<String>> {
    if exe_names.is_empty() {
        return Ok(Vec::new());
    }
    let out = Command::new("tasklist.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .args(["/FO", "CSV", "/NH"])
        .output()
        .map_err(|e| WinError::Io {
            op: "tasklist.exe",
            source: e,
        })?;
    if !out.status.success() {
        return Ok(Vec::new());
    }

    let stdout = String::from_utf8_lossy(&out.stdout);
    let mut running = Vec::new();
    for line in stdout.lines() {
        let trimmed = line.trim();
        if let Some(after_quote) = trimmed.strip_prefix('"') {
            if let Some(end_quote) = after_quote.find('"') {
                let proc_name = &after_quote[..end_quote];
                if exe_names.iter().any(|e| e.eq_ignore_ascii_case(proc_name))
                    && !running
                        .iter()
                        .any(|r: &String| r.eq_ignore_ascii_case(proc_name))
                {
                    running.push(proc_name.to_string());
                }
            }
        }
    }
    Ok(running)
}
