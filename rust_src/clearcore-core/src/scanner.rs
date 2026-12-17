use std::collections::{HashMap, HashSet};
use std::fs;
use std::io::{BufRead, BufReader};
use std::path::{Path, PathBuf};
use std::sync::Mutex;
use std::time::Duration;

use chrono::Local;
use clearcore_win::known_folders;
use clearcore_win::registry::{normalize_registry_key, registry_key_exists};
use rayon::prelude::*;
use reqwest::blocking::Client;
use walkdir::WalkDir;

use crate::config::{append_log_line, save_config_to_path};
use crate::error::{CoreError, CoreResult};
use crate::filters::{
    is_engine_or_runtime_dir, is_junk_subfolder, is_path_excluded, is_registry_excluded,
    wildcard_match,
};
use crate::i18n::Language;
use crate::models::{AppConfig, DetectedGame, DEFAULT_MANIFEST_URL};
use crate::paths::{
    convert_to_portable_path, expand_portable_path, replace_case_insensitive, sanitize_file_name,
};
use crate::steam_stores::{
    get_all_steam_userdata_dirs, get_steam_install_path, parse_steam_library_folders,
};

#[derive(Debug, Default)]
struct ManifestGameEntry {
    name: String,
    raw_files: Vec<String>,
    raw_registry: Vec<String>,
    install_dirs: Vec<String>,
    cloud_stores: Vec<String>,
}

pub fn get_manifest_file_path(app_dir: &Path) -> PathBuf {
    let roaming = known_folders::roaming_appdata_dir().unwrap_or_else(|_| app_dir.to_path_buf());
    let clearcore_dir = roaming.join("ClearCore");
    let _ = fs::create_dir_all(&clearcore_dir);
    let target = clearcore_dir.join("manifest.yaml");

    if !target.exists() {
        let fallbacks = [
            app_dir.join("data").join("manifest.yaml"),
            roaming.join("Backuper").join("scanner").join("manifest.yaml"),
        ];
        for fb in fallbacks {
            if fb.exists() && fs::copy(&fb, &target).is_ok() {
                break;
            }
        }
    }
    target
}

pub fn is_valid_manifest_file(path: &Path) -> Result<(), String> {
    if !path.exists() {
        return Err("file not found".to_string());
    }
    let meta = fs::metadata(path).map_err(|e| e.to_string())?;
    if meta.len() < 1024 {
        return Err(format!("file too small ({} bytes)", meta.len()));
    }
    let file = fs::File::open(path).map_err(|e| e.to_string())?;
    let mut reader = BufReader::new(file);
    let mut head = String::new();
    for _ in 0..80 {
        let mut line = String::new();
        if reader.read_line(&mut line).unwrap_or(0) == 0 {
            break;
        }
        head.push_str(&line);
        if head.len() >= 4096 {
            break;
        }
    }
    let lower = head.to_ascii_lowercase();
    if lower.contains("<html") || lower.contains("<!doctype") {
        return Err("HTML error page received instead of YAML manifest".to_string());
    }
    if !lower.contains("files:")
        && !lower.contains("registry:")
        && !lower.contains("steam:")
        && !lower.contains("installdir:")
    {
        return Err("YAML manifest markers missing".to_string());
    }
    Ok(())
}

