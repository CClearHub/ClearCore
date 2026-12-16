use std::collections::HashMap;
use std::path::Path;

use chrono::Local;
use serde::{Deserialize, Deserializer, Serialize};

pub const DEFAULT_MANIFEST_URL: &str =
    "https://raw.githubusercontent.com/reonsyy/ClearCore/main/data/manifest.yaml";
pub const CURRENT_VERSION: &str = "2.0.1";
pub const LATEST_RELEASE_API: &str =
    "https://api.github.com/repos/CClearHub/ClearCore/releases/latest";
pub const LATEST_RELEASE_WEB: &str =
    "https://github.com/CClearHub/ClearCore/releases/latest";

fn de_null_default<'de, D, T>(deserializer: D) -> Result<T, D::Error>
where
    T: Default + Deserialize<'de>,
    D: Deserializer<'de>,
{
    let opt = Option::<T>::deserialize(deserializer)?;
    Ok(opt.unwrap_or_default())
}

fn de_true_if_null<'de, D>(deserializer: D) -> Result<bool, D::Error>
where
    D: Deserializer<'de>,
{
    let opt = Option::<bool>::deserialize(deserializer)?;
    Ok(opt.unwrap_or(true))
}

fn default_true() -> bool {
    true
}

fn default_language() -> String {
    "ru".to_string()
}

fn default_theme() -> String {
    "dark".to_string()
}

fn default_theme_preset() -> String {
    "ClearCore Midnight".to_string()
}

fn default_accent() -> String {
    "#818CF8".to_string()
}

fn default_background() -> String {
    "#0F1117".to_string()
}

fn default_text() -> String {
    "#F1F5F9".to_string()
}

fn default_constellation() -> String {
    "#A78BFA".to_string()
}

fn default_contrast() -> i32 {
    50
}

fn default_glass_style() -> String {
    "off".to_string()
}

fn default_wallpaper_show_on() -> String {
    "all".to_string()
}

fn default_wallpaper_effect() -> String {
    "none".to_string()
}

fn default_wallpaper_scaling() -> String {
    "fill".to_string()
}

fn default_wallpaper_opacity() -> i32 {
    70
}

fn default_wallpaper_settings_opacity() -> i32 {
    30
}

fn default_backup_folder() -> String {
    "Storage".to_string()
}

fn default_max_zip_keep() -> i32 {
    7
}

fn default_backup_format() -> String {
    "both".to_string()
}

fn default_manifest_url() -> String {
    DEFAULT_MANIFEST_URL.to_string()
}

fn default_rclone_args() -> String {
    "--fast-list --ignore-checksum".to_string()
}

fn default_now_stamp() -> String {
    Local::now().format("%Y-%m-%d %H:%M:%S").to_string()
}

#[derive(Debug, Clone, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(default)]
pub struct RedirectRule {
    #[serde(deserialize_with = "de_null_default")]
    pub source: String,
    #[serde(deserialize_with = "de_null_default")]
    pub target: String,
}

#[derive(Debug, Clone, Default, Serialize, Deserialize)]
#[serde(rename_all = "PascalCase", default)]
pub struct UpdateCheckResult {
    pub success: bool,
    pub current_version: String,
    pub published_at: String,
    pub error_message: String,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(default)]
pub struct BackupItem {
    #[serde(deserialize_with = "de_null_default")]
    pub id: String,
    #[serde(deserialize_with = "de_null_default")]
    pub name: String,
    #[serde(rename = "type", deserialize_with = "de_null_default")]
    pub item_type: String,
    #[serde(default = "default_true", deserialize_with = "de_true_if_null")]
    pub enabled: bool,
    pub description: Option<String>,
    #[serde(deserialize_with = "de_null_default")]
    pub paths: Vec<String>,
    #[serde(rename = "registryKeys", deserialize_with = "de_null_default")]
    pub registry_keys: Vec<String>,
    #[serde(rename = "lastBackup")]
    pub last_backup: Option<String>,
    #[serde(rename = "lastSize", deserialize_with = "de_null_default")]
    pub last_size: i64,
    #[serde(rename = "cloudStores", deserialize_with = "de_null_default")]
    pub cloud_stores: Vec<String>,
}

