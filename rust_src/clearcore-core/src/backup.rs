use std::collections::{HashMap, HashSet};
use std::fs::{self, File};
use std::io::{self, Read, Write};
use std::path::{Component, Path, PathBuf};
use std::time::{SystemTime, UNIX_EPOCH};

use chrono::{DateTime, Local, NaiveDateTime, TimeZone, Utc};
use clearcore_win::fs_win::{copy_file_shared_with_retry, is_directory_writable};
use clearcore_win::registry::{export_registry_key, import_registry_file, normalize_registry_key, registry_key_exists};
use clearcore_win::schedule_shutdown::BackupMutexGuard;
use clearcore_win::uac_service::{control_service, get_ready_fixed_drives, is_service_running};
use serde::{Deserialize, Serialize};
use walkdir::WalkDir;
use zip::write::SimpleFileOptions;
use zip::{CompressionMethod, ZipArchive, ZipWriter};

use crate::config::{append_log_line, get_storage_root, save_config_to_path};
use crate::detector::{prune_redundant_parent_paths, prune_redundant_parent_registry_keys};
use crate::error::{CoreError, CoreResult};
use crate::filters::{is_path_excluded, is_registry_excluded};
use crate::i18n::Language;
use crate::models::{AppConfig, ArchiveBaselineState, BackupItem};
use crate::paths::{
    apply_redirects, expand_portable_path, remap_legacy_cross_pc_path, sanitize_file_name,
};
use crate::profiles::{
    backup_browser_artifacts, copy_directory_smart, get_associated_windows_services,
    restore_obs_assets, restore_pw_toml_mods, ObsAssetsMap,
};
use crate::rclone::sync_cloud;
use crate::scanner::load_manifest_cloud_stores_map;

const UNIX_TO_WIN_EPOCH_100NS: u64 = 116_444_736_000_000_000;

fn file_signature(meta: &fs::Metadata) -> String {
    let ticks = meta
        .modified()
        .ok()
        .and_then(|t| t.duration_since(UNIX_EPOCH).ok())
        .map(|d| {
            UNIX_TO_WIN_EPOCH_100NS
                .saturating_add(d.as_secs().saturating_mul(10_000_000))
                .saturating_add(u64::from(d.subsec_nanos() / 100))
        })
        .unwrap_or(0);
    format!("{}:{ticks}", meta.len())
}

pub fn requires_admin_for_items<'a>(
    items: impl IntoIterator<Item = &'a BackupItem>,
    include_system_paths: bool,
) -> bool {
    let prog_files = clearcore_win::known_folders::program_files_dir()
        .map(|p| p.to_string_lossy().to_lowercase())
        .unwrap_or_default();
    let prog_files86 = clearcore_win::known_folders::program_files_x86_dir()
        .map(|p| p.to_string_lossy().to_lowercase())
        .unwrap_or_default();
    let prog_data = clearcore_win::known_folders::program_data_dir()
        .map(|p| p.to_string_lossy().to_lowercase())
        .unwrap_or_default();

    for it in items {
        for rk in &it.registry_keys {
            let norm = normalize_registry_key(rk).to_ascii_uppercase();
            if norm.starts_with("HKEY_LOCAL_MACHINE") || norm.starts_with("HKLM") {
                return true;
            }
        }
        if include_system_paths {
            for raw in &it.paths {
                let exp = expand_portable_path(raw).to_lowercase();
                if (!prog_data.is_empty() && exp.starts_with(&prog_data))
                    || (!prog_files.is_empty() && exp.starts_with(&prog_files))
                    || (!prog_files86.is_empty() && exp.starts_with(&prog_files86))
                {
                    return true;
                }
            }
        }
    }
    false
}

pub fn has_item_changed_since(item: &BackupItem, cfg: &AppConfig, since_local: DateTime<Local>) -> bool {
    let since_sys: SystemTime = since_local.with_timezone(&Utc).into();
    for raw in &item.paths {
        let exp = apply_redirects(&expand_portable_path(raw), cfg, false);
        let p = Path::new(&exp);
        if p.is_file() {
            if is_path_excluded(&exp, cfg) {
                continue;
            }
            if let Ok(m) = p.metadata() {
                if m.modified().is_ok_and(|mt| mt > since_sys) {
                    return true;
                }
            }
        } else if p.is_dir() {
            for entry in WalkDir::new(p).follow_links(false).into_iter().flatten() {
                if !entry.file_type().is_file() {
                    continue;
                }
                if is_path_excluded(&entry.path().to_string_lossy(), cfg) {
                    continue;
                }
                if let Ok(m) = entry.metadata() {
                    if m.modified().is_ok_and(|mt| mt > since_sys) {
                        return true;
                    }
                }
            }
        }
    }
    false
}

pub fn parse_local_timestamp(s: &str) -> Option<DateTime<Local>> {
    let naive = NaiveDateTime::parse_from_str(s.trim(), "%Y-%m-%d %H:%M:%S").ok()?;
    Local.from_local_datetime(&naive).single()
}

fn should_skip_by_cloud_exclude(
    item: &BackupItem,
    cfg: &AppConfig,
    app_dir: &Path,
    lazy_map: &mut Option<HashMap<String, Vec<String>>>,
) -> bool {
    if !cfg.cloud_exclude_steam
        && !cfg.cloud_exclude_epic
        && !cfg.cloud_exclude_gog
        && !cfg.cloud_exclude_origin
        && !cfg.cloud_exclude_uplay
    {
        return false;
    }

    let stores: &[String] = if item.cloud_stores.is_empty()
        && item.item_type.eq_ignore_ascii_case("Game")
    {
        if lazy_map.is_none() {
            *lazy_map = Some(load_manifest_cloud_stores_map(app_dir));
        }
        lazy_map
            .as_ref()
            .and_then(|m| m.get(&item.name.to_lowercase()))
            .map(Vec::as_slice)
            .unwrap_or(&[])
    } else {
        item.cloud_stores.as_slice()
    };

    if stores.is_empty() {
        return false;
    }

    (cfg.cloud_exclude_steam && stores.iter().any(|s| s == "steam"))
        || (cfg.cloud_exclude_epic && stores.iter().any(|s| s == "epic"))
        || (cfg.cloud_exclude_gog && stores.iter().any(|s| s == "gog"))
        || (cfg.cloud_exclude_origin && stores.iter().any(|s| s == "origin"))
        || (cfg.cloud_exclude_uplay && stores.iter().any(|s| s == "uplay"))
}

