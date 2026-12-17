use std::collections::{HashMap, HashSet};
use std::fs;
use std::io::Read;
use std::path::{Path, PathBuf};
use std::time::Duration;

use clearcore_win::fs_win::copy_file_shared_with_retry;
use clearcore_win::known_folders;
use clearcore_win::registry::{read_registry_string, HKeyRoot};
use clearcore_win::uac_service::find_running_processes;
use reqwest::blocking::Client;
use serde::{Deserialize, Serialize};
use sha1::Sha1;
use sha2::{Digest, Sha256, Sha512};
use walkdir::WalkDir;

use crate::config::append_log_line;
use crate::filters::{is_junk_relative_path, is_junk_subfolder, is_path_excluded};
use crate::i18n::Language;
use crate::models::{AppConfig, BackupItem};
use crate::paths::{
    apply_redirects, convert_to_portable_path, expand_portable_path, remap_legacy_cross_pc_path,
    replace_case_insensitive, sanitize_file_name,
};

pub fn get_associated_windows_services(item: &BackupItem) -> Vec<&'static str> {
    let is_windhawk = item.name.to_ascii_lowercase().contains("windhawk")
        || item
            .paths
            .iter()
            .any(|p| p.to_ascii_lowercase().contains("windhawk"))
        || item
            .registry_keys
            .iter()
            .any(|r| r.to_ascii_lowercase().contains("windhawk"));
    if is_windhawk {
        vec!["WindhawkService"]
    } else {
        Vec::new()
    }
}

// =========================================================================
// Prism Launcher / Minecraft .pw.toml Light Mods Mode
// =========================================================================

#[derive(Debug, Clone, Default)]
pub struct PwTomlEntry {
    pub filename: String,
    pub url: String,
    pub hash_format: String,
    pub hash_value: String,
}

pub fn parse_pw_toml_entry(toml_path: &Path) -> Option<PwTomlEntry> {
    let raw = fs::read_to_string(toml_path).ok()?;
    let mut out = PwTomlEntry::default();
    for line in raw.lines() {
        let trimmed = line.trim();
        if trimmed.is_empty() || trimmed.starts_with('#') || trimmed.starts_with('[') {
            continue;
        }
        let Some((k, v)) = trimmed.split_once('=') else {
            continue;
        };
        let key = k.trim().to_ascii_lowercase();
        let val = v.trim().trim_matches(|c| c == '"' || c == '\'').to_string();
        match key.as_str() {
            "filename" if out.filename.is_empty() => out.filename = val,
            "url" if out.url.is_empty() => out.url = val,
            "hash-format" if out.hash_format.is_empty() => {
                out.hash_format = val.to_ascii_lowercase()
            }
            "hash" if out.hash_value.is_empty() => out.hash_value = val.to_ascii_lowercase(),
            _ => {}
        }
    }
    if out.filename.is_empty() {
        None
    } else {
        Some(out)
    }
}

pub fn get_pw_toml_downloadable_filenames(dir_path: &Path) -> HashSet<String> {
    let mut set = HashSet::new();
    let index_dir = dir_path.join(".index");
    if !index_dir.is_dir() {
        return set;
    }
    if let Ok(entries) = fs::read_dir(index_dir) {
        for entry in entries.flatten() {
            let p = entry.path();
            if p.file_name()
                .and_then(|n| n.to_str())
                .is_some_and(|n| n.to_ascii_lowercase().ends_with(".pw.toml"))
            {
                if let Some(parsed) = parse_pw_toml_entry(&p) {
                    let u_low = parsed.url.to_ascii_lowercase();
                    if u_low.starts_with("http://") || u_low.starts_with("https://") {
                        set.insert(parsed.filename.to_lowercase());
                    }
                }
            }
        }
    }
    set
}

fn verify_file_hash(path: &Path, hash_format: &str, expected_hex: &str) -> bool {
    if expected_hex.is_empty() || !matches!(hash_format, "sha1" | "sha256" | "sha512") {
        return true;
    }
    let Ok(mut file) = fs::File::open(path) else {
        return false;
    };
    let mut buf = [0u8; 65536];
    let actual_hex = match hash_format {
        "sha1" => {
            let mut hasher = Sha1::new();
            loop {
                match file.read(&mut buf) {
                    Ok(0) => break,
                    Ok(n) => hasher.update(&buf[..n]),
                    Err(_) => return false,
                }
            }
            hex::encode(hasher.finalize())
        }
        "sha512" => {
            let mut hasher = Sha512::new();
            loop {
                match file.read(&mut buf) {
                    Ok(0) => break,
                    Ok(n) => hasher.update(&buf[..n]),
                    Err(_) => return false,
                }
            }
            hex::encode(hasher.finalize())
        }
        _ => {
            let mut hasher = Sha256::new();
            loop {
                match file.read(&mut buf) {
                    Ok(0) => break,
                    Ok(n) => hasher.update(&buf[..n]),
                    Err(_) => return false,
                }
            }
            hex::encode(hasher.finalize())
        }
    };
    actual_hex.eq_ignore_ascii_case(expected_hex)
}