pub fn update_manifest(
    cfg: &mut AppConfig,
    app_dir: &Path,
    log_path: &Path,
    lang: Language,
) -> CoreResult<()> {
    let target = get_manifest_file_path(app_dir);
    let temp = PathBuf::from(format!("{}.tmp", target.to_string_lossy()));

    let download_url = if cfg.manifest_url.trim().is_empty() {
        DEFAULT_MANIFEST_URL.to_string()
    } else {
        cfg.manifest_url.trim().to_string()
    };
    let lower_url = download_url.to_ascii_lowercase();
    if !lower_url.starts_with("http://") && !lower_url.starts_with("https://") {
        return Err(CoreError::InvalidInput(format!(
            "Invalid manifest URL scheme: {download_url}"
        )));
    }

    let _ = fs::remove_file(&temp);

    let client = Client::builder()
        .timeout(Duration::from_secs(30))
        .user_agent("ClearCore/2.0")
        .build()
        .map_err(|e| CoreError::InvalidInput(format!("HTTP client build error: {e}")))?;

    let result = (|| -> CoreResult<()> {
        let resp = client
            .get(&download_url)
            .send()
            .and_then(|r| r.error_for_status())
            .map_err(|e| {
                CoreError::InvalidInput(format!(
                    "{}: {e}",
                    if lang == Language::En {
                        "Failed to download manifest"
                    } else {
                        "Не удалось скачать манифест"
                    }
                ))
            })?;

        let bytes = resp.bytes().map_err(|e| {
            CoreError::InvalidInput(format!("Failed reading manifest body: {e}"))
        })?;
        fs::write(&temp, &bytes).map_err(|e| CoreError::Io {
            context: format!("write temp manifest {}", temp.display()),
            source: e,
        })?;

        if let Err(reason) = is_valid_manifest_file(&temp) {
            return Err(CoreError::InvalidInput(format!(
                "Manifest validation failed: {reason}"
            )));
        }

        if target.exists() {
            let _ = fs::remove_file(&target);
        }
        fs::rename(&temp, &target).map_err(|e| CoreError::Io {
            context: format!("move manifest to {}", target.display()),
            source: e,
        })?;

        let now = Local::now().format("%Y-%m-%d %H:%M:%S").to_string();
        cfg.manifest_last_checked = now.clone();
        cfg.manifest_last_updated = now;
        save_config_to_path(cfg, &app_dir.join("config.json"))?;
        let _ = append_log_line(
            log_path,
            &format!("База манифеста успешно обновлена: {}", target.display()),
        );
        Ok(())
    })();

    let _ = fs::remove_file(&temp);
    if result.is_err() {
        cfg.manifest_last_checked = Local::now().format("%Y-%m-%d %H:%M:%S").to_string();
        let _ = save_config_to_path(cfg, &app_dir.join("config.json"));
    }
    result
}

/// Streams `manifest.yaml` top-level game titles to check if any candidate name is a known game.
pub fn is_known_manifest_game(app_dir: &Path, candidates: &[&str]) -> Option<String> {
    let cand_set: HashSet<String> = candidates
        .iter()
        .map(|s| s.trim().to_lowercase())
        .filter(|s| s.chars().count() >= 3)
        .collect();
    if cand_set.is_empty() {
        return None;
    }

    let manifest_path = get_manifest_file_path(app_dir);
    if !manifest_path.is_file() {
        return None;
    }
    let file = fs::File::open(&manifest_path).ok()?;
    let reader = BufReader::with_capacity(64 * 1024, file);
    for line_res in reader.lines() {
        let Ok(line) = line_res else {
            continue;
        };
        if line.is_empty() || line.starts_with(' ') || line.starts_with('\t') || line.starts_with('#') {
            continue;
        }
        let trimmed = line.trim_end();
        if let Some(raw_title) = trimmed.strip_suffix(':') {
            let unquoted = raw_title
                .trim()
                .trim_matches(|c| c == '\'' || c == '"');
            if !unquoted.is_empty() && cand_set.contains(&unquoted.to_lowercase()) {
                return Some(unquoted.to_string());
            }
        }
    }
    None
}