impl Default for BackupItem {
    fn default() -> Self {
        Self {
            id: uuid::Uuid::new_v4().to_string(),
            name: String::new(),
            item_type: "App".to_string(),
            enabled: true,
            description: None,
            paths: Vec::new(),
            registry_keys: Vec::new(),
            last_backup: None,
            last_size: 0,
            cloud_stores: Vec::new(),
        }
    }
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(default)]
pub struct DetectedGame {
    #[serde(deserialize_with = "de_null_default")]
    pub id: String,
    #[serde(deserialize_with = "de_null_default")]
    pub name: String,
    #[serde(rename = "totalBytes", deserialize_with = "de_null_default")]
    pub total_bytes: i64,
    #[serde(rename = "fileCount", deserialize_with = "de_null_default")]
    pub file_count: i32,
    #[serde(deserialize_with = "de_null_default")]
    pub paths: Vec<String>,
    #[serde(rename = "registryKeys", deserialize_with = "de_null_default")]
    pub registry_keys: Vec<String>,
    #[serde(rename = "cloudStores", deserialize_with = "de_null_default")]
    pub cloud_stores: Vec<String>,
    #[serde(rename = "alreadyAdded", deserialize_with = "de_null_default")]
    pub already_added: bool,
    #[serde(rename = "isSelected", default = "default_true", deserialize_with = "de_true_if_null")]
    pub is_selected: bool,
}

impl Default for DetectedGame {
    fn default() -> Self {
        Self {
            id: String::new(),
            name: String::new(),
            total_bytes: 0,
            file_count: 0,
            paths: Vec::new(),
            registry_keys: Vec::new(),
            cloud_stores: Vec::new(),
            already_added: false,
            is_selected: true,
        }
    }
}

#[derive(Debug, Clone, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(default)]
pub struct RootFolder {
    #[serde(deserialize_with = "de_null_default")]
    pub path: String,
    #[serde(deserialize_with = "de_null_default")]
    pub store: String,
}

#[derive(Debug, Clone, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct ArchiveBaselineState {
    #[serde(rename = "fullArchive", deserialize_with = "de_null_default")]
    pub full_archive: String,
    #[serde(rename = "diffCount", deserialize_with = "de_null_default")]
    pub diff_count: i32,
    #[serde(deserialize_with = "de_null_default")]
    pub files: HashMap<String, String>,
}

#[derive(Debug, Clone, Default)]
pub struct ProgramDetectionResult {
    pub exe_path: String,
    pub suggested_name: String,
    pub suggested_type: String,
    pub suggested_description: String,
    pub paths: Vec<String>,
    pub registry_keys: Vec<String>,
    pub status_message: String,
}

#[derive(Debug, Clone, Default)]
pub struct AppUpdateInfo {
    pub update_available: bool,
    pub check_succeeded: bool,
    pub current_version: String,
    pub latest_version: String,
    pub download_url: String,
    pub release_url: String,
    pub error_message: String,
}

