use std::fs;
use std::os::windows::process::CommandExt;
use std::path::Path;
use std::process::Command;

use windows::core::PCWSTR;
use windows::Win32::Foundation::{CloseHandle, HANDLE, HWND, WAIT_ABANDONED, WAIT_OBJECT_0};
use windows::Win32::System::Shutdown::{ShutdownBlockReasonCreate, ShutdownBlockReasonDestroy};
use windows::Win32::System::Threading::{
    CreateMutexW, ReleaseMutex, SetProcessShutdownParameters, WaitForSingleObject,
};

use crate::error::{to_wide_null, WinError, WinResult};
use crate::registry::{delete_registry_value, list_value_names, read_registry_string, HKeyRoot};

const CREATE_NO_WINDOW: u32 = 0x0800_0000;

pub const ACTIVE_STARTUP_TASK: &str = "ClearCore_Startup";
pub const ACTIVE_SHUTDOWN_TASK: &str = "ClearCore_Shutdown";
const LEGACY_STARTUP_TASKS: [&str; 2] = ["Savero_Startup", "Backuper_Startup"];
const LEGACY_SHUTDOWN_TASKS: [&str; 2] = ["Savero_Shutdown", "Backuper_Shutdown"];
const RUN_SUBKEY: &str = r"Software\Microsoft\Windows\CurrentVersion\Run";
const TRACKED_RUN_VALUES: [&str; 6] = [
    "ClearCore",
    "ClearCore_Startup",
    "Savero",
    "Savero_Startup",
    "Backuper",
    "Backuper_Startup",
];

#[derive(Debug, Clone, Default)]
pub struct SystemScheduleState {
    pub clearcore_startup_exists: bool,
    pub clearcore_startup_access_denied: bool,
    pub startup_task_needs_update: bool,
    pub legacy_startup_tasks_found: Vec<String>,

    pub clearcore_shutdown_exists: bool,
    pub clearcore_shutdown_access_denied: bool,
    pub shutdown_task_needs_update: bool,
    pub legacy_shutdown_tasks_found: Vec<String>,

    pub hkcu_run_entries: Vec<String>,
    pub hklm_run_entries: Vec<String>,
}

impl SystemScheduleState {
    pub fn has_any_startup_trigger(&self) -> bool {
        self.clearcore_startup_exists
            || !self.legacy_startup_tasks_found.is_empty()
            || !self.hkcu_run_entries.is_empty()
            || !self.hklm_run_entries.is_empty()
    }

    pub fn has_any_shutdown_trigger(&self) -> bool {
        self.clearcore_shutdown_exists || !self.legacy_shutdown_tasks_found.is_empty()
    }
}

#[derive(Debug, Clone, Default)]
pub struct TaskSyncResult {
    pub success: bool,
    pub access_denied: bool,
    pub effective_startup_enabled: bool,
    pub effective_shutdown_enabled: bool,
    pub errors: Vec<String>,
    pub cleaned_legacy_items: Vec<String>,
}

/// Cross-process Windows named mutex guard protecting concurrent backup execution & ZIP writes.
pub struct BackupMutexGuard {
    handle: HANDLE,
    acquired: bool,
}

impl BackupMutexGuard {
    pub fn acquire(name: &str, timeout_ms: u32) -> WinResult<Self> {
        let wide = to_wide_null(name);
        // SAFETY: wide is NUL-terminated UTF-16 mutex name.
        let handle = unsafe { CreateMutexW(None, false, PCWSTR(wide.as_ptr())) }.map_err(|e| {
            WinError::WinApi {
                op: "CreateMutexW",
                source: e,
            }
        })?;
        // SAFETY: handle is a valid mutex handle.
        let wait = unsafe { WaitForSingleObject(handle, timeout_ms) };
        let acquired = wait == WAIT_OBJECT_0 || wait == WAIT_ABANDONED;
        if !acquired {
            // SAFETY: close unacquired handle cleanly.
            unsafe {
                let _ = CloseHandle(handle);
            }
            return Err(WinError::InvalidArg {
                op: "WaitForSingleObject(BackupMutex)",
                message: "Another backup operation is already running".to_string(),
            });
        }
        Ok(Self { handle, acquired })
    }
}