pub fn load_manifest_cloud_stores_map(app_dir: &Path) -> HashMap<String, Vec<String>> {
    let mut map = HashMap::new();
    let manifest_path = get_manifest_file_path(app_dir);
    let Ok(file) = fs::File::open(manifest_path) else {
        return map;
    };

    let reader = BufReader::new(file);
    let mut cur_game: Option<String> = None;
    let mut cur_section: Option<String> = None;
    let mut cur_stores: Vec<String> = Vec::new();

    for line_res in reader.lines() {
        let Ok(line) = line_res else {
            continue;
        };
        if line.is_empty() || line.starts_with('#') {
            continue;
        }
        if !line.starts_with(' ') && line.ends_with(':') {
            if let Some(ref g) = cur_game {
                if !g.is_empty() && !cur_stores.is_empty() {
                    map.insert(g.to_lowercase(), cur_stores.clone());
                }
            }
            cur_game = Some(
                line[..line.len() - 1]
                    .trim_matches(|c| c == '"' || c == '\'' || c == ' ')
                    .to_string(),
            );
            cur_section = None;
            cur_stores.clear();
            continue;
        }

        let trimmed = line.trim();
        if trimmed == "cloud:" {
            cur_section = Some("cloud".to_string());
            continue;
        }
        if line.starts_with("  ") && !line.starts_with("    ") && trimmed.ends_with(':') {
            cur_section = Some(trimmed[..trimmed.len() - 1].to_string());
            continue;
        }
        if cur_section.as_deref() == Some("cloud") {
            if let Some((sk, sv)) = trimmed.split_once(':') {
                let key = sk.trim().to_ascii_lowercase();
                let val = sv.trim().to_ascii_lowercase();
                if val == "true"
                    && matches!(key.as_str(), "steam" | "epic" | "gog" | "origin" | "uplay")
                    && !cur_stores.contains(&key)
                {
                    cur_stores.push(key);
                }
            }
        }
    }

    if let Some(g) = cur_game {
        if !g.is_empty() && !cur_stores.is_empty() {
            map.insert(g.to_lowercase(), cur_stores);
        }
    }
    map
}

fn parse_manifest_entries(manifest_path: &Path) -> CoreResult<Vec<ManifestGameEntry>> {
    let file = fs::File::open(manifest_path).map_err(|e| CoreError::Io {
        context: format!("open manifest {}", manifest_path.display()),
        source: e,
    })?;
    let reader = BufReader::new(file);
    let mut entries = Vec::new();
    let mut cur: Option<ManifestGameEntry> = None;
    let mut current_section: Option<String> = None;

    for line_res in reader.lines() {
        let Ok(line) = line_res else {
            continue;
        };
        if line.is_empty() || line.starts_with('#') {
            continue;
        }
        if !line.starts_with(' ') && line.ends_with(':') {
            if let Some(prev) = cur.take() {
                if !prev.name.is_empty() {
                    entries.push(prev);
                }
            }
            let name = line[..line.len() - 1]
                .trim_matches(|c| c == '"' || c == '\'' || c == ' ')
                .to_string();
            cur = Some(ManifestGameEntry {
                name,
                ..Default::default()
            });
            current_section = None;
            continue;
        }

        let Some(ref mut entry) = cur else {
            continue;
        };
        let trimmed = line.trim();
        if matches!(
            trimmed,
            "files:" | "registry:" | "installDir:" | "cloud:" | "steam:"
        ) {
            current_section = Some(trimmed[..trimmed.len() - 1].to_string());
            continue;
        }
        if line.starts_with("  ") && !line.starts_with("    ") && trimmed.ends_with(':') {
            current_section = Some(trimmed[..trimmed.len() - 1].to_string());
            continue;
        }

        match current_section.as_deref() {
            Some("cloud") => {
                if let Some((sk, sv)) = trimmed.split_once(':') {
                    let key = sk.trim().to_ascii_lowercase();
                    let val = sv.trim().to_ascii_lowercase();
                    if val == "true"
                        && matches!(key.as_str(), "steam" | "epic" | "gog" | "origin" | "uplay")
                        && !entry.cloud_stores.contains(&key)
                    {
                        entry.cloud_stores.push(key);
                    }
                }
            }
            Some("installDir") if trimmed.ends_with(':') => {
                let idir = trimmed[..trimmed.len() - 1]
                    .trim_matches(|c| c == '"' || c == '\'' || c == ' ')
                    .to_string();
                if !idir.is_empty()
                    && !idir.starts_with('<')
                    && !idir.contains(':')
                    && !entry
                        .install_dirs
                        .iter()
                        .any(|x| x.eq_ignore_ascii_case(&idir))
                {
                    entry.install_dirs.push(idir);
                }
            }
            Some("files") if trimmed.ends_with(':') => {
                let raw_path = trimmed[..trimmed.len() - 1]
                    .trim_matches(|c| c == '"' || c == '\'' || c == ' ')
                    .to_string();
                if !raw_path.is_empty() {
                    entry.raw_files.push(raw_path);
                }
            }
            Some("registry") if trimmed.ends_with(':') => {
                let raw_key = trimmed[..trimmed.len() - 1]
                    .trim_matches(|c| c == '"' || c == '\'' || c == ' ')
                    .to_string();
                if !raw_key.is_empty() {
                    entry.raw_registry.push(raw_key);
                }
            }
            _ => {}
        }
    }

    if let Some(last) = cur {
        if !last.name.is_empty() {
            entries.push(last);
        }
    }
    Ok(entries)
}