#[derive(Debug, Clone)]
pub struct ThemePresetInfo {
    pub name: &'static str,
    pub accent_hex: &'static str,
    pub background_hex: &'static str,
    pub text_hex: &'static str,
    pub is_light: bool,
}

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(default)]
pub struct AppConfig {
    #[serde(default = "default_language", deserialize_with = "de_null_default")]
    pub language: String,
    #[serde(default = "default_theme", deserialize_with = "de_null_default")]
    pub theme: String,
    #[serde(rename = "backupFolder", default = "default_backup_folder", deserialize_with = "de_null_default")]
    pub backup_folder: String,
    #[serde(rename = "createZipArchive", default = "default_true", deserialize_with = "de_true_if_null")]
    pub create_zip_archive: bool,
    #[serde(rename = "maxZipArchivesToKeep", default = "default_max_zip_keep", deserialize_with = "de_null_default")]
    pub max_zip_archives_to_keep: i32,
    #[serde(rename = "differentialLimit", deserialize_with = "de_null_default")]
    pub differential_limit: i32,
    #[serde(rename = "backupFormat", default = "default_backup_format", deserialize_with = "de_null_default")]
    pub backup_format: String,
    #[serde(rename = "autoOnStartup", deserialize_with = "de_null_default")]
    pub auto_on_startup: bool,
    #[serde(rename = "autoOnShutdown", deserialize_with = "de_null_default")]
    pub auto_on_shutdown: bool,
    #[serde(rename = "autoCheckUpdates", default = "default_true", deserialize_with = "de_true_if_null")]
    pub auto_check_updates: bool,
    #[serde(rename = "onlyConstructive", default = "default_true", deserialize_with = "de_true_if_null")]
    pub only_constructive: bool,
    #[serde(rename = "lightModsMode", deserialize_with = "de_null_default")]
    pub light_mods_mode: bool,
    #[serde(rename = "enableBackgroundAnimation", default = "default_true", deserialize_with = "de_true_if_null")]
    pub enable_background_animation: bool,

    // Appearance & Wallpaper
    #[serde(rename = "themeMode", default = "default_theme", deserialize_with = "de_null_default")]
    pub theme_mode: String,
    #[serde(rename = "themePreset", default = "default_theme_preset", deserialize_with = "de_null_default")]
    pub theme_preset: String,
    #[serde(rename = "accentColor", default = "default_accent", deserialize_with = "de_null_default")]
    pub accent_color: String,
    #[serde(rename = "backgroundColor", default = "default_background", deserialize_with = "de_null_default")]
    pub background_color: String,
    #[serde(rename = "textColor", default = "default_text", deserialize_with = "de_null_default")]
    pub text_color: String,
    #[serde(rename = "customAccentColor", default = "default_accent", deserialize_with = "de_null_default")]
    pub custom_accent_color: String,
    #[serde(rename = "customBackgroundColor", default = "default_background", deserialize_with = "de_null_default")]
    pub custom_background_color: String,
    #[serde(rename = "customTextColor", default = "default_text", deserialize_with = "de_null_default")]
    pub custom_text_color: String,
    #[serde(rename = "constellationColor", default = "default_constellation", deserialize_with = "de_null_default")]
    pub constellation_color: String,
    #[serde(default = "default_contrast", deserialize_with = "de_null_default")]
    pub contrast: i32,
    #[serde(rename = "glassTheme", deserialize_with = "de_null_default")]
    pub glass_theme: bool,
    #[serde(rename = "glassStyle", default = "default_glass_style", deserialize_with = "de_null_default")]
    pub glass_style: String,
    #[serde(rename = "wallpaperPath", deserialize_with = "de_null_default")]
    pub wallpaper_path: String,
    #[serde(rename = "wallpaperShowOn", default = "default_wallpaper_show_on", deserialize_with = "de_null_default")]
    pub wallpaper_show_on: String,
    #[serde(rename = "wallpaperEffect", default = "default_wallpaper_effect", deserialize_with = "de_null_default")]
    pub wallpaper_effect: String,
    #[serde(rename = "wallpaperScaling", default = "default_wallpaper_scaling", deserialize_with = "de_null_default")]
    pub wallpaper_scaling: String,
    #[serde(rename = "wallpaperOpacity", default = "default_wallpaper_opacity", deserialize_with = "de_null_default")]
    pub wallpaper_opacity: i32,
    #[serde(rename = "wallpaperSettingsOpacity", default = "default_wallpaper_settings_opacity", deserialize_with = "de_null_default")]
    pub wallpaper_settings_opacity: i32,
    #[serde(rename = "wallpaperBlur", deserialize_with = "de_null_default")]
    pub wallpaper_blur: i32,
    #[serde(rename = "wallpaperSmoothFade", default = "default_true", deserialize_with = "de_true_if_null")]
    pub wallpaper_smooth_fade: bool,