fn does_item_exist_in_latest_archives(archives_dir: &Path, section: &str, safe_name: &str) -> bool {
    if !archives_dir.is_dir() {
        return false;
    }
    let prefix = format!("{section}/{safe_name}/").to_lowercase();
    let Ok(rd) = fs::read_dir(archives_dir) else {
        return false;
    };
    let mut full_zips: Vec<(SystemTime, PathBuf)> = rd
        .flatten()
        .filter_map(|e| {
            let name = e.file_name().to_string_lossy().to_string();
            let low = name.to_ascii_lowercase();
            if low.starts_with("backup_2") && low.ends_with(".zip") {
                let mt = e
                    .metadata()
                    .and_then(|m| m.modified())
                    .unwrap_or(UNIX_EPOCH);
                Some((mt, e.path()))
            } else {
                None
            }
        })
        .collect();
    full_zips.sort_by_key(|a| std::cmp::Reverse(a.0));

    let Some((_, latest)) = full_zips.first() else {
        return false;
    };
    let Ok(file) = File::open(latest) else {
        return false;
    };
    let Ok(mut za) = ZipArchive::new(file) else {
        return false;
    };
    for i in 0..za.len() {
        if let Ok(entry) = za.by_index(i) {
            let full_name = entry.name().to_lowercase();
            if full_name.starts_with(&prefix) {
                let fname = Path::new(entry.name())
                    .file_name()
                    .and_then(|n| n.to_str())
                    .unwrap_or("")
                    .to_ascii_lowercase();
                if !fname.is_empty()
                    && !fname.starts_with("_meta")
                    && !fname.ends_with(".bat")
                    && !fname.ends_with(".txt")
                {
                    return true;
                }
            }
        }
    }
    false
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct ItemMetaJson<'a> {
    name: &'a str,
    #[serde(rename = "type")]
    item_type: &'a str,
    id: &'a str,
    paths: &'a [String],
    registry_keys: &'a [String],
    timestamp: String,
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct DiffMetaJson {
    base_full_archive: String,
    created_utc: String,
}

#[derive(Deserialize)]
#[serde(rename_all = "camelCase")]
struct DiffMetaRead {
    base_full_archive: Option<String>,
}

pub fn resolve_restore_target_path(
    raw_path: &str,
    cfg: &AppConfig,
    item_name: &str,
    log_path: &Path,
) -> Option<String> {
    if raw_path.trim().is_empty() {
        return None;
    }
    let exp = expand_portable_path(raw_path);
    let remapped = remap_legacy_cross_pc_path(&exp);
    let mut target = apply_redirects(&remapped, cfg, true);

    let b = target.as_bytes();
    if b.len() >= 3 && b[0].is_ascii_alphabetic() && b[1] == b':' && b[2] == b'\\' {
        let drive_root = target[..3].to_string();
        if !Path::new(&drive_root).exists() {
            let tail = target[2..].to_string();
            let mut redirected = false;
            for drive in get_ready_fixed_drives() {
                let d_str = drive.to_string_lossy();
                let d_prefix = d_str.trim_end_matches('\\');
                let candidate = format!("{d_prefix}{tail}");
                let cand_p = Path::new(&candidate);
                if cand_p.exists() || cand_p.parent().is_some_and(Path::exists) {
                    let _ = append_log_line(
                        log_path,
                        &format!("Диск {drive_root} не найден. Перенаправлено на: {candidate}"),
                    );
                    target = candidate;
                    redirected = true;
                    break;
                }
            }
            if !redirected {
                let _ = append_log_line(
                    log_path,
                    &format!("Диск {drive_root} отсутствует для «{item_name}»."),
                );
                return None;
            }
        }
    }

    Some(target)
}

pub fn generate_manual_restore_files(item: &BackupItem, target_dir: &Path, lang: Language) {
    let is_en = lang == Language::En;
    let mut doc = String::new();
    doc.push_str("================================================================================\r\n");
    doc.push_str(&format!(
        "{}{}\r\n",
        if is_en {
            "  MANUAL RESTORE INSTRUCTIONS: "
        } else {
            "  ИНСТРУКЦИЯ ПО РУЧНОМУ ВОССТАНОВЛЕНИЮ: "
        },
        item.name
    ));
    doc.push_str("================================================================================\r\n\r\n");
    doc.push_str(if is_en {
        "You can copy these files manually without ClearCore:\r\n\r\n"
    } else {
        "Вы можете скопировать эти файлы руками без помощи программы ClearCore:\r\n\r\n"
    });

    let mut bat = String::from("@echo off\r\nchcp 65001 >nul\r\n");
    bat.push_str("echo ========================================================\r\n");
    bat.push_str(&format!(
        "echo {}{}\r\n",
        if is_en {
            " Manual restore: "
        } else {
            " Ручное восстановление: "
        },
        item.name
    ));
    bat.push_str("echo ========================================================\r\n");
    bat.push_str("echo.\r\n");

    let services = get_associated_windows_services(item);
    for svc in &services {
        bat.push_str(&format!("net stop \"{svc}\" >nul 2>&1\r\n"));
    }

    let mut p_idx = 1usize;
    for raw_path in &item.paths {
        let target_path = expand_portable_path(raw_path);
        let tp = Path::new(&target_path);
        let is_dir = target_path.ends_with('\\')
            || tp.is_dir()
            || tp.extension().is_none();
        let entry_name = tp
            .file_name()
            .and_then(|n| n.to_str())
            .unwrap_or("Data");

        if is_dir {
            doc.push_str(&format!(
                "{p_idx}. {}: \"{entry_name}\" -> {target_path}\r\n\r\n",
                if is_en { "Copy folder" } else { "Скопируйте папку" }
            ));
            p_idx += 1;

            bat.push_str(&format!("if exist \"{entry_name}\" (\r\n"));
            bat.push_str(&format!(
                "    if not exist \"{target_path}\" mkdir \"{target_path}\"\r\n"
            ));
            bat.push_str(&format!(
                "    xcopy \"{entry_name}\" \"{target_path}\" /E /I /H /Y /Q >nul\r\n"
            ));
            bat.push_str(")\r\n");
        } else {
            let parent_dir = tp
                .parent()
                .map(|p| p.to_string_lossy().to_string())
                .unwrap_or_default();
            doc.push_str(&format!(
                "{p_idx}. {}: \"{entry_name}\" -> {target_path}\r\n\r\n",
                if is_en { "Copy file" } else { "Скопируйте файл" }
            ));
            p_idx += 1;

            bat.push_str(&format!("if exist \"{entry_name}\" (\r\n"));
            if !parent_dir.is_empty() {
                bat.push_str(&format!(
                    "    if not exist \"{parent_dir}\" mkdir \"{parent_dir}\"\r\n"
                ));
            }
            bat.push_str(&format!(
                "    copy /Y \"{entry_name}\" \"{target_path}\" >nul\r\n"
            ));
            bat.push_str(")\r\n");
        }
    }

    if !item.registry_keys.is_empty() {
        doc.push_str(&format!(
            "{p_idx}. {}\r\n\r\n",
            if is_en {
                "Windows Registry (*.reg): double-click to import."
            } else {
                "Настройки реестра Windows (*.reg): запустите .reg файл для импорта."
            }
        ));
        p_idx += 1;
        bat.push_str("for %%f in (*.reg) do reg.exe import \"%%f\" >nul\r\n");
    }

    let obs_map_path = target_dir.join("_obs_assets_map.json");
    if let Ok(raw) = fs::read_to_string(&obs_map_path) {
        if let Ok(obs_map) = serde_json::from_str::<ObsAssetsMap>(raw.trim_start_matches('\u{FEFF}'))
        {
            if !obs_map.assets.is_empty() {
                doc.push_str(&format!(
                    "{p_idx}. {} (_obs_assets):\r\n",
                    if is_en {
                        "External OBS Studio media assets"
                    } else {
                        "Внешние медиафайлы сцен OBS Studio"
                    }
                ));
                p_idx += 1;
                for asset in obs_map.assets {
                    if asset.original_path.is_empty() || asset.rel_backup_path.is_empty() {
                        continue;
                    }
                    let rel = format!(r"_obs_assets\{}", asset.rel_backup_path);
                    doc.push_str(&format!("   {rel} -> {}\r\n", asset.original_path));
                    if asset.is_dir {
                        bat.push_str(&format!("if exist \"{rel}\" (\r\n"));
                        bat.push_str(&format!(
                            "    if not exist \"{}\" mkdir \"{}\"\r\n",
                            asset.original_path, asset.original_path
                        ));
                        bat.push_str(&format!(
                            "    xcopy \"{rel}\" \"{}\" /E /I /H /Y /Q >nul\r\n",
                            asset.original_path
                        ));
                        bat.push_str(")\r\n");
                    } else {
                        let parent = Path::new(&asset.original_path)
                            .parent()
                            .map(|p| p.to_string_lossy().to_string())
                            .unwrap_or_default();
                        bat.push_str(&format!("if exist \"{rel}\" (\r\n"));
                        if !parent.is_empty() {
                            bat.push_str(&format!("    if not exist \"{parent}\" mkdir \"{parent}\"\r\n"));
                        }
                        bat.push_str(&format!(
                            "    copy /Y \"{rel}\" \"{}\" >nul\r\n",
                            asset.original_path
                        ));
                        bat.push_str(")\r\n");
                    }
                }
                doc.push_str("\r\n");
            }
        }
    }

    if target_dir.join("OBS_PLUGINS.txt").is_file() {
        doc.push_str(&format!(
            "{p_idx}. {}\r\n\r\n",
            if is_en {
                "Third-party OBS plugins: see OBS_PLUGINS.txt in this folder."
            } else {
                "Сторонние плагины OBS: см. файл OBS_PLUGINS.txt в этой папке."
            }
        ));
    }

    for svc in &services {
        bat.push_str(&format!("net start \"{svc}\" >nul 2>&1\r\n"));
    }
    bat.push_str("pause\r\n");

    fn write_if_changed(path: &Path, data: &[u8]) {
    if let Ok(existing) = fs::read(path) {
        if existing == data {
            return;
        }
    }
    let _ = fs::write(path, data);
}

    if is_en {
        write_if_changed(&target_dir.join("HOW_TO_RESTORE.txt"), doc.as_bytes());
        write_if_changed(&target_dir.join("RESTORE_MANUALLY.bat"), bat.as_bytes());
    } else {
        write_if_changed(&target_dir.join("ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt"), doc.as_bytes());
        write_if_changed(&target_dir.join("ВОССТАНОВИТЬ_ВРУЧНУЮ.bat"), bat.as_bytes());
    }
}

fn is_clearcore_meta_file(name_low: &str) -> bool {
    matches!(
        name_low,
        "_meta.json"
            | "инструкция_куда_кидать.txt"
            | "восстановить_вручную.bat"
            | "how_to_restore.txt"
            | "restore_manually.bat"
    )
}

fn write_bytes_atomic(path: &Path, data: &[u8]) {
    let tmp = PathBuf::from(format!("{}.tmp", path.to_string_lossy()));
    if fs::write(&tmp, data).is_ok() {
        if path.exists() {
            let _ = fs::remove_file(path);
        }
        if fs::rename(&tmp, path).is_err() {
            let _ = fs::remove_file(&tmp);
        }
    }
}

fn strip_zip_prefix_ci<'a>(entry_name: &'a str, prefix: &str) -> Option<&'a str> {
    let mut e_iter = entry_name.char_indices();
    for p_ch in prefix.chars() {
        let (_, e_ch) = e_iter.next()?;
        let e_cmp = if e_ch == '\\' { '/' } else { e_ch };
        let p_cmp = if p_ch == '\\' { '/' } else { p_ch };
        if !e_cmp.to_lowercase().eq(p_cmp.to_lowercase()) {
            return None;
        }
    }
    let end_byte = e_iter.next().map_or(entry_name.len(), |(idx, _)| idx);
    Some(&entry_name[end_byte..])
}