fn check_and_add_resolved_path(candidate: &str, out: &mut Vec<String>) {
    if candidate.is_empty() {
        return;
    }
    if candidate.contains('*') || candidate.contains('?') {
        let p = Path::new(candidate);
        let Some(parent) = p.parent() else {
            return;
        };
        let Some(pattern) = p.file_name().and_then(|n| n.to_str()) else {
            return;
        };
        if parent.exists() {
            if let Ok(entries) = fs::read_dir(parent) {
                for entry in entries.flatten() {
                    let name = entry.file_name().to_string_lossy().to_string();
                    if wildcard_match(&name, pattern) {
                        let s = entry.path().to_string_lossy().to_string();
                        if !out.iter().any(|x| x.eq_ignore_ascii_case(&s)) {
                            out.push(s);
                        }
                    }
                }
            }
        }
    } else if Path::new(candidate).exists()
        && !out.iter().any(|x| x.eq_ignore_ascii_case(candidate))
    {
        out.push(candidate.to_string());
    }
}

pub fn collapse_paths(file_paths: &[String]) -> Vec<String> {
    if file_paths.is_empty() {
        return Vec::new();
    }

    let mut groups: HashMap<String, (String, Vec<String>)> = HashMap::new();
    for f in file_paths {
        if f.is_empty() {
            continue;
        }
        let Some(parent) = Path::new(f).parent() else {
            continue;
        };
        let dir = parent.to_string_lossy().to_string();
        if dir.is_empty() {
            continue;
        }
        let key = dir.to_lowercase();
        groups
            .entry(key)
            .or_insert_with(|| (dir, Vec::new()))
            .1
            .push(f.clone());
    }

    let mut result: Vec<String> = Vec::new();
    for (_k, (dir, files_in_grp)) in groups {
        let dir_path = Path::new(&dir);
        let mut is_game_root = false;
        if dir_path.exists() {
            if dir_path.join("steam_emu.ini").exists()
                || dir_path.join("steam_api.dll").exists()
                || dir_path.join("steam_api64.dll").exists()
            {
                is_game_root = true;
            } else if let Ok(rd) = fs::read_dir(dir_path) {
                if rd.flatten().any(|e| {
                    e.path()
                        .extension()
                        .and_then(|ex| ex.to_str())
                        .is_some_and(|ex| ex.eq_ignore_ascii_case("exe"))
                }) {
                    is_game_root = true;
                }
            }
        }

        if is_game_root {
            result.extend(files_in_grp);
            continue;
        }

        let lower_dir = dir.to_lowercase();
        if let Some(ridx) = lower_dir.find(r"\remote\") {
            result.push(dir[..ridx + 7].to_string());
            continue;
        }
        if lower_dir.ends_with(r"\remote") {
            result.push(dir);
            continue;
        }

        if files_in_grp.len() <= 2 && dir_path.exists() {
            if let Ok(rd) = fs::read_dir(dir_path) {
                let total_files = rd
                    .flatten()
                    .filter(|e| e.path().is_file())
                    .count();
                if total_files > files_in_grp.len() {
                    result.extend(files_in_grp);
                    continue;
                }
            }
        }

        result.push(dir);
    }

    result.sort_by_key(|x| x.len());
    let mut final_collapsed: Vec<String> = Vec::new();
    for p in result {
        let covered = final_collapsed.iter().any(|existing| {
            Path::new(existing).is_dir()
                && (p.eq_ignore_ascii_case(existing)
                    || p.to_lowercase()
                        .starts_with(&(existing.trim_end_matches('\\').to_lowercase() + "\\")))
        });
        if !covered
            && !final_collapsed
                .iter()
                .any(|x| x.eq_ignore_ascii_case(&p))
        {
            final_collapsed.push(p);
        }
    }
    final_collapsed
}