impl Drop for BackupMutexGuard {
    fn drop(&mut self) {
        if !self.handle.is_invalid() {
            if self.acquired {
                // SAFETY: current thread owns the mutex.
                unsafe {
                    let _ = ReleaseMutex(self.handle);
                }
            }
            // SAFETY: handle was opened by CreateMutexW.
            unsafe {
                let _ = CloseHandle(self.handle);
            }
        }
    }
}

/// RAII guard for Windows `ShutdownBlockReasonCreate` / `ShutdownBlockReasonDestroy`.
pub struct ShutdownBlocker {
    hwnd: HWND,
    reason_created: bool,
}

impl ShutdownBlocker {
    pub fn ensure_early_shutdown_order() -> WinResult<()> {
        // SAFETY: Requests early shutdown notification priority (0x3FF, flags = 0).
        unsafe { SetProcessShutdownParameters(0x3FF, 0) }.map_err(|e| WinError::WinApi {
            op: "SetProcessShutdownParameters",
            source: e,
        })
    }

    pub fn new(raw_hwnd: isize, reason: &str) -> WinResult<Self> {
        let _ = Self::ensure_early_shutdown_order();
        let hwnd = HWND(raw_hwnd as *mut core::ffi::c_void);
        if hwnd.0.is_null() {
            return Ok(Self {
                hwnd,
                reason_created: false,
            });
        }
        let safe_reason = if reason.trim().is_empty() {
            "ClearCore: saving backup before shutdown..."
        } else {
            reason
        };
        let wide = to_wide_null(safe_reason);
        // SAFETY: hwnd is a valid window handle and wide is NUL-terminated UTF-16.
        unsafe { ShutdownBlockReasonCreate(hwnd, PCWSTR(wide.as_ptr())) }.map_err(|e| {
            WinError::WinApi {
                op: "ShutdownBlockReasonCreate",
                source: e,
            }
        })?;
        Ok(Self {
            hwnd,
            reason_created: true,
        })
    }
}

impl Drop for ShutdownBlocker {
    fn drop(&mut self) {
        if self.reason_created && !self.hwnd.0.is_null() {
            // SAFETY: Paired with successful ShutdownBlockReasonCreate on this HWND.
            unsafe {
                let _ = ShutdownBlockReasonDestroy(self.hwnd);
            }
        }
    }
}

enum TaskQuery {
    Exists(String),
    Missing,
    AccessDenied,
}