pub fn restore_pw_toml_mods(
    item: &BackupItem,
    cfg: &AppConfig,
    resolve_fn: impl Fn(&str, &AppConfig, &str) -> Option<String>,
    log_path: &Path,
) {
    let Ok(client) = Client::builder()
        .timeout(Duration::from_secs(20))
        .user_agent("ClearCore/2.0")
        .build()
    else {
        return;
    };

    for raw_path in &item.paths {
        let Some(target_root) = resolve_fn(raw_path, cfg, &item.name) else {
            continue;
        };
        let root_p = Path::new(&target_root);
        if !root_p.is_dir() {
            continue;
        }
        for entry in WalkDir::new(root_p).follow_links(false).into_iter().flatten() {
            if !entry.file_type().is_dir()
                || !entry.file_name().to_string_lossy().eq_ignore_ascii_case(".index")
            {
                continue;
            }
            let Some(mods_dir) = entry.path().parent() else {
                continue;
            };
            let Ok(rd) = fs::read_dir(entry.path()) else {
                continue;
            };
            for tf in rd.flatten() {
                let toml_path = tf.path();
                if !toml_path
                    .file_name()
                    .and_then(|n| n.to_str())
                    .is_some_and(|n| n.to_ascii_lowercase().ends_with(".pw.toml"))
                {
                    continue;
                }
                let Some(parsed) = parse_pw_toml_entry(&toml_path) else {
                    continue;
                };
                let u_low = parsed.url.to_ascii_lowercase();
                if !u_low.starts_with("http://") && !u_low.starts_with("https://") {
                    continue;
                }
                let dest_mod = mods_dir.join(&parsed.filename);
                if dest_mod.exists() {
                    continue;
                }
                let tmp_dl = PathBuf::from(format!("{}.tmp", dest_mod.to_string_lossy()));
                let ok_dl = (|| -> Result<(), String> {
                    let resp = client
                        .get(&parsed.url)
                        .send()
                        .and_then(|r| r.error_for_status())
                        .map_err(|e| e.to_string())?;
                    let bytes = resp.bytes().map_err(|e| e.to_string())?;
                    fs::write(&tmp_dl, &bytes).map_err(|e| e.to_string())?;
                    if !verify_file_hash(&tmp_dl, &parsed.hash_format, &parsed.hash_value) {
                        return Err("hash mismatch".to_string());
                    }
                    if dest_mod.exists() {
                        let _ = fs::remove_file(&dest_mod);
                    }
                    fs::rename(&tmp_dl, &dest_mod).map_err(|e| e.to_string())?;
                    Ok(())
                })();

                let _ = fs::remove_file(&tmp_dl);
                match ok_dl {
                    Ok(()) => {
                        let _ = append_log_line(
                            log_path,
                            &format!("[pw.toml] Докачан мод: {}", parsed.filename),
                        );
                    }
                    Err(e) => {
                        let _ = append_log_line(
                            log_path,
                            &format!("[pw.toml] Ошибка загрузки {}: {e}", parsed.filename),
                        );
                    }
                }
            }
        }
    }
}

// =========================================================================
// Smart directory copy shared across Backup, Restore & OBS
// =========================================================================