pub fn calculate_game_size(paths: &[String], cfg: &AppConfig) -> (i64, i32) {
    let mut total_bytes: i64 = 0;
    let mut file_count: i32 = 0;
    let mut seen: HashSet<String> = HashSet::new();

    for raw in paths {
        let p = Path::new(raw);
        if p.is_file() {
            if is_path_excluded(raw, cfg) {
                continue;
            }
            let key = raw.to_lowercase();
            if seen.insert(key) {
                if let Ok(meta) = p.metadata() {
                    total_bytes += meta.len() as i64;
                    file_count += 1;
                }
            }
        } else if p.is_dir() {
            for entry in WalkDir::new(p)
                .follow_links(false)
                .into_iter()
                .filter_entry(|e| {
                    if e.depth() == 0 {
                        return true;
                    }
                    if e.file_type().is_dir() {
                        let dn = e.file_name().to_string_lossy();
                        return !is_junk_subfolder(&dn) && !is_engine_or_runtime_dir(&dn);
                    }
                    true
                })
                .flatten()
            {
                if !entry.file_type().is_file() {
                    continue;
                }
                let ep_str = entry.path().to_string_lossy().to_string();
                if is_path_excluded(&ep_str, cfg) {
                    continue;
                }
                if seen.insert(ep_str.to_lowercase()) {
                    if let Ok(meta) = entry.metadata() {
                        total_bytes += meta.len() as i64;
                        file_count += 1;
                    }
                }
            }
        }
    }
    (total_bytes, file_count)
}

fn make_safe_game_id(name: &str) -> String {
    sanitize_file_name(name)
        .to_lowercase()
        .replace([' ', ':', '-'], "_")
}

fn is_already_added(cfg: &AppConfig, game_name: &str, safe_id: &str, portable_paths: &[String]) -> bool {
    cfg.items.iter().any(|it| {
        it.name.eq_ignore_ascii_case(game_name)
            || it.id.eq_ignore_ascii_case(safe_id)
            || (!it.paths.is_empty()
                && !portable_paths.is_empty()
                && it
                    .paths
                    .iter()
                    .any(|ip| portable_paths.iter().any(|pp| ip.eq_ignore_ascii_case(pp))))
    })
}