    // Scanning options
    #[serde(rename = "overrideMaxThreads", deserialize_with = "de_null_default")]
    pub override_max_threads: bool,
    #[serde(rename = "excludeStoreScreenshots", deserialize_with = "de_null_default")]
    pub exclude_store_screenshots: bool,
    #[serde(rename = "showDeselectedGames", default = "default_true", deserialize_with = "de_true_if_null")]
    pub show_deselected_games: bool,
    #[serde(rename = "showUnchangedGames", default = "default_true", deserialize_with = "de_true_if_null")]
    pub show_unchanged_games: bool,
    #[serde(rename = "showUnscannedGames", default = "default_true", deserialize_with = "de_true_if_null")]
    pub show_unscanned_games: bool,
    #[serde(rename = "cloudExcludeEpic", deserialize_with = "de_null_default")]
    pub cloud_exclude_epic: bool,
    #[serde(rename = "cloudExcludeGOG", deserialize_with = "de_null_default")]
    pub cloud_exclude_gog: bool,
    #[serde(rename = "cloudExcludeOrigin", deserialize_with = "de_null_default")]
    pub cloud_exclude_origin: bool,
    #[serde(rename = "cloudExcludeSteam", deserialize_with = "de_null_default")]
    pub cloud_exclude_steam: bool,
    #[serde(rename = "cloudExcludeUplay", deserialize_with = "de_null_default")]
    pub cloud_exclude_uplay: bool,

    // Manifest
    #[serde(rename = "manifestUrl", default = "default_manifest_url", deserialize_with = "de_null_default")]
    pub manifest_url: String,
    #[serde(rename = "manifestLastChecked", default = "default_now_stamp", deserialize_with = "de_null_default")]
    pub manifest_last_checked: String,
    #[serde(rename = "manifestLastUpdated", default = "default_now_stamp", deserialize_with = "de_null_default")]
    pub manifest_last_updated: String,

    // Roots, Exclusions, Redirects
    #[serde(deserialize_with = "de_null_default")]
    pub roots: Vec<RootFolder>,
    #[serde(rename = "exclusionPaths", deserialize_with = "de_null_default")]
    pub exclusion_paths: Vec<String>,
    #[serde(rename = "exclusionRegistry", deserialize_with = "de_null_default")]
    pub exclusion_registry: Vec<String>,
    #[serde(deserialize_with = "de_null_default")]
    pub redirects: Vec<RedirectRule>,
    #[serde(rename = "reverseRedirectsOnRestore", deserialize_with = "de_null_default")]
    pub reverse_redirects_on_restore: bool,

    // Rclone
    #[serde(rename = "rclonePath", deserialize_with = "de_null_default")]
    pub rclone_path: String,
    #[serde(rename = "rcloneRemote", deserialize_with = "de_null_default")]
    pub rclone_remote: String,
    #[serde(rename = "rcloneArgs", default = "default_rclone_args", deserialize_with = "de_null_default")]
    pub rclone_args: String,
    #[serde(rename = "syncCloudOnBackup", deserialize_with = "de_null_default")]
    pub sync_cloud_on_backup: bool,

    #[serde(rename = "lastBackupTime")]
    pub last_backup_time: Option<String>,
    #[serde(deserialize_with = "de_null_default")]
    pub items: Vec<BackupItem>,
}