fn is_safe_zip_rel_path(rel: &str) -> bool {
    if rel.is_empty() {
        return false;
    }
    for comp in Path::new(rel).components() {
        if matches!(
            comp,
            Component::ParentDir | Component::RootDir | Component::Prefix(_)
        ) {
            return false;
        }
    }
    true
}

fn clean_old_archives(archives_dir: &Path, keep_count: i32, log_path: &Path) {
    let safe_keep = keep_count.max(1) as usize;
    let Ok(rd) = fs::read_dir(archives_dir) else {
        return;
    };
    let mut full_zips: Vec<(SystemTime, String, PathBuf)> = Vec::new();
    let mut diff_zips: Vec<(SystemTime, String, PathBuf)> = Vec::new();

    for entry in rd.flatten() {
        let name = entry.file_name().to_string_lossy().to_string();
        let low = name.to_ascii_lowercase();
        let mt = entry.metadata().and_then(|m| m.modified()).unwrap_or(UNIX_EPOCH);
        if low.starts_with("backup_diff_") && low.ends_with(".zip") {
            diff_zips.push((mt, name, entry.path()));
        } else if low.starts_with("backup_2") && low.ends_with(".zip") {
            full_zips.push((mt, name, entry.path()));
        }
    }

    full_zips.sort_by_key(|a| std::cmp::Reverse(a.0));
    let mut oldest_kept_utc = None;
    if full_zips.len() > safe_keep {
        for (_, name, path) in &full_zips[safe_keep..] {
            if fs::remove_file(path).is_ok() {
                let _ = append_log_line(log_path, &format!("Удален старый полный архив: {name}"));
            }
        }
        oldest_kept_utc = Some(full_zips[safe_keep - 1].0);
    } else if let Some(last) = full_zips.last() {
        oldest_kept_utc = Some(last.0);
    }

    if let Some(oldest_t) = oldest_kept_utc {
        for (mt, name, path) in diff_zips {
            if mt < oldest_t && fs::remove_file(&path).is_ok() {
                let _ = append_log_line(
                    log_path,
                    &format!("Удален устаревший дифференциальный архив: {name}"),
                );
            }
        }
    }
}