fn discover_standard_game_folders(
    found: &mut HashMap<String, DetectedGame>,
    cfg: &AppConfig,
    docs: &str,
) {
    let mut scan_roots = Vec::new();
    if let Ok(sg) = known_folders::saved_games_dir() {
        scan_roots.push(sg);
    }
    if !docs.is_empty() {
        scan_roots.push(Path::new(docs).join("My Games"));
    }

    for root in scan_roots {
        if !root.exists() {
            continue;
        }
        let Ok(entries) = fs::read_dir(&root) else {
            continue;
        };
        for entry in entries.flatten() {
            let path = entry.path();
            if !path.is_dir() {
                continue;
            }
            let g_name = entry.file_name().to_string_lossy().to_string();
            if g_name.is_empty()
                || is_junk_subfolder(&g_name)
                || is_engine_or_runtime_dir(&g_name)
                || found.contains_key(&g_name.to_lowercase())
            {
                continue;
            }
            let raw_s = path.to_string_lossy().to_string();
            if is_path_excluded(&raw_s, cfg) {
                continue;
            }
            let (total_bytes, file_count) = calculate_game_size(std::slice::from_ref(&raw_s), cfg);
            if file_count == 0 {
                continue;
            }
            let portable = convert_to_portable_path(&raw_s);
            let safe_id = make_safe_game_id(&g_name);
            let already = is_already_added(cfg, &g_name, &safe_id, std::slice::from_ref(&portable));
            found.insert(
                g_name.to_lowercase(),
                DetectedGame {
                    id: safe_id,
                    name: g_name,
                    total_bytes,
                    file_count,
                    paths: vec![portable],
                    registry_keys: Vec::new(),
                    cloud_stores: Vec::new(),
                    already_added: already,
                    is_selected: !already,
                },
            );
        }
    }
}

