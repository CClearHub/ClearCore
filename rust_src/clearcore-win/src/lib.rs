#![cfg_attr(not(test), deny(clippy::unwrap_used, clippy::expect_used))]

pub mod error;
pub mod fs_win;
pub mod known_folders;
pub mod registry;
pub mod schedule_shutdown;
pub mod shortcut_pe;
pub mod uac_service;
pub mod window_chrome;

pub use error::{WinError, WinResult};