pub fn copy_directory_smart(
    src_dir: &Path,
    dst_dir: &Path,
    files_copied: &mut i32,
    cfg: Option<&AppConfig>,
) -> i64 {
    let Some(dir_name) = src_dir.file_name().and_then(|n| n.to_str()) else {
        return 0;
    };
    if !src_dir.is_dir()
        || is_junk_subfolder(dir_name)
        || is_junk_relative_path(&src_dir.to_string_lossy())
    {
        return 0;
    }
    if let Some(c) = cfg {
        if is_path_excluded(&src_dir.to_string_lossy(), c) {
            return 0;
        }
    }

    let mut dst_created = dst_dir.is_dir();
    let mut bytes: i64 = 0;

    let norm_lower = src_dir
        .to_string_lossy()
        .replace('/', "\\")
        .to_ascii_lowercase();
    let is_mods_or_plugins = norm_lower.ends_with(r"\mods")
        || norm_lower.contains(r"\mods\")
        || norm_lower.ends_with(r"\modssource")
        || norm_lower.contains(r"\modssource\")
        || norm_lower.ends_with(r"\plugins")
        || norm_lower.contains(r"\plugins\");

    let skip_toml_mods = match cfg {
        Some(c) if c.light_mods_mode => get_pw_toml_downloadable_filenames(src_dir),
        _ => HashSet::new(),
    };

    if let Ok(entries) = fs::read_dir(src_dir) {
        for entry in entries.flatten() {
            let path = entry.path();
            if path.is_file() {
                let p_str = path.to_string_lossy().to_string();
                if let Some(c) = cfg {
                    if is_path_excluded(&p_str, c) {
                        continue;
                    }
                }
                let fn_lower = entry.file_name().to_string_lossy().to_ascii_lowercase();
                let ext = path
                    .extension()
                    .and_then(|e| e.to_str())
                    .map(|e| format!(".{}", e.to_ascii_lowercase()))
                    .unwrap_or_default();

                let is_installer = ext == ".exe"
                    && (fn_lower.starts_with("installer")
                        || fn_lower.contains("setup")
                        || fn_lower == "update.exe"
                        || fn_lower == "updater.exe");
                if is_installer
                    || matches!(
                        ext.as_str(),
                        ".msi" | ".msix" | ".appx" | ".nupkg" | ".dmp" | ".mdmp" | ".hdmp" | ".pdb"
                    )
                    || (ext == ".dll" && !is_mods_or_plugins)
                    || (ext == ".exe" && !is_mods_or_plugins && fn_lower != "windhawk.exe")
                {
                    continue;
                }

                if !skip_toml_mods.is_empty()
                    && (ext == ".jar" || ext == ".zip")
                    && skip_toml_mods.contains(&fn_lower)
                {
                    continue;
                }

                let Ok(src_meta) = entry.metadata() else {
                    continue;
                };
                let target_file = dst_dir.join(entry.file_name());
                let mut need_copy = true;
                if target_file.exists() {
                    if let Ok(dst_meta) = fs::metadata(&target_file) {
                        let same_len = dst_meta.len() == src_meta.len();
                        let newer_or_eq = match (dst_meta.modified(), src_meta.modified()) {
                            (Ok(dm), Ok(sm)) => dm >= sm,
                            _ => false,
                        };
                        if same_len && newer_or_eq {
                            need_copy = false;
                        }
                    }
                }

                if !need_copy {
                    bytes += src_meta.len() as i64;
                } else {
                    if !dst_created {
                        let _ = fs::create_dir_all(dst_dir);
                        dst_created = true;
                    }
                    if copy_file_shared_with_retry(&path, &target_file, 3).is_ok() {
                        *files_copied += 1;
                        bytes += src_meta.len() as i64;
                    }
                }
            } else if path.is_dir() {
                let sub_dst = dst_dir.join(entry.file_name());
                bytes += copy_directory_smart(&path, &sub_dst, files_copied, cfg);
            }
        }
    }

    bytes
}

// =========================================================================
// OBS Studio Scene Assets & Plugins Profile
// =========================================================================

const OBS_BUILTIN_PLUGINS: &[&str] = &[
    "obs-browser",
    "obs-websocket",
    "rtmp-services",
    "text-freetype2",
    "win-capture",
    "obs-ffmpeg",
    "obs-outputs",
    "obs-transitions",
    "obs-x264",
    "obs-qsv11",
    "obs-nvenc",
    "obs-text",
    "image-source",
    "win-dshow",
    "win-wasapi",
    "win-mf",
    "coreaudio-encoder",
    "vlc-video",
    "frontend-tools",
    "decklink",
    "obs-vst",
    "obs-filters",
    "obs-libfdk",
    "aja",
    "nv-filters",
    "obs-qsv11.dll",
    "obs-nvenc.dll",
    "obs-ffmpeg.dll",
    "obs-browser.dll",
    "obs-websocket.dll",
    "rtmp-services.dll",
    "text-freetype2.dll",
    "win-capture.dll",
    "obs-outputs.dll",
    "obs-transitions.dll",
    "obs-x264.dll",
    "obs-text.dll",
    "image-source.dll",
    "win-dshow.dll",
    "win-wasapi.dll",
    "win-mf.dll",
    "coreaudio-encoder.dll",
    "vlc-video.dll",
    "frontend-tools.dll",
    "decklink.dll",
    "decklink-captions.dll",
    "decklink-output-ui.dll",
    "obs-vst.dll",
    "obs-filters.dll",
    "obs-libfdk.dll",
    "aja-output-ui.dll",
    "aja.dll",
    "nv-filters.dll",
    "obs-webrtc.dll",
];

#[derive(Debug, Clone, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ObsAssetEntry {
    pub original_path: String,
    pub portable_path: String,
    pub rel_backup_path: String,
    pub is_dir: bool,
}

#[derive(Debug, Clone, Default, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ObsAssetsMap {
    pub source_user_profile: String,
    pub assets: Vec<ObsAssetEntry>,
    pub third_party_plugins: Vec<String>,
}

fn is_obs_builtin(name: &str) -> bool {
    OBS_BUILTIN_PLUGINS
        .iter()
        .any(|b| b.eq_ignore_ascii_case(name))
}

fn get_obs_install_dir_from_registry() -> Option<String> {
    for sub in [r"SOFTWARE\OBS Studio", r"SOFTWARE\WOW6432Node\OBS Studio"] {
        if let Ok(Some(val)) = read_registry_string(HKeyRoot::Hklm, sub, "") {
            if !val.is_empty() && Path::new(&val).is_dir() {
                return Some(val);
            }
        }
    }
    None
}

pub fn get_obs_config_dirs(raw_paths: &[String]) -> Vec<String> {
    let mut dirs: Vec<String> = Vec::new();
    for raw in raw_paths {
        if raw.trim().is_empty() {
            continue;
        }
        let expanded = expand_portable_path(raw).trim_end_matches(['\\', '/']).to_string();
        let p = Path::new(&expanded);
        if !p.is_dir() {
            continue;
        }
        let name = p
            .file_name()
            .and_then(|n| n.to_str())
            .unwrap_or("")
            .to_ascii_lowercase();
        let is_obs = name == "obs-studio"
            || p.join("basic").join("scenes").is_dir()
            || p.join("global.ini").is_file();
        if is_obs && !dirs.iter().any(|d| d.eq_ignore_ascii_case(&expanded)) {
            dirs.push(expanded);
        }
    }
    dirs
}

fn compute_obs_rel_backup_path(norm: &str) -> String {
    if let Some(unc) = norm.strip_prefix(r"\\") {
        return format!(r"UNC\{}", unc.trim_start_matches('\\'));
    }
    let bytes = norm.as_bytes();
    if bytes.len() >= 3 && bytes[0].is_ascii_alphabetic() && bytes[1] == b':' && bytes[2] == b'\\' {
        let drive = (bytes[0] as char).to_ascii_uppercase();
        let rest = norm[3..].trim_start_matches('\\');
        return if rest.is_empty() {
            drive.to_string()
        } else {
            format!(r"{drive}\{rest}")
        };
    }
    sanitize_file_name(norm)
}

fn is_sub_path_or_equal(cand: &str, parent_norm: &str) -> bool {
    if cand.is_empty() || parent_norm.is_empty() {
        return false;
    }
    let p = parent_norm.trim_end_matches('\\').to_lowercase();
    let c = cand.to_lowercase();
    c == p || c.starts_with(&(p + "\\"))
}

fn walk_obs_json(
    node: &serde_json::Value,
    parent_key: &str,
    in_slideshow: bool,
    obs_cfg_norm: &str,
    obs_inst_norm: &str,
    win_norm: &str,
    collected: &mut HashMap<String, ObsAssetEntry>,
) {
    match node {
        serde_json::Value::String(s) => {
            let mut raw = s.trim().trim_matches('"').to_string();
            if raw.is_empty() {
                return;
            }
            let lower = raw.to_ascii_lowercase();
            if lower.starts_with("http://")
                || lower.starts_with("https://")
                || lower.starts_with("rtmp://")
                || lower.starts_with("rtmps://")
                || lower.starts_with("udp://")
                || lower.starts_with("tcp://")
                || lower.starts_with("srt://")
                || lower.starts_with("rist://")
            {
                return;
            }
            if lower.starts_with("file:///") {
                raw = raw[8..].to_string();
            }
            let norm = raw.replace('/', "\\");
            let b = norm.as_bytes();
            if b.len() < 3 || !b[0].is_ascii_alphabetic() || b[1] != b':' || b[2] != b'\\' {
                return;
            }
            if is_sub_path_or_equal(&norm, obs_cfg_norm)
                || is_sub_path_or_equal(&norm, obs_inst_norm)
                || is_sub_path_or_equal(&norm, win_norm)
            {
                return;
            }
            let key = norm.to_lowercase();
            if collected.contains_key(&key) {
                return;
            }
            let p = Path::new(&norm);
            if p.is_file() {
                collected.insert(
                    key,
                    ObsAssetEntry {
                        original_path: norm.clone(),
                        portable_path: convert_to_portable_path(&norm),
                        rel_backup_path: compute_obs_rel_backup_path(&norm),
                        is_dir: false,
                    },
                );
            } else if p.is_dir()
                && (in_slideshow
                    || parent_key.eq_ignore_ascii_case("files")
                    || parent_key.eq_ignore_ascii_case("playlist"))
            {
                collected.insert(
                    key,
                    ObsAssetEntry {
                        original_path: norm.clone(),
                        portable_path: convert_to_portable_path(&norm),
                        rel_backup_path: compute_obs_rel_backup_path(&norm),
                        is_dir: true,
                    },
                );
            }
        }
        serde_json::Value::Object(map) => {
            for (k, v) in map {
                let slide = in_slideshow
                    || k.eq_ignore_ascii_case("files")
                    || k.eq_ignore_ascii_case("playlist");
                walk_obs_json(
                    v,
                    k,
                    slide,
                    obs_cfg_norm,
                    obs_inst_norm,
                    win_norm,
                    collected,
                );
            }
        }
        serde_json::Value::Array(arr) => {
            for elem in arr {
                walk_obs_json(
                    elem,
                    parent_key,
                    in_slideshow,
                    obs_cfg_norm,
                    obs_inst_norm,
                    win_norm,
                    collected,
                );
            }
        }
        _ => {}
    }
}

pub fn collect_obs_referenced_assets(obs_config_dir: &str) -> Vec<ObsAssetEntry> {
    let mut collected = HashMap::new();
    let cfg_path = Path::new(obs_config_dir);
    if !cfg_path.is_dir() {
        return Vec::new();
    }
    let install_dir = get_obs_install_dir_from_registry().unwrap_or_default();
    let win_dir = std::env::var("SystemRoot").unwrap_or_else(|_| r"C:\Windows".to_string());

    let mut json_files = Vec::new();
    let scenes = cfg_path.join("basic").join("scenes");
    if let Ok(rd) = fs::read_dir(scenes) {
        for e in rd.flatten() {
            let p = e.path();
            if p.extension()
                .and_then(|ex| ex.to_str())
                .is_some_and(|ex| ex.eq_ignore_ascii_case("json"))
            {
                json_files.push(p);
            }
        }
    }
    let plugin_cfg = cfg_path.join("plugin_config");
    if plugin_cfg.is_dir() {
        for e in WalkDir::new(plugin_cfg).into_iter().flatten() {
            if e.file_type().is_file()
                && e.path()
                    .extension()
                    .and_then(|ex| ex.to_str())
                    .is_some_and(|ex| ex.eq_ignore_ascii_case("json"))
            {
                json_files.push(e.into_path());
            }
        }
    }

    for jf in json_files {
        if let Ok(text) = fs::read_to_string(&jf) {
            let clean = text.trim_start_matches('\u{FEFF}');
            if let Ok(val) = serde_json::from_str::<serde_json::Value>(clean) {
                walk_obs_json(
                    &val,
                    "",
                    false,
                    obs_config_dir,
                    &install_dir,
                    &win_dir,
                    &mut collected,
                );
            }
        }
    }

    let mut list: Vec<ObsAssetEntry> = collected.into_values().collect();
    list.sort_by_key(|a| a.original_path.to_lowercase());
    list
}

pub fn collect_obs_third_party_plugins(obs_config_dir: &str) -> Vec<String> {
    let mut plugins: HashSet<String> = HashSet::new();
    if let Ok(pd) = known_folders::program_data_dir() {
        let pd_plugins = pd.join("obs-studio").join("plugins");
        if let Ok(rd) = fs::read_dir(pd_plugins) {
            for e in rd.flatten() {
                if e.path().is_dir() {
                    let name = e.file_name().to_string_lossy().to_string();
                    if !name.is_empty() && !is_obs_builtin(&name) {
                        plugins.insert(name);
                    }
                }
            }
        }
    }
    if !obs_config_dir.is_empty() {
        let pcfg = Path::new(obs_config_dir).join("plugin_config");
        if let Ok(rd) = fs::read_dir(pcfg) {
            for e in rd.flatten() {
                if e.path().is_dir() {
                    let name = e.file_name().to_string_lossy().to_string();
                    if !name.is_empty() && !is_obs_builtin(&name) {
                        plugins.insert(name);
                    }
                }
            }
        }
    }
    if let Some(inst) = get_obs_install_dir_from_registry() {
        let dlls = Path::new(&inst).join("obs-plugins").join("64bit");
        if let Ok(rd) = fs::read_dir(dlls) {
            for e in rd.flatten() {
                let p = e.path();
                if p.extension()
                    .and_then(|ex| ex.to_str())
                    .is_some_and(|ex| ex.eq_ignore_ascii_case("dll"))
                {
                    let fn_name = e.file_name().to_string_lossy().to_string();
                    if !is_obs_builtin(&fn_name) {
                        if let Some(stem) = p.file_stem().and_then(|s| s.to_str()) {
                            plugins.insert(stem.to_string());
                        }
                    }
                }
            }
        }
    }

    let mut sorted: Vec<String> = plugins.into_iter().collect();
    sorted.sort_by_key(|a| a.to_lowercase());
    sorted
}

pub fn backup_obs_assets(
    item: &BackupItem,
    target_dir: &Path,
    cfg: &AppConfig,
    lang: Language,
    files_copied: &mut i32,
    item_bytes: &mut i64,
) {
    let obs_dirs = get_obs_config_dirs(&item.paths);
    if obs_dirs.is_empty() {
        return;
    }

    let mut all_assets: HashMap<String, ObsAssetEntry> = HashMap::new();
    let mut all_plugins: HashSet<String> = HashSet::new();
    for dir in &obs_dirs {
        for asset in collect_obs_referenced_assets(dir) {
            all_assets
                .entry(asset.original_path.to_lowercase())
                .or_insert(asset);
        }
        for pl in collect_obs_third_party_plugins(dir) {
            all_plugins.insert(pl);
        }
    }

    let assets_root = target_dir.join("_obs_assets");
    let mut saved = Vec::new();

    for asset in all_assets.into_values() {
        if is_path_excluded(&asset.original_path, cfg) {
            continue;
        }
        let dest_path = assets_root.join(&asset.rel_backup_path);
        let orig = Path::new(&asset.original_path);
        if asset.is_dir {
            if orig.is_dir() {
                *item_bytes += copy_directory_smart(orig, &dest_path, files_copied, Some(cfg));
                saved.push(asset);
            }
        } else if orig.is_file() {
            if let Ok(meta) = orig.metadata() {
                if copy_file_shared_with_retry(orig, &dest_path, 3).is_ok() {
                    *files_copied += 1;
                }
                *item_bytes += meta.len() as i64;
                saved.push(asset);
            }
        }
    }

    let mut plugin_list: Vec<String> = all_plugins.into_iter().collect();
    plugin_list.sort_by_key(|a| a.to_lowercase());

    let map_data = ObsAssetsMap {
        source_user_profile: known_folders::user_profile_dir()
            .map(|p| p.to_string_lossy().to_string())
            .unwrap_or_default(),
        assets: saved,
        third_party_plugins: plugin_list.clone(),
    };
    if let Ok(json) = serde_json::to_string_pretty(&map_data) {
        let _ = fs::write(target_dir.join("_obs_assets_map.json"), json.as_bytes());
    }

    if !plugin_list.is_empty() {
        let mut lines = Vec::new();
        if lang == Language::En {
            lines.push("OBS Studio — Detected Third-Party Plugins".to_string());
            lines.push("============================================================".to_string());
            lines.push("After reinstalling Windows and OBS Studio, reinstall these plugins:".to_string());
        } else {
            lines.push("OBS Studio — Обнаруженные сторонние плагины".to_string());
            lines.push("============================================================".to_string());
            lines.push("После переустановки Windows и OBS Studio установите заново следующие плагины:".to_string());
        }
        lines.push(String::new());
        for pl in plugin_list {
            lines.push(format!("  - {pl}"));
        }
        let _ = fs::write(target_dir.join("OBS_PLUGINS.txt"), lines.join("\r\n"));
    }
}

pub fn restore_obs_assets(
    item: &BackupItem,
    backup_dir: &Path,
    cfg: &AppConfig,
    resolve_fn: impl Fn(&str, &AppConfig, &str) -> Option<String>,
) {
    let map_path = backup_dir.join("_obs_assets_map.json");
    let Ok(raw) = fs::read_to_string(map_path) else {
        return;
    };
    let Ok(map_data) = serde_json::from_str::<ObsAssetsMap>(raw.trim_start_matches('\u{FEFF}'))
    else {
        return;
    };

    let cur_prof = known_folders::user_profile_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let prof_changed = !map_data.source_user_profile.is_empty()
        && !cur_prof.is_empty()
        && !map_data
            .source_user_profile
            .eq_ignore_ascii_case(&cur_prof);

    let assets_root = backup_dir.join("_obs_assets");
    for entry in &map_data.assets {
        if entry.rel_backup_path.is_empty() {
            continue;
        }
        let src_path = assets_root.join(&entry.rel_backup_path);
        let initial_dest = if !entry.portable_path.is_empty()
            && (prof_changed || entry.portable_path.contains('%'))
        {
            expand_portable_path(&entry.portable_path)
        } else {
            entry.original_path.clone()
        };
        let Some(dest_path) = resolve_fn(&initial_dest, cfg, &item.name) else {
            continue;
        };
        let dest = Path::new(&dest_path);
        if entry.is_dir {
            if src_path.is_dir() {
                let mut dummy = 0;
                copy_directory_smart(&src_path, dest, &mut dummy, None);
            }
        } else if src_path.is_file() {
            let _ = copy_file_shared_with_retry(&src_path, dest, 3);
        }
    }

    if prof_changed {
        let old_slash = map_data.source_user_profile.replace('\\', "/");
        let new_slash = cur_prof.replace('\\', "/");
        let old_esc = map_data.source_user_profile.replace('\\', "\\\\");
        let new_esc = cur_prof.replace('\\', "\\\\");

        for raw_path in &item.paths {
            let Some(cfg_dir) = resolve_fn(raw_path, cfg, &item.name) else {
                continue;
            };
            let p = Path::new(&cfg_dir);
            if !p.is_dir() {
                continue;
            }
            for sub in [p.join("basic").join("scenes"), p.join("plugin_config")] {
                if !sub.is_dir() {
                    continue;
                }
                for e in WalkDir::new(sub).into_iter().flatten() {
                    if !e.file_type().is_file()
                        || !e
                            .path()
                            .extension()
                            .and_then(|x| x.to_str())
                            .is_some_and(|x| x.eq_ignore_ascii_case("json"))
                    {
                        continue;
                    }
                    if let Ok(content) = fs::read_to_string(e.path()) {
                        let mut upd = replace_case_insensitive(&content, &old_slash, &new_slash);
                        upd = replace_case_insensitive(&upd, &old_esc, &new_esc);
                        upd = replace_case_insensitive(
                            &upd,
                            &map_data.source_user_profile,
                            &cur_prof,
                        );
                        if upd != content {
                            let _ = fs::write(e.path(), upd);
                        }
                    }
                }
            }
        }
    }
}

// =========================================================================
// Chromium & Gecko Browsers Profile (Bookmarks Netscape HTML & Extensions)
// =========================================================================

fn html_escape(s: &str) -> String {
    s.replace('&', "&amp;")
        .replace('<', "&lt;")
        .replace('>', "&gt;")
        .replace('"', "&quot;")
}

/// Converts a Chrome timestamp (microseconds since 1601-01-01) to Unix seconds.
fn chrome_ts_to_unix(raw: &str) -> String {
    if let Ok(us) = raw.trim().parse::<u64>() {
        const EPOCH_DIFF_SECS: u64 = 11_644_473_600;
        let secs = us / 1_000_000;
        if secs > EPOCH_DIFF_SECS {
            return (secs - EPOCH_DIFF_SECS).to_string();
        }
    }
    "0".to_string()
}

fn write_bookmark_node(node: &serde_json::Value, out: &mut String, indent: usize) {
    let pad = "    ".repeat(indent);
    let node_type = node.get("type").and_then(|v| v.as_str()).unwrap_or("");
    let name = html_escape(node.get("name").and_then(|v| v.as_str()).unwrap_or(""));
    let add_date = node
        .get("date_added")
        .and_then(|v| v.as_str())
        .map(chrome_ts_to_unix)
        .unwrap_or_else(|| "0".to_string());

    if node_type == "url" {
        let url = html_escape(node.get("url").and_then(|v| v.as_str()).unwrap_or(""));
        out.push_str(&format!(
            "{pad}<DT><A HREF=\"{url}\" ADD_DATE=\"{add_date}\">{name}</A>\n"
        ));
    } else if node_type == "folder" || node.get("children").is_some() {
        out.push_str(&format!(
            "{pad}<DT><H3 ADD_DATE=\"{add_date}\">{name}</H3>\n{pad}<DL><p>\n"
        ));
        if let Some(children) = node.get("children").and_then(|v| v.as_array()) {
            for ch in children {
                write_bookmark_node(ch, out, indent + 1);
            }
        }
        out.push_str(&format!("{pad}</DL><p>\n"));
    }
}

/// Exports Chromium JSON `Bookmarks` into standard Netscape `bookmarks.html`.
pub fn export_chromium_bookmarks_to_netscape_html(
    bookmarks_json_path: &Path,
    dest_html: &Path,
) -> bool {
    let Ok(raw) = fs::read_to_string(bookmarks_json_path) else {
        return false;
    };
    let Ok(root_val) = serde_json::from_str::<serde_json::Value>(raw.trim_start_matches('\u{FEFF}'))
    else {
        return false;
    };
    let Some(roots) = root_val.get("roots").and_then(|v| v.as_object()) else {
        return false;
    };

    let mut out = String::from(
        "<!DOCTYPE NETSCAPE-Bookmark-file-1>\n\
         <!-- This is an automatically generated file.\n\
         It will be read and overwritten.\n\
         DO NOT EDIT! -->\n\
         <META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">\n\
         <TITLE>Bookmarks</TITLE>\n\
         <H1>Bookmarks</H1>\n\
         <DL><p>\n",
    );

    for key in ["bookmark_bar", "other", "synced"] {
        if let Some(section) = roots.get(key) {
            write_bookmark_node(section, &mut out, 1);
        }
    }
    out.push_str("</DL><p>\n");

    fs::write(dest_html, out.as_bytes()).is_ok()
}

#[derive(Debug, Clone)]
pub struct BrowserExtensionEntry {
    pub id: String,
    pub name: String,
    pub version: String,
    pub store_url: String,
}

fn read_extension_name_from_manifest(ext_version_dir: &Path) -> (String, String) {
    let manifest_p = ext_version_dir.join("manifest.json");
    let Ok(raw) = fs::read_to_string(manifest_p) else {
        return (String::new(), String::new());
    };
    let Ok(val) = serde_json::from_str::<serde_json::Value>(raw.trim_start_matches('\u{FEFF}'))
    else {
        return (String::new(), String::new());
    };
    let mut name = val
        .get("name")
        .and_then(|v| v.as_str())
        .unwrap_or("")
        .to_string();
    let version = val
        .get("version")
        .and_then(|v| v.as_str())
        .unwrap_or("")
        .to_string();

    if let Some(msg_key) = name.strip_prefix("__MSG_").and_then(|s| s.strip_suffix("__")) {
        for loc in ["ru", "en", "en_US"] {
            let loc_p = ext_version_dir
                .join("_locales")
                .join(loc)
                .join("messages.json");
            if let Ok(lraw) = fs::read_to_string(loc_p) {
                if let Ok(lval) =
                    serde_json::from_str::<serde_json::Value>(lraw.trim_start_matches('\u{FEFF}'))
                {
                    if let Some(obj) = lval.as_object() {
                        for (k, v) in obj {
                            if k.eq_ignore_ascii_case(msg_key) {
                                if let Some(m) = v.get("message").and_then(|x| x.as_str()) {
                                    if !m.trim().is_empty() {
                                        name = m.trim().to_string();
                                        return (name, version);
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }
    (name, version)
}

/// Scans Chromium `Extensions` folders under a profile dir and writes `EXTENSIONS.txt` and `EXTENSIONS.html`
/// (pure file export, zero registry injection).
pub fn export_chromium_extensions(user_data_dir: &Path, target_dir: &Path) -> usize {
    let mut found: Vec<BrowserExtensionEntry> = Vec::new();
    let mut seen_ids: HashSet<String> = HashSet::new();

    for entry in WalkDir::new(user_data_dir)
        .max_depth(3)
        .follow_links(false)
        .into_iter()
        .flatten()
    {
        if !entry.file_type().is_dir()
            || !entry
                .file_name()
                .to_string_lossy()
                .eq_ignore_ascii_case("Extensions")
        {
            continue;
        }
        let Ok(exts) = fs::read_dir(entry.path()) else {
            continue;
        };
        for ext_dir in exts.flatten() {
            if !ext_dir.path().is_dir() {
                continue;
            }
            let ext_id = ext_dir.file_name().to_string_lossy().to_string();
            if ext_id.len() != 32 || !seen_ids.insert(ext_id.to_lowercase()) {
                continue;
            }
            let mut best_ver_dir: Option<PathBuf> = None;
            if let Ok(vers) = fs::read_dir(ext_dir.path()) {
                for v in vers.flatten() {
                    if v.path().is_dir() && v.path().join("manifest.json").is_file() {
                        best_ver_dir = Some(v.path());
                    }
                }
            }
            let (name, version) = best_ver_dir
                .as_deref()
                .map(read_extension_name_from_manifest)
                .unwrap_or_default();
            let display_name = if name.is_empty() {
                ext_id.clone()
            } else {
                name
            };
            let store_url = format!("https://chromewebstore.google.com/detail/{ext_id}");
            found.push(BrowserExtensionEntry {
                id: ext_id,
                name: display_name,
                version,
                store_url,
            });
        }
    }

    if found.is_empty() {
        return 0;
    }

    found.sort_by_key(|a| a.name.to_lowercase());

    let mut txt = String::from("ClearCore — Installed Browser Extensions\r\n========================================\r\n\r\n");
    let mut html = String::from(
        "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Browser Extensions</title>\
         <style>body{font-family:Segoe UI,sans-serif;background:#0F1117;color:#F1F5F9;padding:24px}\
         a{color:#818CF8}li{margin:8px 0}</style></head><body><h2>Browser Extensions</h2><ul>\n",
    );

    for ext in &found {
        txt.push_str(&format!(
            "- {} (v{}) [{}]\r\n  {}\r\n",
            ext.name, ext.version, ext.id, ext.store_url
        ));
        html.push_str(&format!(
            "<li><a href=\"{}\" target=\"_blank\">{}</a> <small>v{} ({})</small></li>\n",
            html_escape(&ext.store_url),
            html_escape(&ext.name),
            html_escape(&ext.version),
            html_escape(&ext.id)
        ));
    }
    html.push_str("</ul></body></html>\n");

    let _ = fs::write(target_dir.join("EXTENSIONS.txt"), txt.as_bytes());
    let _ = fs::write(target_dir.join("EXTENSIONS.html"), html.as_bytes());
    found.len()
}

/// Runs browser exports (Netscape `bookmarks.html` + `EXTENSIONS.html` / `EXTENSIONS.txt`) when a Chromium profile is backed up.
pub fn backup_browser_artifacts(item: &BackupItem, target_dir: &Path) {
    for raw in &item.paths {
        let exp = expand_portable_path(raw);
        let root = Path::new(&exp);
        if !root.is_dir() {
            continue;
        }
        // Check direct Bookmarks or `<Profile>\Bookmarks`
        let direct_bm = root.join("Bookmarks");
        let default_bm = root.join("Default").join("Bookmarks");
        if direct_bm.is_file() {
            let _ = export_chromium_bookmarks_to_netscape_html(
                &direct_bm,
                &target_dir.join("bookmarks.html"),
            );
        } else if default_bm.is_file() {
            let _ = export_chromium_bookmarks_to_netscape_html(
                &default_bm,
                &target_dir.join("bookmarks.html"),
            );
        }
        export_chromium_extensions(root, target_dir);
    }
}

/// Detects running Chromium / Gecko browser executables before restoring browser profiles.
pub fn running_browser_processes_for_item(item: &BackupItem) -> Vec<String> {
    let mut candidates: Vec<&'static str> = Vec::new();
    let joined = format!(
        "{} {}",
        item.name.to_ascii_lowercase(),
        item.paths.join(" ").to_ascii_lowercase()
    );
    if joined.contains("chrome") {
        candidates.push("chrome.exe");
    }
    if joined.contains("edge") {
        candidates.push("msedge.exe");
    }
    if joined.contains("brave") {
        candidates.push("brave.exe");
    }
    if joined.contains("opera") {
        candidates.push("opera.exe");
    }
    if joined.contains("vivaldi") {
        candidates.push("vivaldi.exe");
    }
    if joined.contains("yandex") {
        candidates.push("browser.exe");
    }
    if joined.contains("firefox") || joined.contains("gecko") || joined.contains("zen") || joined.contains("librewolf") {
        candidates.push("firefox.exe");
        candidates.push("librewolf.exe");
        candidates.push("zen.exe");
    }
    find_running_processes(&candidates).unwrap_or_default()
}

pub fn resolve_target_path_simple(
    raw_path: &str,
    cfg: &AppConfig,
    _item_name: &str,
) -> Option<String> {
    if raw_path.trim().is_empty() {
        return None;
    }
    let exp = expand_portable_path(raw_path);
    let remapped = remap_legacy_cross_pc_path(&exp);
    Some(apply_redirects(&remapped, cfg, true))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn chromium_bookmarks_and_extensions_export_cleanly() {
        let tmp = std::env::temp_dir().join(format!("clearcore_browser_{}", uuid::Uuid::new_v4()));
        let prof = tmp.join("User Data").join("Default");
        let ext_dir = prof.join("Extensions").join("cjpalhdlnbpafiamejdnhcphjbkeiagm").join("1.60.0");
        let out_dir = tmp.join("BackupOut");
        fs::create_dir_all(&ext_dir).expect("mkdir ext");
        fs::create_dir_all(&out_dir).expect("mkdir out");

        let bookmarks_json = r#"{
            "roots": {
                "bookmark_bar": {
                    "type": "folder",
                    "name": "Панель закладок",
                    "date_added": "13350000000000000",
                    "children": [
                        {
                            "type": "url",
                            "name": "ClearCore & <GitHub>",
                            "url": "https://github.com/CClearHub/ClearCore",
                            "date_added": "13350000000000000"
                        }
                    ]
                }
            }
        }"#;
        fs::write(prof.join("Bookmarks"), bookmarks_json).expect("write bookmarks");

        let ext_manifest = r#"{"name": "uBlock Origin", "version": "1.60.0"}"#;
        fs::write(ext_dir.join("manifest.json"), ext_manifest).expect("write manifest");

        let bm_html = out_dir.join("bookmarks.html");
        assert!(export_chromium_bookmarks_to_netscape_html(
            &prof.join("Bookmarks"),
            &bm_html
        ));
        let html_content = fs::read_to_string(&bm_html).expect("read bookmarks.html");
        assert!(html_content.contains("<!DOCTYPE NETSCAPE-Bookmark-file-1>"));
        assert!(html_content.contains("ClearCore &amp; &lt;GitHub&gt;"));
        assert!(html_content.contains("https://github.com/CClearHub/ClearCore"));

        let count = export_chromium_extensions(&tmp.join("User Data"), &out_dir);
        assert_eq!(count, 1);
        let ext_txt = fs::read_to_string(out_dir.join("EXTENSIONS.txt")).expect("read EXTENSIONS.txt");
        let ext_html = fs::read_to_string(out_dir.join("EXTENSIONS.html")).expect("read EXTENSIONS.html");
        assert!(ext_txt.contains("uBlock Origin (v1.60.0)"));
        assert!(ext_html.contains("chromewebstore.google.com/detail/cjpalhdlnbpafiamejdnhcphjbkeiagm"));

        let _ = fs::remove_dir_all(&tmp);
    }
}