pub fn scan_games(cfg: &AppConfig, app_dir: &Path) -> Vec<DetectedGame> {
    let home = known_folders::user_profile_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let docs = known_folders::documents_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let saved_games = known_folders::saved_games_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let app_data = known_folders::roaming_appdata_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let local_app_data = known_folders::local_appdata_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let local_app_low = known_folders::local_appdata_low_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let prog_data = known_folders::program_data_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let public_dir = known_folders::public_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let user_name = std::env::var("USERNAME").unwrap_or_default();

    let steam_path = get_steam_install_path();
    let mut game_install_bases: Vec<String> = Vec::new();
    let mut add_base = |dir: PathBuf| {
        if dir.exists() {
            let s = dir.to_string_lossy().trim_end_matches('\\').to_string();
            if !s.is_empty()
                && !game_install_bases
                    .iter()
                    .any(|b| b.eq_ignore_ascii_case(&s))
            {
                game_install_bases.push(s);
            }
        }
    };

    if let Some(ref sp) = steam_path {
        add_base(Path::new(sp).join("steamapps").join("common"));
        for lib in parse_steam_library_folders(sp) {
            add_base(Path::new(&lib).join("steamapps").join("common"));
        }
    }

    for r in &cfg.roots {
        if r.path.trim().is_empty() {
            continue;
        }
        let rp = expand_portable_path(r.path.trim())
            .replace('/', "\\")
            .trim_end_matches('\\')
            .to_string();
        let rp_path = Path::new(&rp);
        if !rp_path.exists() {
            continue;
        }
        if r.store.eq_ignore_ascii_case("steam") {
            add_base(rp_path.join("steamapps").join("common"));
            add_base(rp_path.to_path_buf());
        } else {
            add_base(rp_path.to_path_buf());
            add_base(rp_path.join("Games"));
        }
    }

    let steam_userdata_dirs = get_all_steam_userdata_dirs(steam_path.as_deref(), cfg);
    let mut found_map: HashMap<String, DetectedGame> = HashMap::new();
    let manifest_path = get_manifest_file_path(app_dir);

    if manifest_path.exists() {
        if let Ok(entries) = parse_manifest_entries(&manifest_path) {
            let cpus = std::thread::available_parallelism()
                .map(|n| n.get())
                .unwrap_or(2);
            let max_threads = if cfg.override_max_threads {
                (cpus / 2).clamp(1, 2)
            } else {
                cpus.max(1)
            };

            let shared_found = Mutex::new(HashMap::<String, DetectedGame>::new());
            if let Ok(pool) = rayon::ThreadPoolBuilder::new().num_threads(max_threads).build() {
                pool.install(|| {
                    entries.par_iter().for_each(|entry| {
                        if !entry.cloud_stores.is_empty()
                            && ((cfg.cloud_exclude_steam
                                && entry.cloud_stores.iter().any(|s| s == "steam"))
                                || (cfg.cloud_exclude_epic
                                    && entry.cloud_stores.iter().any(|s| s == "epic"))
                                || (cfg.cloud_exclude_gog
                                    && entry.cloud_stores.iter().any(|s| s == "gog"))
                                || (cfg.cloud_exclude_origin
                                    && entry.cloud_stores.iter().any(|s| s == "origin"))
                                || (cfg.cloud_exclude_uplay
                                    && entry.cloud_stores.iter().any(|s| s == "uplay")))
                        {
                            return;
                        }

                        let mut raw_detected: Vec<String> = Vec::new();
                        for tpl in &entry.raw_files {
                            let mut raw = tpl.clone();
                            raw = raw.replace("<osUserName>", &user_name);
                            raw = raw.replace("<winDocuments>", &docs);
                            raw = raw.replace("<winSavedGames>", &saved_games);
                            raw = raw.replace("<winAppData>", &app_data);
                            raw = raw.replace("<winLocalAppData>", &local_app_data);
                            raw = raw.replace("<winLocalAppDataLow>", &local_app_low);
                            raw = raw.replace("<winProgramData>", &prog_data);
                            raw = raw.replace("<winPublic>", &public_dir);
                            raw = raw
                                .replace("<home>/Saved Games", &saved_games)
                                .replace("<home>\\Saved Games", &saved_games)
                                .replace("<home>/AppData/LocalLow", &local_app_low)
                                .replace("<home>\\AppData\\LocalLow", &local_app_low)
                                .replace("<home>", &home);
                            raw = raw.replace('/', "\\");

                            if raw.contains("<base>") {
                                let mut dirs = entry.install_dirs.clone();
                                if !dirs.iter().any(|d| d.eq_ignore_ascii_case(&entry.name)) {
                                    dirs.push(entry.name.clone());
                                }
                                for base in &game_install_bases {
                                    for idir in &dirs {
                                        let game_root = Path::new(base).join(idir);
                                        if game_root.exists() {
                                            let resolved =
                                                raw.replace("<base>", &game_root.to_string_lossy());
                                            check_and_add_resolved_path(
                                                &resolved,
                                                &mut raw_detected,
                                            );
                                        }
                                    }
                                }
                            } else if let Some(idx) = raw.to_ascii_lowercase().find("<storeuserid>") {
                                let prefix_tpl = raw[..idx].trim_end_matches('\\');
                                let suffix = raw[idx + "<storeUserId>".len()..].trim_start_matches('\\');
                                let mut prefixes: Vec<String> = Vec::new();
                                if prefix_tpl
                                    .to_ascii_lowercase()
                                    .contains(r"<root>\userdata")
                                {
                                    for ud in &steam_userdata_dirs {
                                        let pfx = replace_case_insensitive(
                                            prefix_tpl,
                                            r"<root>\userdata",
                                            ud,
                                        );
                                        if !prefixes.iter().any(|x| x.eq_ignore_ascii_case(&pfx)) {
                                            prefixes.push(pfx);
                                        }
                                    }
                                } else if let Some(ref sp) = steam_path {
                                    prefixes.push(prefix_tpl.replace("<root>", sp));
                                }

                                for prefix in prefixes {
                                    let pfx_path = Path::new(&prefix);
                                    if !pfx_path.exists() {
                                        continue;
                                    }
                                    if let Ok(rd) = fs::read_dir(pfx_path) {
                                        for sub in rd.flatten() {
                                            let b = sub.file_name().to_string_lossy().to_string();
                                            if b == "0" || b.eq_ignore_ascii_case("anonymous") {
                                                continue;
                                            }
                                            let resolved = if suffix.is_empty() {
                                                sub.path().to_string_lossy().to_string()
                                            } else {
                                                sub.path().join(suffix).to_string_lossy().to_string()
                                            };
                                            check_and_add_resolved_path(
                                                &resolved,
                                                &mut raw_detected,
                                            );
                                        }
                                    }
                                }
                            } else if !raw.contains('<') && !raw.contains('>') {
                                check_and_add_resolved_path(&raw, &mut raw_detected);
                            }
                        }

                        let mut valid_files: Vec<String> = Vec::new();
                        for f in &raw_detected {
                            if !is_path_excluded(f, cfg)
                                && !valid_files.iter().any(|x| x.eq_ignore_ascii_case(f))
                            {
                                valid_files.push(f.clone());
                            }
                        }

                        let mut valid_reg: Vec<String> = Vec::new();
                        for raw_k in &entry.raw_registry {
                            let norm = normalize_registry_key(raw_k);
                            if !is_registry_excluded(&norm, cfg)
                                && registry_key_exists(&norm)
                                && !valid_reg.iter().any(|x| x.eq_ignore_ascii_case(&norm))
                            {
                                valid_reg.push(norm);
                            }
                        }

                        if valid_files.is_empty() && valid_reg.is_empty() {
                            return;
                        }

                        let collapsed = collapse_paths(&valid_files);
                        let mut portable_paths: Vec<String> = Vec::new();
                        for p in collapsed {
                            let port = convert_to_portable_path(&p);
                            if !portable_paths
                                .iter()
                                .any(|x| x.eq_ignore_ascii_case(&port))
                            {
                                portable_paths.push(port);
                            }
                        }

                        let (total_bytes, file_count) = calculate_game_size(&valid_files, cfg);
                        if file_count == 0 && valid_reg.is_empty() {
                            return;
                        }

                        let safe_id = make_safe_game_id(&entry.name);
                        let already = is_already_added(cfg, &entry.name, &safe_id, &portable_paths);
                        let dg = DetectedGame {
                            id: safe_id,
                            name: entry.name.clone(),
                            total_bytes,
                            file_count,
                            paths: portable_paths,
                            registry_keys: valid_reg,
                            cloud_stores: entry.cloud_stores.clone(),
                            already_added: already,
                            is_selected: !already,
                        };
                        if let Ok(mut guard) = shared_found.lock() {
                            guard.insert(entry.name.to_lowercase(), dg);
                        }
                    });
                });
            }

            if let Ok(map) = shared_found.into_inner() {
                found_map = map;
            }
        }
    }

    discover_standard_game_folders(&mut found_map, cfg, &docs);

    let mut games: Vec<DetectedGame> = found_map.into_values().collect();
    games.sort_by(|a, b| {
        a.already_added
            .cmp(&b.already_added)
            .then_with(|| a.name.to_lowercase().cmp(&b.name.to_lowercase()))
    });
    games
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn is_valid_manifest_file_validates_size_html_and_markers() {
        let dir = std::env::temp_dir().join(format!(
            "clearcore_manifest_test_{}",
            std::process::id()
        ));
        let _ = fs::create_dir_all(&dir);

        let missing = dir.join("missing.yaml");
        assert!(is_valid_manifest_file(&missing).is_err());

        let small = dir.join("small.yaml");
        let _ = fs::write(&small, b"DemoGame:\n  files:\n    a: {}\n");
        assert!(is_valid_manifest_file(&small).is_err());

        let html = dir.join("error.html");
        let mut html_body = String::from("<!DOCTYPE html><html><body>404 Not Found");
        html_body.push_str(&" ".repeat(1200));
        let _ = fs::write(&html, html_body.as_bytes());
        assert!(is_valid_manifest_file(&html).is_err());

        let valid = dir.join("valid.yaml");
        let mut yaml_body = String::from("DemoGame:\n  files:\n    \"<winDocuments>/Demo\": {}\n");
        yaml_body.push_str(&"# padding\n".repeat(120));
        let _ = fs::write(&valid, yaml_body.as_bytes());
        assert!(is_valid_manifest_file(&valid).is_ok());

        let _ = fs::remove_dir_all(&dir);
    }
}