fn query_schtask(task_name: &str) -> WinResult<TaskQuery> {
    let out = Command::new("schtasks.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .args(["/Query", "/TN", task_name, "/XML"])
        .output()
        .map_err(|e| WinError::Io {
            op: "schtasks.exe /Query",
            source: e,
        })?;

    if out.status.success() {
        return Ok(TaskQuery::Exists(
            String::from_utf8_lossy(&out.stdout).to_string(),
        ));
    }

    let stderr_lower = String::from_utf8_lossy(&out.stderr).to_ascii_lowercase();
    if stderr_lower.contains("access is denied") || stderr_lower.contains("отказано в доступе")
    {
        Ok(TaskQuery::AccessDenied)
    } else {
        Ok(TaskQuery::Missing)
    }
}

fn is_tracked_run_entry(val_name: &str, data: Option<&str>) -> bool {
    if TRACKED_RUN_VALUES
        .iter()
        .any(|name| name.eq_ignore_ascii_case(val_name))
    {
        return true;
    }
    if let Some(d) = data {
        let lower = d.to_ascii_lowercase();
        return lower.contains("clearcore.exe")
            || lower.contains("savero.exe")
            || lower.contains("backuper.exe");
    }
    false
}

fn find_run_entries_in_root(root: HKeyRoot) -> Vec<String> {
    let mut found = Vec::new();
    if let Ok(names) = list_value_names(root, RUN_SUBKEY) {
        for name in names {
            let val = read_registry_string(root, RUN_SUBKEY, &name)
                .ok()
                .flatten();
            if is_tracked_run_entry(&name, val.as_deref()) {
                found.push(name);
            }
        }
    }
    found
}

fn task_xml_needs_update(xml: &str, exe_path: Option<&Path>, expected_arg: &str) -> bool {
    let Some(exe) = exe_path else {
        return false;
    };
    let lower_xml = xml.to_ascii_lowercase();
    let exe_lower = exe.to_string_lossy().to_ascii_lowercase();
    !lower_xml.contains(&exe_lower) || !lower_xml.contains(&expected_arg.to_ascii_lowercase())
}

/// Inspects real Windows Task Scheduler & `Run` registry keys matching `ScheduleManager.InspectSystemState`.
pub fn inspect_system_state(current_exe: Option<&Path>) -> WinResult<SystemScheduleState> {
    let mut state = SystemScheduleState::default();

    match query_schtask(ACTIVE_STARTUP_TASK)? {
        TaskQuery::Exists(xml) => {
            state.clearcore_startup_exists = true;
            state.startup_task_needs_update = task_xml_needs_update(&xml, current_exe, "--startup");
        }
        TaskQuery::AccessDenied => state.clearcore_startup_access_denied = true,
        TaskQuery::Missing => {}
    }

    match query_schtask(ACTIVE_SHUTDOWN_TASK)? {
        TaskQuery::Exists(xml) => {
            state.clearcore_shutdown_exists = true;
            state.shutdown_task_needs_update =
                task_xml_needs_update(&xml, current_exe, "--shutdown");
        }
        TaskQuery::AccessDenied => state.clearcore_shutdown_access_denied = true,
        TaskQuery::Missing => {}
    }

    for legacy in LEGACY_STARTUP_TASKS {
        if matches!(query_schtask(legacy), Ok(TaskQuery::Exists(_))) {
            state.legacy_startup_tasks_found.push(legacy.to_string());
        }
    }
    for legacy in LEGACY_SHUTDOWN_TASKS {
        if matches!(query_schtask(legacy), Ok(TaskQuery::Exists(_))) {
            state.legacy_shutdown_tasks_found.push(legacy.to_string());
        }
    }

    state.hkcu_run_entries = find_run_entries_in_root(HKeyRoot::Hkcu);
    state.hklm_run_entries = find_run_entries_in_root(HKeyRoot::Hklm);

    Ok(state)
}

fn xml_escape(s: &str) -> String {
    s.replace('&', "&amp;")
        .replace('<', "&lt;")
        .replace('>', "&gt;")
        .replace('"', "&quot;")
        .replace('\'', "&apos;")
}

fn build_task_xml(exe_path: &Path, arguments: &str, is_shutdown_event: bool) -> String {
    let domain = std::env::var("USERDOMAIN").unwrap_or_default();
    let user = std::env::var("USERNAME").unwrap_or_else(|_| "User".to_string());
    let full_user = if domain.is_empty() {
        user
    } else {
        format!(r"{domain}\{user}")
    };
    let esc_user = xml_escape(&full_user);
    let esc_exe = xml_escape(&exe_path.to_string_lossy());
    let esc_args = xml_escape(arguments);

    let trigger_xml = if is_shutdown_event {
        "    <EventTrigger>\r\n      <Enabled>true</Enabled>\r\n      <Subscription>&lt;QueryList&gt;&lt;Query Id=\"0\" Path=\"System\"&gt;&lt;Select Path=\"System\"&gt;*[System[(EventID=1074)]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>\r\n    </EventTrigger>"
            .to_string()
    } else {
        format!(
            "    <LogonTrigger>\r\n      <Enabled>true</Enabled>\r\n      <UserId>{esc_user}</UserId>\r\n    </LogonTrigger>"
        )
    };

    format!(
        "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n\
<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n\
  <RegistrationInfo>\r\n\
    <Description>ClearCore automatic backup task</Description>\r\n\
  </RegistrationInfo>\r\n\
  <Triggers>\r\n\
{trigger_xml}\r\n\
  </Triggers>\r\n\
  <Principals>\r\n\
    <Principal id=\"Author\">\r\n\
      <UserId>{esc_user}</UserId>\r\n\
      <LogonType>InteractiveToken</LogonType>\r\n\
      <RunLevel>LeastPrivilege</RunLevel>\r\n\
    </Principal>\r\n\
  </Principals>\r\n\
  <Settings>\r\n\
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n\
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n\
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n\
    <AllowHardTerminate>true</AllowHardTerminate>\r\n\
    <StartWhenAvailable>false</StartWhenAvailable>\r\n\
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n\
    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n\
    <Enabled>true</Enabled>\r\n\
    <Hidden>false</Hidden>\r\n\
    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n\
    <DisallowStartOnRemoteAppSession>false</DisallowStartOnRemoteAppSession>\r\n\
    <UseUnifiedSchedulingEngine>true</UseUnifiedSchedulingEngine>\r\n\
    <WakeToRun>false</WakeToRun>\r\n\
    <ExecutionTimeLimit>PT72H</ExecutionTimeLimit>\r\n\
    <Priority>7</Priority>\r\n\
  </Settings>\r\n\
  <Actions Context=\"Author\">\r\n\
    <Exec>\r\n\
      <Command>\"{esc_exe}\"</Command>\r\n\
      <Arguments>{esc_args}</Arguments>\r\n\
    </Exec>\r\n\
  </Actions>\r\n\
</Task>\r\n"
    )
}

fn write_utf16_le_bom(path: &Path, text: &str) -> WinResult<()> {
    let mut bytes = Vec::with_capacity(2 + text.len() * 2);
    bytes.push(0xFF);
    bytes.push(0xFE);
    for unit in text.encode_utf16() {
        bytes.extend_from_slice(&unit.to_le_bytes());
    }
    fs::write(path, bytes).map_err(|e| WinError::Io {
        op: "write task xml",
        source: e,
    })
}

fn create_task_via_xml(
    task_name: &str,
    exe_path: &Path,
    arguments: &str,
    is_shutdown_event: bool,
) -> (bool, bool, Option<String>) {
    let nonce = std::process::id();
    let tmp_xml = std::env::temp_dir().join(format!("clearcore_task_{task_name}_{nonce}.xml"));
    let xml = build_task_xml(exe_path, arguments, is_shutdown_event);
    if let Err(err) = write_utf16_le_bom(&tmp_xml, &xml) {
        return (false, false, Some(err.to_string()));
    }

    let out = Command::new("schtasks.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .args(["/Create", "/TN", task_name, "/XML", &tmp_xml.to_string_lossy(), "/F"])
        .output();
    let _ = fs::remove_file(&tmp_xml);

    match out {
        Ok(o) if o.status.success() => (true, false, None),
        Ok(o) => {
            let msg = format!(
                "{} {}",
                String::from_utf8_lossy(&o.stderr),
                String::from_utf8_lossy(&o.stdout)
            )
            .trim()
            .to_string();
            let denied = msg.to_ascii_lowercase().contains("access is denied")
                || msg.to_ascii_lowercase().contains("отказано в доступе");
            (false, denied, Some(msg))
        }
        Err(err) => (false, false, Some(err.to_string())),
    }
}

fn delete_task(task_name: &str) -> (bool, bool, Option<String>) {
    let out = Command::new("schtasks.exe")
        .creation_flags(CREATE_NO_WINDOW)
        .args(["/Delete", "/TN", task_name, "/F"])
        .output();
    match out {
        Ok(o) if o.status.success() => (true, false, None),
        Ok(o) => {
            let msg = format!(
                "{} {}",
                String::from_utf8_lossy(&o.stderr),
                String::from_utf8_lossy(&o.stdout)
            )
            .trim()
            .to_string();
            let lower = msg.to_ascii_lowercase();
            if lower.contains("does not exist") || lower.contains("не удается найти") {
                return (true, false, None);
            }
            let denied =
                lower.contains("access is denied") || lower.contains("отказано в доступе");
            (false, denied, Some(msg))
        }
        Err(err) => (false, false, Some(err.to_string())),
    }
}

/// Synchronizes Windows Task Scheduler & `Run` entries with desired `auto_startup` / `auto_shutdown` state,
/// clearing any legacy Savero/Backuper tasks or zombie Run keys.
pub fn update_tasks(exe_path: &Path, auto_startup: bool, auto_shutdown: bool) -> TaskSyncResult {
    let mut res = TaskSyncResult::default();
    let Ok(initial) = inspect_system_state(Some(exe_path)) else {
        res.errors.push("Failed to inspect system schedule state".to_string());
        return res;
    };

    for legacy in initial
        .legacy_startup_tasks_found
        .iter()
        .chain(initial.legacy_shutdown_tasks_found.iter())
    {
        let (ok, denied, err) = delete_task(legacy);
        if ok {
            res.cleaned_legacy_items.push(format!("Task: {legacy}"));
        } else {
            res.access_denied |= denied;
            if let Some(m) = err {
                res.errors.push(format!("Delete `{legacy}`: {m}"));
            }
        }
    }

    for val in &initial.hkcu_run_entries {
        if let Err(err) = delete_registry_value(HKeyRoot::Hkcu, RUN_SUBKEY, val) {
            res.errors.push(format!("HKCU\\Run\\{val}: {err}"));
        } else {
            res.cleaned_legacy_items.push(format!("HKCU\\Run\\{val}"));
        }
    }
    for val in &initial.hklm_run_entries {
        if let Err(err) = delete_registry_value(HKeyRoot::Hklm, RUN_SUBKEY, val) {
            res.access_denied = true;
            res.errors.push(format!("HKLM\\Run\\{val}: {err}"));
        } else {
            res.cleaned_legacy_items.push(format!("HKLM\\Run\\{val}"));
        }
    }

    if auto_startup {
        if !initial.clearcore_startup_exists || initial.startup_task_needs_update {
            let (ok, denied, err) =
                create_task_via_xml(ACTIVE_STARTUP_TASK, exe_path, "--startup", false);
            res.access_denied |= denied;
            if !ok {
                if let Some(m) = err {
                    res.errors.push(format!("Create `{ACTIVE_STARTUP_TASK}`: {m}"));
                }
            }
        }
    } else if initial.clearcore_startup_exists || initial.clearcore_startup_access_denied {
        let (ok, denied, err) = delete_task(ACTIVE_STARTUP_TASK);
        res.access_denied |= denied;
        if !ok {
            if let Some(m) = err {
                res.errors.push(format!("Delete `{ACTIVE_STARTUP_TASK}`: {m}"));
            }
        }
    }

    if auto_shutdown {
        if !initial.clearcore_shutdown_exists || initial.shutdown_task_needs_update {
            let (ok, denied, err) =
                create_task_via_xml(ACTIVE_SHUTDOWN_TASK, exe_path, "--shutdown", true);
            res.access_denied |= denied;
            if !ok {
                if let Some(m) = err {
                    res.errors.push(format!("Create `{ACTIVE_SHUTDOWN_TASK}`: {m}"));
                }
            }
        }
    } else if initial.clearcore_shutdown_exists || initial.clearcore_shutdown_access_denied {
        let (ok, denied, err) = delete_task(ACTIVE_SHUTDOWN_TASK);
        res.access_denied |= denied;
        if !ok {
            if let Some(m) = err {
                res.errors.push(format!("Delete `{ACTIVE_SHUTDOWN_TASK}`: {m}"));
            }
        }
    }

    if let Ok(final_state) = inspect_system_state(Some(exe_path)) {
        res.effective_startup_enabled = final_state.has_any_startup_trigger();
        res.effective_shutdown_enabled = final_state.has_any_shutdown_trigger();
    }
    res.success = res.errors.is_empty()
        && res.effective_startup_enabled == auto_startup
        && res.effective_shutdown_enabled == auto_shutdown;
    res
}
