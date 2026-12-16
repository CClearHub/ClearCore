#![cfg_attr(not(test), deny(clippy::unwrap_used, clippy::expect_used))]

pub mod backup;
pub mod config;
pub mod detector;
pub mod error;
pub mod filters;
pub mod i18n;
pub mod models;
pub mod paths;
pub mod profiles;
pub mod rclone;
pub mod scanner;
pub mod steam_stores;
pub mod updater;

pub use error::{CoreError, CoreResult};
pub use models::{
    AppConfig, AppUpdateInfo, ArchiveBaselineState, BackupItem, DetectedGame,
    ProgramDetectionResult, RedirectRule, RootFolder, ThemePresetInfo, UpdateCheckResult,
};