#[derive(Debug, Default)]
pub struct BackupSummary {
    pub backed_up_count: usize,
    pub total_bytes: i64,
    pub created_archive: Option<PathBuf>,
}

pub fn perform_backup<F>(
    cfg: &mut AppConfig,
    app_dir: &Path,
    mut progress: F,
) -> CoreResult<BackupSummary>
where
    F: FnMut(&str, u8),
{
    let log_path = app_dir.join("backup.log");
    let _mutex = BackupMutexGuard::acquire("Global\\ClearCore_BackupMutex_v1", 300_000)?;
    let _ = append_log_line(&log_path, "=== ЗАПУСК РЕЗЕРВНОГО КОПИРОВАНИЯ ===");

    let storage_root = get_storage_root(cfg, app_dir);
    is_directory_writable(&storage_root).map_err(|e| CoreError::StorageNotWritable {
        path: storage_root.to_string_lossy().to_string(),
        reason: e.to_string(),
    })?;

    let lang = Language::from_code(&cfg.language);
    let mut format = if cfg.backup_format.trim().is_empty() {
        if cfg.create_zip_archive { "both" } else { "simple" }.to_string()
    } else {
        cfg.backup_format.trim().to_ascii_lowercase()
    };
    if !matches!(format.as_str(), "simple" | "zip" | "both") {
        format = "both".to_string();
    }
    let save_folders = format == "simple" || format == "both";
    let create_zip = format == "zip" || format == "both";
    let archives_dir = storage_root.join("Archives");
    let stage_root = if save_folders {
        storage_root.clone()
    } else {
        storage_root.join(format!("_zip_stage_{}", uuid::Uuid::new_v4()))
    };
    if !save_folders {
        fs::create_dir_all(&stage_root).map_err(|e| CoreError::Io {
            context: "create zip stage dir".to_string(),
            source: e,
        })?;
    }

    let mut summary = BackupSummary::default();
    let res = (|| -> CoreResult<()> {
        let total = cfg.items.len().max(1);
        let mut lazy_cloud_map: Option<HashMap<String, Vec<String>>> = None;

        for idx in 0..cfg.items.len() {
            let pct = (((idx + 1) * 90) / total).min(90) as u8;
            let item_name = cfg.items[idx].name.clone();
            if !cfg.items[idx].enabled {
                progress(&item_name, pct);
                continue;
            }
            if should_skip_by_cloud_exclude(&cfg.items[idx], cfg, app_dir, &mut lazy_cloud_map) {
                let _ = append_log_line(
                    &log_path,
                    &format!("[Облачное исключение] Пропуск «{item_name}»."),
                );
                continue;
            }
            progress(&item_name, pct);

            let mut effective_paths = cfg.items[idx].paths.clone();
            prune_redundant_parent_paths(&mut effective_paths);
            let mut effective_reg_keys = cfg.items[idx].registry_keys.clone();
            prune_redundant_parent_registry_keys(&mut effective_reg_keys);

            let safe_name = sanitize_file_name(&cfg.items[idx].name);
            let section = format!("{}s", cfg.items[idx].item_type);
            let target_dir = stage_root.join(&section).join(&safe_name);
            let persistent_dir = storage_root.join(&section).join(&safe_name);

            if cfg.only_constructive {
                let mut has_prior = false;
                if persistent_dir.is_dir() {
                    let count = WalkDir::new(&persistent_dir)
                        .into_iter()
                        .flatten()
                        .filter(|e| {
                            e.file_type().is_file() && {
                                let fn_low = e.file_name().to_string_lossy().to_ascii_lowercase();
                                !fn_low.starts_with("_meta")
                                    && !fn_low.ends_with(".bat")
                                    && !fn_low.ends_with(".txt")
                            }
                        })
                        .count();
                    has_prior = count > 0;
                } else if !save_folders
                    && does_item_exist_in_latest_archives(&archives_dir, &section, &safe_name)
                {
                    has_prior = true;
                }

                if has_prior {
                    let mut live_files = 0usize;
                    for rp in &effective_paths {
                        let exp = apply_redirects(&expand_portable_path(rp), cfg, false);
                        let p = Path::new(&exp);
                        if p.is_file() {
                            if !is_path_excluded(&exp, cfg) {
                                live_files += 1;
                            }
                        } else if p.is_dir() {
                            for e in WalkDir::new(p).follow_links(false).into_iter().flatten() {
                                if e.file_type().is_file()
                                    && !is_path_excluded(&e.path().to_string_lossy(), cfg)
                                {
                                    live_files += 1;
                                    break;
                                }
                            }
                        }
                    }
                    let live_regs = effective_reg_keys
                        .iter()
                        .filter(|rk| !is_registry_excluded(rk, cfg) && registry_key_exists(rk))
                        .count();

                    if live_files == 0 && live_regs == 0 {
                        let _ = append_log_line(
                            &log_path,
                            &format!(
                                "[onlyConstructive] Пропуск «{}»: исходники удалены, существующая копия сохранена.",
                                cfg.items[idx].name
                            ),
                        );
                        continue;
                    }
                }
            }

            let _ = fs::create_dir_all(&target_dir);
            let mut item_bytes: i64 = 0;
            let mut files_copied: i32 = 0;

            // 1. Metadata
            let meta = ItemMetaJson {
                name: &cfg.items[idx].name,
                item_type: &cfg.items[idx].item_type,
                id: &cfg.items[idx].id,
                paths: &effective_paths,
                registry_keys: &effective_reg_keys,
                timestamp: Local::now().format("%Y-%m-%d %H:%M:%S").to_string(),
            };
            if let Ok(meta_json) = serde_json::to_string_pretty(&meta) {
                let _ = fs::write(target_dir.join("_meta.json"), meta_json.as_bytes());
            }

            // 2. Files & Folders
            for raw_path in &effective_paths {
                let exp = apply_redirects(&expand_portable_path(raw_path), cfg, false);
                let src = Path::new(&exp);
                if src.is_file() {
                    if is_path_excluded(&exp, cfg) {
                        continue;
                    }
                    if let (Ok(meta_f), Some(fname)) = (src.metadata(), src.file_name()) {
                        let dest_file = target_dir.join(fname);
                        if copy_file_shared_with_retry(src, &dest_file, 3).is_ok() {
                            files_copied += 1;
                        }
                        item_bytes += meta_f.len() as i64;
                    }
                } else if src.is_dir() {
                    if is_path_excluded(&exp, cfg) {
                        continue;
                    }
                    if let Some(sub_name) = src.file_name() {
                        let dest_sub = target_dir.join(sub_name);
                        item_bytes +=
                            copy_directory_smart(src, &dest_sub, &mut files_copied, Some(cfg));
                    }
                }
            }

            // 2.5 Browser bookmarks / extensions & OBS assets
            backup_browser_artifacts(&cfg.items[idx], &target_dir);
            crate::profiles::backup_obs_assets(
                &cfg.items[idx],
                &target_dir,
                cfg,
                lang,
                &mut files_copied,
                &mut item_bytes,
            );

            // 3. Registry export
            for rk in &effective_reg_keys {
                let norm = normalize_registry_key(rk);
                if is_registry_excluded(&norm, cfg) {
                    continue;
                }
                let reg_file_name = format!(
                    "registry_{}.reg",
                    sanitize_file_name(&norm.replace('\\', "_"))
                );
                let dest_reg = target_dir.join(reg_file_name);
                if export_registry_key(&norm, &dest_reg).is_ok() && dest_reg.is_file() {
                    if let Ok(m) = dest_reg.metadata() {
                        item_bytes += m.len() as i64;
                        files_copied += 1;
                    }
                }
            }

            // 4. Manual restore scripts
            let mut effective_item = cfg.items[idx].clone();
            effective_item.paths = effective_paths;
            effective_item.registry_keys = effective_reg_keys;
            generate_manual_restore_files(&effective_item, &target_dir, lang);
            let _ = append_log_line(
                &log_path,
                &format!(
                    "Элемент «{}»: байт={}, обновлено файлов/реестров={}",
                    cfg.items[idx].name, item_bytes, files_copied
                ),
            );

            cfg.items[idx].last_size = item_bytes;
            cfg.items[idx].last_backup =
                Some(Local::now().format("%Y-%m-%d %H:%M:%S").to_string());
            summary.total_bytes += item_bytes;
            summary.backed_up_count += 1;
        }

        // Prune deleted items' persistent folders when save_folders = true
        let mut active_by_sec: HashMap<String, HashSet<String>> = HashMap::new();
        let mut enabled_by_sec: HashMap<String, HashSet<String>> = HashMap::new();
        for it in &cfg.items {
            let sec = format!("{}s", it.item_type);
            let sn = sanitize_file_name(&it.name).to_lowercase();
            active_by_sec.entry(sec.clone()).or_default().insert(sn.clone());
            if it.enabled {
                enabled_by_sec.entry(sec).or_default().insert(sn);
            }
        }
        if save_folders {
            for sec in ["Games", "Apps"] {
                let sec_dir = storage_root.join(sec);
                let active_set = active_by_sec.get(sec);
                if let Ok(rd) = fs::read_dir(&sec_dir) {
                    for sub in rd.flatten() {
                        if sub.path().is_dir() {
                            let name_low = sub.file_name().to_string_lossy().to_lowercase();
                            if !active_set.is_some_and(|s| s.contains(&name_low)) {
                                let _ = fs::remove_dir_all(sub.path());
                            }
                        }
                    }
                }
            }
        }

        // 5. Full or Differential ZIP archive (atomic .zip.tmp -> .zip)
        if create_zip {
            let _ = fs::create_dir_all(&archives_dir);
            if let Ok(rd) = fs::read_dir(&archives_dir) {
                for e in rd.flatten() {
                    let n = e.file_name().to_string_lossy().to_ascii_lowercase();
                    if n.starts_with("backup_") && n.ends_with(".zip.tmp") {
                        let _ = fs::remove_file(e.path());
                    }
                }
            }

            let baseline_path = archives_dir.join("_full_baseline.json");
            let mut baseline: Option<ArchiveBaselineState> = if cfg.differential_limit > 0
                && baseline_path.is_file()
            {
                fs::read_to_string(&baseline_path)
                    .ok()
                    .and_then(|s| serde_json::from_str(s.trim_start_matches('\u{FEFF}')).ok())
            } else {
                None
            };

            let is_diff = cfg.differential_limit > 0
                && baseline.as_ref().is_some_and(|b| {
                    !b.full_archive.is_empty()
                        && archives_dir.join(&b.full_archive).is_file()
                        && b.diff_count < cfg.differential_limit
                });

            let stamp = Local::now().format("%Y-%m-%d_%H-%M-%S").to_string();
            let zip_name = if is_diff {
                format!("Backup_Diff_{stamp}.zip")
            } else {
                format!("Backup_{stamp}.zip")
            };
            let today_zip = archives_dir.join(&zip_name);
            let temp_zip = PathBuf::from(format!("{}.tmp", today_zip.to_string_lossy()));
            let _ = fs::remove_file(&temp_zip);

            progress("ZIP", 95);

            let mut entries_added = 0usize;
            let mut new_full_files: HashMap<String, String> = HashMap::new();
            let baseline_map: HashMap<String, String> = if is_diff {
                baseline
                    .as_ref()
                    .map(|b| {
                        b.files
                            .iter()
                            .map(|(k, v)| (k.to_lowercase(), v.clone()))
                            .collect()
                    })
                    .unwrap_or_default()
            } else {
                HashMap::new()
            };

            let zip_result = (|| -> io::Result<()> {
                let file = File::create(&temp_zip)?;
                let mut zip = ZipWriter::new(file);
                let opts = SimpleFileOptions::default()
                    .compression_method(CompressionMethod::Deflated);

                if is_diff {
                    if let Some(ref b) = baseline {
                        let meta_obj = DiffMetaJson {
                            base_full_archive: b.full_archive.clone(),
                            created_utc: Utc::now().to_rfc3339(),
                        };
                        if let Ok(mjson) = serde_json::to_string(&meta_obj) {
                            zip.start_file("_diff_meta.json", opts)?;
                            zip.write_all(mjson.as_bytes())?;
                        }
                    }
                }

                for sec in ["Games", "Apps"] {
                    let sec_src = stage_root.join(sec);
                    if !sec_src.is_dir() {
                        continue;
                    }
                    let allowed = enabled_by_sec.get(sec);
                    let Ok(dirs) = fs::read_dir(&sec_src) else {
                        continue;
                    };
                    for item_dir in dirs.flatten() {
                        if !item_dir.path().is_dir() {
                            continue;
                        }
                        let dir_low = item_dir.file_name().to_string_lossy().to_lowercase();
                        if !allowed.is_some_and(|s| s.contains(&dir_low)) {
                            continue;
                        }
                        for entry in WalkDir::new(item_dir.path()).into_iter().flatten() {
                            if !entry.file_type().is_file() {
                                continue;
                            }
                            let Ok(rel) = entry.path().strip_prefix(&sec_src) else {
                                continue;
                            };
                            let fn_low = entry.file_name().to_string_lossy().to_lowercase();
                            let is_meta_or_reg = is_clearcore_meta_file(&fn_low) || fn_low.ends_with(".reg");
                            if !is_meta_or_reg {
                                let fake_rel_win = format!(
                                    "C:\\{}",
                                    rel.to_string_lossy().replace('/', "\\")
                                );
                                if is_path_excluded(&fake_rel_win, cfg) {
                                    continue;
                                }
                            }
                            let entry_name = format!(
                                "{sec}/{}",
                                rel.to_string_lossy().replace('\\', "/")
                            );
                            let Ok(meta_f) = entry.metadata() else {
                                continue;
                            };
                            let sig = file_signature(&meta_f);

                            if is_diff {
                                if is_clearcore_meta_file(&fn_low) {
                                    continue;
                                }
                                let unchanged = baseline_map
                                    .get(&entry_name.to_lowercase())
                                    .is_some_and(|v| v == &sig);
                                if unchanged {
                                    continue;
                                }
                            } else {
                                new_full_files.insert(entry_name.clone(), sig);
                            }

                            let mut f = File::open(entry.path())?;
                            zip.start_file(&entry_name, opts)?;
                            io::copy(&mut f, &mut zip)?;
                            entries_added += 1;
                        }
                    }
                }
                zip.finish()?;
                Ok(())
            })();

            if let Err(err) = zip_result {
                let _ = fs::remove_file(&temp_zip);
                let _ = append_log_line(&log_path, &format!("Ошибка создания ZIP архива: {err}"));
            } else if is_diff && entries_added == 0 {
                let _ = fs::remove_file(&temp_zip);
                let _ = append_log_line(
                    &log_path,
                    "Дифференциальный бэкап: изменений нет, создание пустого архива пропущено.",
                );
            } else {
                if today_zip.exists() {
                    let _ = fs::remove_file(&today_zip);
                }
                if fs::rename(&temp_zip, &today_zip).is_ok() {
                    summary.created_archive = Some(today_zip.clone());
                    if is_diff {
                        if let Some(ref mut b) = baseline {
                            b.diff_count += 1;
                            if let Ok(json) = serde_json::to_string_pretty(b) {
                                write_bytes_atomic(&baseline_path, json.as_bytes());
                            }
                        }
                    } else if cfg.differential_limit > 0 {
                        let next_base = ArchiveBaselineState {
                            full_archive: zip_name,
                            diff_count: 0,
                            files: new_full_files,
                        };
                        if let Ok(json) = serde_json::to_string_pretty(&next_base) {
                            write_bytes_atomic(&baseline_path, json.as_bytes());
                        }
                    }
                    clean_old_archives(&archives_dir, cfg.max_zip_archives_to_keep, &log_path);
                }
            }
        }

        // 6. Rclone auto-sync
        if cfg.sync_cloud_on_backup
            && !cfg.rclone_remote.trim().is_empty()
            && !cfg.rclone_remote.trim().starts_with('(')
        {
            progress("Cloud", 98);
            let _ = sync_cloud(cfg, app_dir, &log_path, lang);
        }

        cfg.last_backup_time = Some(Local::now().format("%Y-%m-%d %H:%M:%S").to_string());
        save_config_to_path(cfg, &app_dir.join("config.json"))?;
        progress("Done", 100);
        let _ = append_log_line(
            &log_path,
            &format!(
                "=== БЭКАП ЗАВЕРШЕН. Элементов: {}, байт: {} ===",
                summary.backed_up_count, summary.total_bytes
            ),
        );
        Ok(())
    })();

    if !save_folders && stage_root.exists() {
        let _ = fs::remove_dir_all(&stage_root);
    }
    res?;
    Ok(summary)
}

