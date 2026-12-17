use std::collections::HashSet;
use std::path::PathBuf;

use clearcore_core::i18n::Language;
use clearcore_core::models::{
    AppConfig, AppUpdateInfo, DetectedGame, ProgramDetectionResult,
};
use clearcore_win::window_chrome::ResizeEdge;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum FilterTab {
    All,
    Games,
    Apps,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum SettingsTab {
    General,
    Appearance,
}

#[derive(Debug, Clone)]
pub enum PromptTarget {
    ExclusionPath,
    ExclusionRegistry,
}

#[derive(Debug, Clone)]
pub enum ConfirmAction {
    BackupNow,
    DeleteItem(String),
    ElevateAdminForTasks,
    ApplyUpdate(String),
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum ColorField {
    Accent,
    Background,
    Text,
    Constellation,
}

#[derive(Debug, Clone)]
pub enum Overlay {
    Settings,
    ColorPicker {
        field: ColorField,
        hex_input: String,
        hue: f32,
        sat: f32,
        val: f32,
    },
    Restore {
        selected_ids: HashSet<String>,
        uac_needed: bool,
        running_browsers: Vec<String>,
    },
    Scanner {
        scanning: bool,
        search: String,
        results: Vec<DetectedGame>,
    },
    AddProgram {
        name: String,
        is_game: bool,
        paths: Vec<String>,
        registry_keys: Vec<String>,
        description: String,
        status_msg: String,
    },
    Info {
        title: String,
        body: String,
    },
    Alert {
        title: String,
        body: String,
        is_error: bool,
    },
    Confirm {
        title: String,
        body: String,
        action: ConfirmAction,
    },
    Prompt {
        title: String,
        label: String,
        value: String,
        target: PromptTarget,
    },
    AddRedirect {
        source: String,
        target: String,
    },
}

#[derive(Debug, Clone)]
pub enum Message {
    NoOp,
    TickBackground,
    TickSpinner,
    TickSocialShimmer(f32),
    WindowResized(f32, f32),
    WindowMaximizedState(bool),
    FileDropped(PathBuf),
    EscapePressed,
    DragStripPressed,
    MinimizeWindow,
    ToggleMaximizeWindow,
    CloseWindow,
    StartResize(ResizeEdge),
    PerformResize(u64, ResizeEdge),
    HookWindow(u64),

    // Main screen navigation & cards
    SetFilterTab(FilterTab),
    ToggleCardExpand(String),
    ToggleItemEnabled(String, bool),
    DeleteItemRequested(String),
    OpenBackupDir(String),
    OpenLiveDir(String),
    OpenStorageRoot,
    OpenUrl(String),

    // Overlays
    OpenSettings(SettingsTab),
    SwitchSettingsTab(SettingsTab),
    OpenRestore,
    OpenScanner,
    OpenAddProgram,
    CloseOverlay,
    ConfirmActionProceed(ConfirmAction),
    ShowInfo(String, String),

    // Backup & Restore async
    RequestBackupNow,
    RunBackupStart,
    BackupFinished(Result<(AppConfig, usize, i64), String>),
    ToggleRestoreItem(String, bool),
    RestoreSelectAll(bool),
    RunRestoreStart,
    RestoreFinished(Result<usize, String>),

    // Scanner async
    ScannerSearchChanged(String),
    ToggleScannedGame(String, bool),
    ScannerSelectMode(ScannerSelectKind),
    ScanGamesFinished(Vec<DetectedGame>),
    AddSelectedScannedGames,

    // Add Program / Item
    AddProgPickFile,
    AddProgPickFolder,
    AddProgDetectionReady(ProgramDetectionResult),
    AddProgNameChanged(String),
    AddProgTypeChanged(bool),
    AddProgPathChanged(usize, String),
    AddProgAddPathRow,
    AddProgRemovePathRow(usize),
    AddProgRegistryChanged(usize, String),
    AddProgAddRegistryRow,
    AddProgRemoveRegistryRow(usize),
    AddProgDescChanged(String),
    AddProgSave,

    // Settings -> General
    SetLanguage(Language),
    ToggleAutoUpdates(bool),
    CheckUpdatesNow,
    UpdatesChecked {
        info: AppUpdateInfo,
        manual: bool,
    },
    ApplyPendingUpdate,
    UpdateApplyFinished(Result<PathBuf, String>),
    ToggleBgAnim(bool),
    ToggleOverrideThreads(bool),
    ToggleExcludeScreenshots(bool),
    ToggleShowDeselected(bool),
    ToggleShowUnchanged(bool),
    ToggleShowUnscanned(bool),
    ToggleCloudExclude(CloudStoreKind, bool),
    AdjustFullLimit(i32),
    AdjustDiffLimit(i32),
    SetBackupFormat(String),
    ToggleAutoStartup(bool),
    ToggleAutoShutdown(bool),
    TasksSyncFinished(Result<(bool, bool, bool, Vec<String>), String>),
    ToggleOnlyConstructive(bool),
    ToggleLightMods(bool),
    BackupFolderChanged(String),
    BrowseBackupFolder,
    ManifestUrlChanged(String),
    UpdateManifestNow,
    ManifestUpdated(Option<AppConfig>, Result<(), String>),

    // Rclone
    RclonePathChanged(String),
    BrowseRcloneExe,
    DownloadRclone,
    RcloneStatusLoaded {
        found_path: Option<String>,
        version: Option<String>,
        remotes: Vec<String>,
    },
    SetRcloneRemote(String),
    RcloneArgsChanged(String),
    SyncCloudNow,
    SyncCloudFinished(Result<String, String>),
    ToggleSyncCloudOnBackup(bool),

    // Roots, Exclusions, Redirects
    AddRootFolder,
    SetRootStore(usize, String),
    RemoveRootFolder(usize),
    AddExclusionFolder,
    AddExclusionFile,
    OpenPrompt(PromptTarget),
    PromptValueChanged(String),
    PromptSubmit,
    RemoveExclusionPath(usize),
    RemoveExclusionRegistry(usize),
    ToggleReverseRedirects(bool),
    OpenAddRedirect,
    RedirectSourceChanged(String),
    RedirectTargetChanged(String),
    BrowseRedirectSource,
    BrowseRedirectTarget,
    SubmitRedirect,
    RemoveRedirect(usize),

    // Settings -> Appearance
    SetThemeMode(String),
    ToggleThemeDropdown,
    SetThemePreset(String),
    OpenColorPicker(ColorField),
    ColorPickerHexChanged(String),
    ColorPickerHsvChanged(f32, f32, f32),
    ApplyColorPicker,
    ResetColorField(ColorField),
    SetContrast(u8),
    ChooseWallpaper,
    RemoveWallpaper,
    SetWallpaperShowOn(String),
    SetWallpaperEffect(String),
    SetWallpaperScaling(String),
    SetWallpaperOpacity(u8),
    SetWallpaperSettingsOpacity(u8),
    SetWallpaperBlur(u8),
    ToggleWallpaperSmoothFade(bool),
    WallpaperLoaded(u64, Option<iced::widget::image::Handle>),
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum CloudStoreKind {
    Epic,
    Gog,
    Origin,
    Steam,
    Uplay,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum ScannerSelectKind {
    All,
    None,
    NewOnly,
}

pub fn format_bytes(bytes: i64) -> String {
    if bytes <= 0 {
        return "0 B".to_string();
    }
    let b = bytes as f64;
    if b < 1024.0 {
        format!("{bytes} B")
    } else if b < 1024.0 * 1024.0 {
        format!("{:.1} KB", b / 1024.0)
    } else if b < 1024.0 * 1024.0 * 1024.0 {
        format!("{:.2} MB", b / (1024.0 * 1024.0))
    } else {
        format!("{:.2} GB", b / (1024.0 * 1024.0 * 1024.0))
    }
}