impl Default for AppConfig {
    fn default() -> Self {
        let stamp = default_now_stamp();
        Self {
            language: default_language(),
            theme: default_theme(),
            backup_folder: default_backup_folder(),
            create_zip_archive: true,
            max_zip_archives_to_keep: default_max_zip_keep(),
            differential_limit: 0,
            backup_format: default_backup_format(),
            auto_on_startup: false,
            auto_on_shutdown: false,
            auto_check_updates: true,
            only_constructive: true,
            light_mods_mode: false,
            enable_background_animation: true,

            theme_mode: default_theme(),
            theme_preset: default_theme_preset(),
            accent_color: default_accent(),
            background_color: default_background(),
            text_color: default_text(),
            custom_accent_color: default_accent(),
            custom_background_color: default_background(),
            custom_text_color: default_text(),
            constellation_color: default_constellation(),
            contrast: default_contrast(),
            glass_theme: false,
            glass_style: default_glass_style(),
            wallpaper_path: String::new(),
            wallpaper_show_on: default_wallpaper_show_on(),
            wallpaper_effect: default_wallpaper_effect(),
            wallpaper_scaling: default_wallpaper_scaling(),
            wallpaper_opacity: default_wallpaper_opacity(),
            wallpaper_settings_opacity: default_wallpaper_settings_opacity(),
            wallpaper_blur: 0,
            wallpaper_smooth_fade: true,

            override_max_threads: false,
            exclude_store_screenshots: false,
            show_deselected_games: true,
            show_unchanged_games: true,
            show_unscanned_games: true,
            cloud_exclude_epic: false,
            cloud_exclude_gog: false,
            cloud_exclude_origin: false,
            cloud_exclude_steam: false,
            cloud_exclude_uplay: false,

            manifest_url: default_manifest_url(),
            manifest_last_checked: stamp.clone(),
            manifest_last_updated: stamp,

            roots: Vec::new(),
            exclusion_paths: Vec::new(),
            exclusion_registry: Vec::new(),
            redirects: Vec::new(),
            reverse_redirects_on_restore: false,

            rclone_path: String::new(),
            rclone_remote: String::new(),
            rclone_args: default_rclone_args(),
            sync_cloud_on_backup: false,

            last_backup_time: None,
            items: Vec::new(),
        }
    }
}