fn extract_entries_from_zip(zip_path: &Path, entry_prefix: &str, dest_dir: &Path) -> bool {
    let Ok(file) = File::open(zip_path) else {
        return false;
    };
    let Ok(mut za) = ZipArchive::new(file) else {
        return false;
    };
    let mut extracted_any = false;

    for i in 0..za.len() {
        let Ok(mut entry) = za.by_index(i) else {
            continue;
        };
        if entry.is_dir() {
            continue;
        }
        let name_norm = entry.name().replace('\\', "/");
        let Some(stripped) = strip_zip_prefix_ci(&name_norm, entry_prefix) else {
            continue;
        };
        let rel = stripped.trim_start_matches('/');
        if !is_safe_zip_rel_path(rel) {
            continue;
        }
        let out_path = dest_dir.join(rel.replace('/', "\\"));
        if let Some(parent) = out_path.parent() {
            let _ = fs::create_dir_all(parent);
        }
        if let Ok(mut out_f) = File::create(&out_path) {
            if io::copy(&mut entry, &mut out_f).is_ok() {
                extracted_any = true;
            }
        }
    }
    extracted_any
}

fn extract_item_from_archives(
    archives_dir: &Path,
    section: &str,
    safe_name: &str,
    temp_extract: &Path,
) -> bool {
    if !archives_dir.is_dir() {
        return false;
    }
    let prefix = format!("{section}/{safe_name}/");
    let prefix_low = prefix.to_lowercase();
    let Ok(rd) = fs::read_dir(archives_dir) else {
        return false;
    };

    let mut full_zips: Vec<(SystemTime, String, PathBuf)> = Vec::new();
    let mut diff_zips: Vec<(SystemTime, String, PathBuf)> = Vec::new();
    for e in rd.flatten() {
        let name = e.file_name().to_string_lossy().to_string();
        let low = name.to_ascii_lowercase();
        let mt = e.metadata().and_then(|m| m.modified()).unwrap_or(UNIX_EPOCH);
        if low.starts_with("backup_diff_") && low.ends_with(".zip") {
            diff_zips.push((mt, name, e.path()));
        } else if low.starts_with("backup_2") && low.ends_with(".zip") {
            full_zips.push((mt, name, e.path()));
        }
    }

    full_zips.sort_by_key(|a| std::cmp::Reverse(a.0));
    let mut matched_full: Option<(SystemTime, String, PathBuf)> = None;
    for fz in full_zips {
        let Ok(file) = File::open(&fz.2) else {
            continue;
        };
        let Ok(mut za) = ZipArchive::new(file) else {
            continue;
        };
        let mut found = false;
        for i in 0..za.len() {
            if let Ok(en) = za.by_index(i) {
                if !en.is_dir() && en.name().replace('\\', "/").to_lowercase().starts_with(&prefix_low) {
                    found = true;
                    break;
                }
            }
        }
        if found {
            matched_full = Some(fz);
            break;
        }
    }

    let Some((full_mt, full_name, full_path)) = matched_full else {
        return false;
    };
    if fs::create_dir_all(temp_extract).is_err() {
        return false;
    }

    let ok = extract_entries_from_zip(&full_path, &prefix, temp_extract);
    diff_zips.sort_by_key(|a| a.0);

    for (diff_mt, _, diff_path) in diff_zips {
        if diff_mt < full_mt {
            continue;
        }
        let mut belongs = true;
        if let Ok(df) = File::open(&diff_path) {
            if let Ok(mut dza) = ZipArchive::new(df) {
                if let Ok(mut meta_e) = dza.by_name("_diff_meta.json") {
                    let mut buf = String::new();
                    if meta_e.read_to_string(&mut buf).is_ok() {
                        if let Ok(meta) = serde_json::from_str::<DiffMetaRead>(&buf) {
                            if let Some(base_arch) = meta.base_full_archive {
                                belongs = base_arch.eq_ignore_ascii_case(&full_name);
                            }
                        }
                    }
                }
            }
        }
        if belongs {
            extract_entries_from_zip(&diff_path, &prefix, temp_extract);
        }
    }
    ok
}

