use std::fs::{self, OpenOptions};
use std::io::Write;
use std::path::{Path, PathBuf};

use chrono::Local;

use crate::error::{CoreError, CoreResult};
use crate::models::AppConfig;
use crate::paths::{expand_portable_path, has_path_prefix};

fn is_system_directory(dir: &Path) -> bool {
    let norm = dir.to_string_lossy().replace('/', "\\");
    let trimmed = norm.trim_end_matches('\\');
    if trimmed.is_empty() {
        return false;
    }

    for env_key in ["SystemRoot", "ProgramFiles", "ProgramFiles(x86)"] {
        if let Ok(val) = std::env::var(env_key) {
            if has_path_prefix(trimmed, &val) {
                return true;
            }
        }
    }

    let bytes = trimmed.as_bytes();
    if bytes.len() >= 3 && bytes[0].is_ascii_alphabetic() && bytes[1] == b':' && bytes[2] == b'\\' {
        let drive = &trimmed[..2];
        for sys in ["Windows", "Program Files", "Program Files (x86)"] {
            let prefix = format!("{drive}\\{sys}");
            if has_path_prefix(trimmed, &prefix) {
                return true;
            }
        }
    }
    false
}

/// Determines the portable application directory (`AppDir`) matching `BackupEngine.DetermineAppDir`.
pub fn determine_app_dir() -> PathBuf {
    let exe_dir = std::env::current_exe()
        .ok()
        .and_then(|p| p.parent().map(Path::to_path_buf));
    let cur_dir = std::env::current_dir().ok();

    if let Some(ref ed) = exe_dir {
        if ed.join("config.json").exists() {
            return ed.clone();
        }
    }
    if let Some(ref cd) = cur_dir {
        if cd.join("config.json").exists() {
            return cd.clone();
        }
    }
    if let Some(ed) = exe_dir {
        if !is_system_directory(&ed) {
            return ed;
        }
    }
    cur_dir.unwrap_or_else(|| PathBuf::from("."))
}

pub fn get_storage_root(cfg: &AppConfig, app_dir: &Path) -> PathBuf {
    let raw = cfg.backup_folder.trim();
    if raw.is_empty() {
        return app_dir.join("Storage");
    }
    let exp = expand_portable_path(raw);
    let p = PathBuf::from(exp);
    if p.is_absolute() {
        p
    } else {
        app_dir.join(p)
    }
}

pub fn ensure_storage_structure(cfg: &AppConfig, app_dir: &Path) -> CoreResult<PathBuf> {
    let storage_root = get_storage_root(cfg, app_dir);
    if is_system_directory(&storage_root) {
        return Err(CoreError::InvalidInput(format!(
            "Refusing to create Storage inside system directory: {}",
            storage_root.display()
        )));
    }
    for sub in ["Games", "Apps", "Archives"] {
        let dir = storage_root.join(sub);
        fs::create_dir_all(&dir).map_err(|e| CoreError::Io {
            context: format!("create_dir_all({})", dir.display()),
            source: e,
        })?;
    }
    Ok(storage_root)
}

pub fn load_config_from_path(config_path: &Path, app_dir: &Path) -> CoreResult<AppConfig> {
    if config_path.exists() {
        let raw = fs::read_to_string(config_path).map_err(|e| CoreError::Io {
            context: format!("read {}", config_path.display()),
            source: e,
        })?;
        // Strip optional UTF-8 BOM written by .NET Encoding.UTF8
        let clean = raw.trim_start_matches('\u{FEFF}');
        let mut cfg: AppConfig = serde_json::from_str(clean).map_err(|e| CoreError::Json {
            context: format!("parse {}", config_path.display()),
            source: e,
        })?;
        cfg.normalize_and_migrate(clean, app_dir);
        if !clean.contains("\"roots\"") && cfg.roots.is_empty() {
            cfg.roots = crate::steam_stores::detect_default_roots();
        }
        return Ok(cfg);
    }

    let mut cfg = AppConfig::default();
    cfg.normalize_and_migrate("{}", app_dir);
    cfg.roots = crate::steam_stores::detect_default_roots();
    Ok(cfg)
}

pub fn save_config_to_path(cfg: &AppConfig, config_path: &Path) -> CoreResult<()> {
    if let Some(parent) = config_path.parent() {
        fs::create_dir_all(parent).map_err(|e| CoreError::Io {
            context: format!("mkdir {}", parent.display()),
            source: e,
        })?;
    }
    let json = serde_json::to_string_pretty(cfg).map_err(|e| CoreError::Json {
        context: "serialize AppConfig".to_string(),
        source: e,
    })?;
    let tmp = config_path.with_extension("json.tmp");
    let bak = config_path.with_extension("json.bak");
    fs::write(&tmp, json.as_bytes()).map_err(|e| CoreError::Io {
        context: format!("write temp config {}", tmp.display()),
        source: e,
    })?;
    let had_existing = config_path.exists();
    if had_existing {
        if bak.exists() {
            let _ = fs::remove_file(&bak);
        }
        fs::rename(config_path, &bak).map_err(|e| CoreError::Io {
            context: format!("backup config to {}", bak.display()),
            source: e,
        })?;
    }
    if let Err(e) = fs::rename(&tmp, config_path) {
        if had_existing && bak.exists() {
            let _ = fs::rename(&bak, config_path);
        }
        return Err(CoreError::Io {
            context: format!("rename config to {}", config_path.display()),
            source: e,
        });
    }
    if bak.exists() {
        let _ = fs::remove_file(&bak);
    }
    Ok(())
}