impl AppConfig {
    /// Applies C# `LoadConfig()` normalization and legacy migrations after JSON deserialization.
    pub fn normalize_and_migrate(&mut self, raw_json: &str, app_dir: &Path) {
        let local_storage = app_dir.join("Storage").to_string_lossy().to_string();
        if self.backup_folder.trim().is_empty()
            || self.backup_folder.eq_ignore_ascii_case("Storage")
            || self.backup_folder.eq_ignore_ascii_case(&local_storage)
        {
            self.backup_folder = "Storage".to_string();
        }

        if self.language != "en" {
            self.language = "ru".to_string();
        }

        if self.theme.is_empty() {
            self.theme = "dark".to_string();
        }
        if self.theme_mode.is_empty() {
            self.theme_mode = if self.theme == "light" {
                "light".to_string()
            } else {
                "dark".to_string()
            };
        }
        let is_light = self.theme_mode == "light";

        if self.theme_preset.is_empty() || self.theme_preset == "Savero Midnight" {
            self.theme_preset = if is_light {
                "Clean Daylight".to_string()
            } else {
                "ClearCore Midnight".to_string()
            };
        }

        if self.accent_color.is_empty() {
            self.accent_color = if is_light { "#4F46E5" } else { "#818CF8" }.to_string();
        }
        if self.background_color.is_empty() {
            self.background_color = if is_light { "#F1F5F9" } else { "#0F1117" }.to_string();
        }
        if self.text_color.is_empty() {
            self.text_color = if is_light { "#0F172A" } else { "#F1F5F9" }.to_string();
        }
        if self.custom_accent_color.is_empty() {
            self.custom_accent_color = self.accent_color.clone();
        }
        if self.custom_background_color.is_empty() {
            self.custom_background_color = self.background_color.clone();
        }
        if self.custom_text_color.is_empty() {
            self.custom_text_color = self.text_color.clone();
        }
        if self.constellation_color.is_empty() {
            self.constellation_color = "#A78BFA".to_string();
        }

        if !raw_json.contains("\"contrast\"") {
            self.contrast = 50;
        }
        self.contrast = self.contrast.clamp(0, 100);

        if self.glass_style.trim().is_empty() {
            self.glass_style = if self.glass_theme { "frosted" } else { "off" }.to_string();
        } else {
            self.glass_style = self.glass_style.trim().to_ascii_lowercase();
        }
        if !matches!(
            self.glass_style.as_str(),
            "off" | "transparent" | "frosted" | "blurred" | "liquid" | "liquid3d"
        ) {
            self.glass_style = if self.glass_theme { "frosted" } else { "off" }.to_string();
        }
        self.glass_theme = self.glass_style != "off";

        if self.wallpaper_show_on.is_empty() {
            self.wallpaper_show_on = "all".to_string();
        }
        if self.wallpaper_effect.is_empty() {
            self.wallpaper_effect = "none".to_string();
        }
        if !matches!(
            self.wallpaper_scaling.as_str(),
            "fill" | "fit" | "fit_width" | "fit_height" | "stretch" | "original"
        ) {
            self.wallpaper_scaling = "fill".to_string();
        }
        if !raw_json.contains("\"wallpaperOpacity\"") {
            self.wallpaper_opacity = 70;
        }
        self.wallpaper_opacity = self.wallpaper_opacity.clamp(0, 100);
        if !raw_json.contains("\"wallpaperSettingsOpacity\"") {
            self.wallpaper_settings_opacity = 30;
        }
        self.wallpaper_settings_opacity = self.wallpaper_settings_opacity.clamp(0, 100);
        self.wallpaper_blur = self.wallpaper_blur.clamp(0, 30);
        if !raw_json.contains("\"wallpaperSmoothFade\"") {
            self.wallpaper_smooth_fade = true;
        }

        if raw_json.contains("\"backupFormat\"") && !self.backup_format.trim().is_empty() {
            let mut bf = self.backup_format.trim().to_ascii_lowercase();
            if !matches!(bf.as_str(), "simple" | "zip" | "both") {
                bf = "both".to_string();
            }
            self.create_zip_archive = bf != "simple";
            self.backup_format = bf;
        } else {
            self.backup_format = if self.create_zip_archive {
                "both".to_string()
            } else {
                "simple".to_string()
            };
        }

        self.max_zip_archives_to_keep = self.max_zip_archives_to_keep.clamp(1, 30);
        self.differential_limit = self.differential_limit.clamp(0, 10);

        let url_lower = self.manifest_url.to_ascii_lowercase();
        if self.manifest_url.trim().is_empty()
            || url_lower.contains("reonsyy/savero")
            || url_lower.contains("mtkennerly/")
        {
            self.manifest_url = DEFAULT_MANIFEST_URL.to_string();
        }
        if self.manifest_last_checked.is_empty() {
            self.manifest_last_checked = default_now_stamp();
        }
        if self.manifest_last_updated.is_empty() {
            self.manifest_last_updated = default_now_stamp();
        }

        if self.rclone_args.is_empty() {
            self.rclone_args = default_rclone_args();
        }

        for item in &mut self.items {
            if item.id.trim().is_empty() {
                item.id = uuid::Uuid::new_v4().to_string();
            }
            if item.item_type != "Game" && item.item_type != "App" {
                item.item_type = "App".to_string();
            }
        }
    }
}

pub const STORE_DISPLAY_OPTIONS: &[&str] = &[
    "Microsoft",
    "Steam",
    "Epic",
    "GOG",
    "Origin / EA",
    "Uplay",
    "Other",
];