pub fn perform_restore<F>(
    cfg: &AppConfig,
    app_dir: &Path,
    item_ids: &[String],
    mut progress: F,
) -> CoreResult<usize>
where
    F: FnMut(&str, u8),
{
    let log_path = app_dir.join("backup.log");
    let _ = append_log_line(&log_path, "=== ЗАПУСК ВОССТАНОВЛЕНИЯ ===");
    let storage_root = get_storage_root(cfg, app_dir);
    let archives_dir = storage_root.join("Archives");

    let total = item_ids.len().max(1);
    let mut restored_count = 0usize;

    for (idx, id) in item_ids.iter().enumerate() {
        let Some(item) = cfg.items.iter().find(|x| &x.id == id) else {
            continue;
        };
        let pct = (((idx + 1) * 100) / total).min(100) as u8;
        progress(&item.name, pct);

        let mut services_to_restart: Vec<&'static str> = Vec::new();
        for svc in get_associated_windows_services(item) {
            if is_service_running(svc).unwrap_or(false) && control_service(svc, false).is_ok() {
                services_to_restart.push(svc);
            }
        }

        let safe_name = sanitize_file_name(&item.name);
        let section = format!("{}s", item.item_type);
        let direct_dir = storage_root.join(&section).join(&safe_name);
        let mut temp_extract: Option<PathBuf> = None;

        let backup_dir = if direct_dir.is_dir() {
            direct_dir
        } else {
            let tmp = std::env::temp_dir().join(format!("ClearCore_Restore_{}", uuid::Uuid::new_v4()));
            if extract_item_from_archives(&archives_dir, &section, &safe_name, &tmp) {
                temp_extract = Some(tmp.clone());
                tmp
            } else {
                let _ = fs::remove_dir_all(&tmp);
                for svc in services_to_restart {
                    let _ = control_service(svc, true);
                }
                let _ = append_log_line(
                    &log_path,
                    &format!("Копия для {} не найдена ни в папке, ни в ZIP.", item.name),
                );
                continue;
            }
        };

        // 1. Restore paths
        for raw_path in &item.paths {
            let Some(target_path) =
                resolve_restore_target_path(raw_path, cfg, &item.name, &log_path)
            else {
                continue;
            };
            let tp = Path::new(&target_path);
            let entry_name = tp.file_name().and_then(|n| n.to_str()).unwrap_or("");
            let candidate = if entry_name.is_empty() {
                backup_dir.clone()
            } else {
                backup_dir.join(entry_name)
            };

            let is_dir_backup = candidate.is_dir()
                || target_path.ends_with('\\')
                || tp.is_dir()
                || (!candidate.is_file() && tp.extension().is_none());

            if is_dir_backup && !candidate.is_file() {
                if candidate.is_dir() {
                    let _ = fs::create_dir_all(tp);
                    let mut dummy = 0;
                    copy_directory_smart(&candidate, tp, &mut dummy, None);
                } else if backup_dir.is_dir() {
                    let _ = fs::create_dir_all(tp);
                    if let Ok(rd) = fs::read_dir(&backup_dir) {
                        for e in rd.flatten() {
                            let ep = e.path();
                            let fname_low = e.file_name().to_string_lossy().to_lowercase();
                            if is_clearcore_meta_file(&fname_low)
                                || ep
                                    .extension()
                                    .and_then(|ex| ex.to_str())
                                    .is_some_and(|ex| ex.eq_ignore_ascii_case("reg"))
                            {
                                continue;
                            }
                            let dst = tp.join(e.file_name());
                            if ep.is_dir() {
                                let mut dummy = 0;
                                copy_directory_smart(&ep, &dst, &mut dummy, None);
                            } else if ep.is_file() {
                                let _ = copy_file_shared_with_retry(&ep, &dst, 3);
                            }
                        }
                    }
                }
            } else if candidate.is_file() {
                let _ = copy_file_shared_with_retry(&candidate, tp, 3);
            }
        }

        // 1.5 OBS external assets
        restore_obs_assets(item, &backup_dir, cfg, |rp, c, name| {
            resolve_restore_target_path(rp, c, name, &log_path)
        });

        // 2. Registry .reg import
        if let Ok(rd) = fs::read_dir(&backup_dir) {
            for e in rd.flatten() {
                let p = e.path();
                if p.extension()
                    .and_then(|ex| ex.to_str())
                    .is_some_and(|ex| ex.eq_ignore_ascii_case("reg"))
                {
                    if let Err(err) = import_registry_file(&p) {
                        let _ = append_log_line(
                            &log_path,
                            &format!("Ошибка импорта {}: {err}", p.display()),
                        );
                    }
                }
            }
        }

        // 3. Minecraft .pw.toml mod restoration
        restore_pw_toml_mods(
            item,
            cfg,
            |rp, c, name| resolve_restore_target_path(rp, c, name, &log_path),
            &log_path,
        );

        if let Some(tmp) = temp_extract {
            let _ = fs::remove_dir_all(tmp);
        }
        for svc in services_to_restart {
            let _ = control_service(svc, true);
        }
        restored_count += 1;
    }

    let _ = append_log_line(&log_path, "=== ВОССТАНОВЛЕНИЕ ЗАВЕРШЕНО ===");
    Ok(restored_count)
}