pub fn append_log_line(log_path: &Path, msg: &str) -> CoreResult<()> {
    let stamp = Local::now().format("%Y-%m-%d %H:%M:%S");
    let mut file = OpenOptions::new()
        .create(true)
        .append(true)
        .open(log_path)
        .map_err(|e| CoreError::Io {
            context: format!("open log {}", log_path.display()),
            source: e,
        })?;
    writeln!(file, "[{stamp}] {msg}").map_err(|e| CoreError::Io {
        context: "write log".to_string(),
        source: e,
    })?;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn loads_and_migrates_legacy_csharp_config() {
        let temp_dir =
            std::env::temp_dir().join(format!("clearcore_cfg_test_{}", uuid::Uuid::new_v4()));
        fs::create_dir_all(&temp_dir).expect("mkdir temp");

        // Simulates a legacy C# Savero/ClearCore config.json with BOM, missing fields, and old values
        let legacy_json = "\u{FEFF}{
            \"language\": \"ru\",
            \"theme\": \"dark\",
            \"themePreset\": \"Savero Midnight\",
            \"backupFolder\": \"\",
            \"createZipArchive\": true,
            \"maxZipArchivesToKeep\": 99,
            \"differentialLimit\": -3,
            \"manifestUrl\": \"https://raw.githubusercontent.com/mtkennerly/ludusavi-manifest/master/data/manifest.yaml\",
            \"cloudExcludeGOG\": true,
            \"wallpaperPath\": null,
            \"items\": [
                {
                    \"id\": \"g1\",
                    \"name\": \"Ведьмак 3: Дикая Охота\",
                    \"type\": \"Game\",
                    \"enabled\": true,
                    \"paths\": [\"%DOCUMENTS%\\\\The Witcher 3\\\\gamesaves\"],
                    \"registryKeys\": [],
                    \"lastSize\": 123456
                }
            ]
        }";

        let cfg_path = temp_dir.join("config.json");
        fs::write(&cfg_path, legacy_json.as_bytes()).expect("write legacy config");

        let cfg = load_config_from_path(&cfg_path, &temp_dir).expect("load legacy config");
        assert_eq!(cfg.theme_preset, "ClearCore Midnight");
        assert_eq!(cfg.backup_folder, "Storage");
        assert_eq!(cfg.backup_format, "both");
        assert_eq!(cfg.max_zip_archives_to_keep, 30);
        assert_eq!(cfg.differential_limit, 0);
        assert_eq!(cfg.contrast, 50);
        assert!(cfg.cloud_exclude_gog);
        assert_eq!(cfg.wallpaper_path, "");
        assert_eq!(
            cfg.manifest_url,
            crate::models::DEFAULT_MANIFEST_URL
        );
        assert_eq!(cfg.items.len(), 1);
        assert_eq!(cfg.items[0].name, "Ведьмак 3: Дикая Охота");

        // Round-trip save & reload
        save_config_to_path(&cfg, &cfg_path).expect("save config");
        let reloaded = load_config_from_path(&cfg_path, &temp_dir).expect("reload config");
        assert_eq!(reloaded.items[0].name, "Ведьмак 3: Дикая Охота");
        assert!(reloaded.cloud_exclude_gog);

        let _ = fs::remove_dir_all(&temp_dir);
    }

    #[test]
    fn system_directory_check_uses_path_boundaries() {
        assert!(is_system_directory(Path::new(r"C:\Windows")));
        assert!(is_system_directory(Path::new(r"C:\Windows\System32")));
        assert!(is_system_directory(Path::new(r"C:\Program Files\ClearCore")));
        assert!(is_system_directory(Path::new(r"C:\Program Files (x86)\App")));
        assert!(!is_system_directory(Path::new(r"D:\Backup\WindowsSaves")));
        assert!(!is_system_directory(Path::new(r"D:\MyApps\Program Files Backup")));
    }

    #[test]
    fn ensure_storage_structure_and_atomic_save_work() {
        let temp_dir =
            std::env::temp_dir().join(format!("clearcore_storage_test_{}", uuid::Uuid::new_v4()));
        fs::create_dir_all(&temp_dir).expect("mkdir temp");

        let cfg = AppConfig::default();
        let storage = ensure_storage_structure(&cfg, &temp_dir).expect("create storage");
        assert!(storage.join("Games").is_dir());
        assert!(storage.join("Apps").is_dir());
        assert!(storage.join("Archives").is_dir());

        let sys_cfg = AppConfig {
            backup_folder: r"C:\Windows\ClearCoreForbiddenTest".to_string(),
            ..Default::default()
        };
        assert!(ensure_storage_structure(&sys_cfg, &temp_dir).is_err());

        let cfg_path = temp_dir.join("config.json");
        save_config_to_path(&cfg, &cfg_path).expect("1st save");
        save_config_to_path(&cfg, &cfg_path).expect("2nd overwrite save");
        assert!(cfg_path.is_file());
        assert!(!cfg_path.with_extension("json.tmp").exists());
        assert!(!cfg_path.with_extension("json.bak").exists());

        let _ = fs::remove_dir_all(&temp_dir);
    }
}