/// Converts any stored launcher/store key (`"steam"`, `"Steam"`, `"origin"`, etc.) into UI display form.
pub fn display_store_name(raw: &str) -> &'static str {
    let norm = raw.trim().to_ascii_lowercase();
    match norm.as_str() {
        "microsoft" | "microsoft store" | "xbox" | "msstore" => "Microsoft",
        "steam" => "Steam",
        "epic" | "epic games" => "Epic",
        "gog" => "GOG",
        "origin" | "ea" | "origin / ea" | "ea app" => "Origin / EA",
        "uplay" | "ubisoft" | "ubisoft connect" => "Uplay",
        _ => "Other",
    }
}

/// Normalizes a store selection back to canonical key compatible with `config.json`.
pub fn normalize_store_key(raw: &str) -> &'static str {
    let norm = raw.trim().to_ascii_lowercase();
    match norm.as_str() {
        "microsoft" | "microsoft store" | "xbox" | "msstore" => "microsoft",
        "steam" => "steam",
        "epic" | "epic games" => "epic",
        "gog" => "gog",
        "origin" | "ea" | "origin / ea" | "ea app" => "origin",
        "uplay" | "ubisoft" | "ubisoft connect" => "uplay",
        _ => "other",
    }
}

fn char_sort_key(ch: char) -> (u8, u32, u32) {
    match ch {
        'Ё' | 'ё' => (1, 'е' as u32, 1),
        'А'..='Я' => {
            let lower = char::from_u32(ch as u32 + 32).unwrap_or(ch);
            (1, lower as u32, 0)
        }
        'а'..='я' => (1, ch as u32, 0),
        _ => {
            let lower = ch.to_lowercase().next().unwrap_or(ch);
            let group = if lower.is_ascii_digit() {
                0
            } else if lower.is_ascii_alphabetic() {
                2
            } else {
                3
            };
            (group, lower as u32, ch as u32)
        }
    }
}

/// Case-insensitive EN + RU alphabetical comparison (`Ё`/`ё` immediately after `Е`/`е`).
pub fn compare_display_names(a: &str, b: &str) -> std::cmp::Ordering {
    let mut ia = a.trim().chars();
    let mut ib = b.trim().chars();
    loop {
        match (ia.next(), ib.next()) {
            (None, None) => return a.cmp(b),
            (None, Some(_)) => return std::cmp::Ordering::Less,
            (Some(_), None) => return std::cmp::Ordering::Greater,
            (Some(ca), Some(cb)) => {
                let ka = char_sort_key(ca);
                let kb = char_sort_key(cb);
                if ka != kb {
                    return ka.cmp(&kb);
                }
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn sort_handles_mixed_en_ru_and_yo() {
        let mut names = vec!["Яндекс", "alpha", "Ёжик", "Ель", "Жук", "Beta", "архив"];
        names.sort_by(|a, b| compare_display_names(a, b));
        assert_eq!(
            names,
            vec!["архив", "Ель", "Ёжик", "Жук", "Яндекс", "alpha", "Beta"]
        );
    }

    #[test]
    fn store_names_roundtrip_case_insensitive() {
        for (raw, disp, canon) in [
            ("steam", "Steam", "steam"),
            ("STEAM", "Steam", "steam"),
            ("Microsoft", "Microsoft", "microsoft"),
            ("origin", "Origin / EA", "origin"),
            ("Epic", "Epic", "epic"),
            ("gog", "GOG", "gog"),
            ("uplay", "Uplay", "uplay"),
            ("custom", "Other", "other"),
        ] {
            assert_eq!(display_store_name(raw), disp);
            assert_eq!(normalize_store_key(disp), canon);
            assert_eq!(normalize_store_key(raw), canon);
        }
    }

    #[test]
    fn default_config_uses_portable_storage_not_temp() {
        let cfg = AppConfig::default();
        assert_eq!(cfg.backup_folder, "Storage");
        assert!(!cfg.backup_folder.to_ascii_lowercase().contains("temp"));
    }
}
