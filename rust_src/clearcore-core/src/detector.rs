use std::collections::{HashSet, VecDeque};
use std::fs;
use std::path::{Path, PathBuf};
use std::time::{Duration, SystemTime};

use clearcore_win::known_folders;
use clearcore_win::registry::{list_subkeys, normalize_registry_key, registry_key_exists, HKeyRoot};
use clearcore_win::shortcut_pe::{read_pe_version_info, resolve_shortcut};
use regex::Regex;

use crate::filters::{
    detect_game_engine, detect_unity_app_info, dir_has_real_files, find_unity_streaming_save_dirs,
    is_engine_or_runtime_dir, is_engine_relative_path, is_junk_subfolder,
};
use crate::i18n::Language;
use crate::models::{AppConfig, ProgramDetectionResult};
use crate::paths::{convert_to_portable_path, expand_portable_path, has_path_prefix};
use crate::profiles::{collect_obs_referenced_assets, collect_obs_third_party_plugins, get_obs_config_dirs};

fn normalize_alpha_num(input: &str) -> String {
    input
        .chars()
        .filter(|c| c.is_alphanumeric())
        .flat_map(|c| c.to_lowercase())
        .collect()
}

fn is_ignored_engine_or_config_file(file_name: &str) -> bool {
    if file_name.is_empty() {
        return true;
    }
    let fn_low = file_name.to_ascii_lowercase();
    matches!(
        fn_low.as_str(),
        "vk_swiftshader_icd.json"
            | "package.json"
            | "package-lock.json"
            | "tsconfig.json"
            | "manifest.json"
            | "dxil.json"
            | "d3dcompiler.json"
            | "version.json"
            | "installer.exe"
            | "update.exe"
    ) || fn_low.starts_with("vulkan")
        || fn_low.starts_with("swiftshader")
        || fn_low.starts_with("chrome")
        || fn_low.starts_with("devtools")
        || fn_low.contains("license")
        || fn_low.contains("log")
        || fn_low.ends_with(".bak")
        || fn_low.ends_with("setup.exe")
        || fn_low.ends_with("updater.exe")
}

fn is_valid_portable_config_file(file_name: &str) -> bool {
    if file_name.is_empty() || is_ignored_engine_or_config_file(file_name) {
        return false;
    }
    let fn_low = file_name.to_ascii_lowercase();
    let p = Path::new(&fn_low);
    let name_only = p.file_stem().and_then(|s| s.to_str()).unwrap_or("");
    let ext = p
        .extension()
        .and_then(|e| e.to_str())
        .map(|e| format!(".{e}"))
        .unwrap_or_default();

    if matches!(
        name_only,
        "config"
            | "settings"
            | "options"
            | "preferences"
            | "user"
            | "portable"
            | "profiles"
            | "session"
            | "account"
            | "userdata"
            | "wincmd"
            | "keymap"
            | "custom"
    ) {
        return true;
    }

    if matches!(ext.as_str(), ".ini" | ".cfg" | ".conf" | ".yaml" | ".yml") {
        return !name_only.starts_with("engine")
            && !name_only.starts_with("system")
            && !name_only.starts_with("default")
            && !name_only.starts_with("base")
            && !name_only.contains("driver")
            && !name_only.contains("vulkan")
            && !name_only.contains("swiftshader");
    }
    false
}

fn is_ignored_auto_detect_folder(dir_name: &str, full_path: &Path) -> bool {
    if dir_name.is_empty() {
        return true;
    }
    let lower = dir_name.to_ascii_lowercase();
    if lower.contains("updater")
        || lower.contains("installer")
        || lower.contains("setup")
        || lower.ends_with("-update")
        || lower.ends_with("_update")
        || lower == "updates"
        || lower.contains("crashpad")
        || lower.contains("crashreport")
        || lower.contains("telemetry")
        || lower.contains("error_reports")
        || lower.contains("dumps")
        || matches!(
            lower.as_str(),
            "cache"
                | "caches"
                | "code cache"
                | "gpucache"
                | "dawncache"
                | "shadercache"
                | "shader-cache"
                | "ebwebview"
                | "blob_storage"
                | "temp"
                | "tmp"
                | "downloads"
                | "packages"
                | "logs"
        )
    {
        return true;
    }

    if !full_path.is_dir() {
        return false;
    }
    let Ok(rd) = fs::read_dir(full_path) else {
        return false;
    };
    let mut files = Vec::new();
    let mut subdirs = Vec::new();
    for entry in rd.flatten() {
        let p = entry.path();
        if p.is_dir() {
            subdirs.push(p);
        } else {
            files.push(p);
        }
    }
    if files.is_empty() && subdirs.is_empty() {
        return true;
    }

    if subdirs.is_empty()
        && !files.is_empty()
        && files.iter().all(|f| {
            let ex = f
                .extension()
                .and_then(|e| e.to_str())
                .unwrap_or("")
                .to_ascii_lowercase();
            matches!(ex.as_str(), "exe" | "msi" | "nupkg")
        })
    {
        return true;
    }

    let full_lower = full_path.to_string_lossy().replace('/', "\\").to_ascii_lowercase();
    if full_lower.contains(r"\appdata\local\programs\")
        || subdirs.iter().any(|sd| {
            let sn = sd
                .file_name()
                .and_then(|n| n.to_str())
                .unwrap_or("")
                .to_ascii_lowercase();
            sn.starts_with("app-") || sn == "packages"
        })
        || files.iter().any(|f| {
            f.file_name()
                .and_then(|n| n.to_str())
                .is_some_and(|n| n.eq_ignore_ascii_case("update.exe"))
        })
    {
        return true;
    }

    let has_config = files.iter().any(|f| {
        let ex = f
            .extension()
            .and_then(|e| e.to_str())
            .unwrap_or("")
            .to_ascii_lowercase();
        let fn_low = f
            .file_name()
            .and_then(|n| n.to_str())
            .unwrap_or("")
            .to_ascii_lowercase();
        matches!(
            ex.as_str(),
            "json" | "yaml" | "yml" | "ini" | "xml" | "db" | "sqlite" | "cfg" | "conf"
        ) && fn_low != ".cookies"
            && !fn_low.contains("log")
            && !fn_low.starts_with("cache")
    });

    !has_config
        && !subdirs.is_empty()
        && subdirs.iter().all(|sd| {
            let sdn = sd
                .file_name()
                .and_then(|n| n.to_str())
                .unwrap_or("")
                .to_ascii_lowercase();
            matches!(
                sdn.as_str(),
                "ebwebview"
                    | "cache"
                    | "code cache"
                    | "gpucache"
                    | "dawncache"
                    | "shadercache"
                    | "shader-cache"
                    | "blob_storage"
            )
        })
}

fn score_portable_subfolder(
    folder_path: &Path,
    exe_write_utc: Option<SystemTime>,
    has_portable_marker: bool,
    is_named_data_folder: bool,
) -> i32 {
    let mut config_count = 0i32;
    let mut direct_config_count = 0i32;
    let mut bin_count = 0i32;
    let mut giant_asset_bytes: u64 = 0;
    let mut scanned = 0usize;

    let mut newer_than_exe = match (
        fs::metadata(folder_path).and_then(|m| m.modified()).ok(),
        exe_write_utc,
    ) {
        (Some(dm), Some(em)) => dm > em + Duration::from_secs(300),
        _ => false,
    };

    let mut dirs_to_scan = vec![folder_path.to_path_buf()];
    if let Ok(rd) = fs::read_dir(folder_path) {
        for sub in rd.flatten() {
            if dirs_to_scan.len() >= 12 {
                break;
            }
            if sub.path().is_dir() {
                let sn = sub.file_name().to_string_lossy().to_string();
                if !is_junk_subfolder(&sn)
                    && !is_engine_or_runtime_dir(&sn)
                    && !is_engine_relative_path(&sub.path())
                {
                    dirs_to_scan.push(sub.path());
                }
            }
        }
    }

    for dir in dirs_to_scan {
        let Ok(rd) = fs::read_dir(&dir) else {
            continue;
        };
        for entry in rd.flatten() {
            if !entry.path().is_file() {
                continue;
            }
            scanned += 1;
            if scanned > 200 {
                break;
            }
            let p = entry.path();
            let name = entry.file_name().to_string_lossy().to_ascii_lowercase();
            let ext = p
                .extension()
                .and_then(|e| e.to_str())
                .map(|e| format!(".{}", e.to_ascii_lowercase()))
                .unwrap_or_default();

            if let Ok(meta) = entry.metadata() {
                let flen = meta.len();
                if flen > 150 * 1024 * 1024 {
                    return -100;
                }
                if matches!(
                    ext.as_str(),
                    ".assets" | ".resource" | ".pak" | ".pck" | ".bundle" | ".dll" | ".exe"
                ) {
                    giant_asset_bytes = giant_asset_bytes.saturating_add(flen);
                    if giant_asset_bytes > 250 * 1024 * 1024 {
                        return -100;
                    }
                }
            }

            if matches!(
                ext.as_str(),
                ".dll" | ".exe" | ".pyd" | ".so" | ".sys" | ".ocx"
            ) {
                bin_count += 1;
                continue;
            }

            if matches!(
                ext.as_str(),
                ".ini"
                    | ".json"
                    | ".xml"
                    | ".yaml"
                    | ".yml"
                    | ".toml"
                    | ".cfg"
                    | ".conf"
                    | ".db"
                    | ".sqlite"
                    | ".sqlite3"
                    | ".dat"
                    | ".plist"
                    | ".prefs"
                    | ".sav"
                    | ".state"
                    | ".m3u"
                    | ".m3u8"
            ) {
                if matches!(name.as_str(), "package.json" | "manifest.json" | "tsconfig.json")
                    || name.ends_with(".deps.json")
                    || name.ends_with(".runtimeconfig.json")
                {
                    continue;
                }
                config_count += 1;
                if dir == folder_path {
                    direct_config_count += 1;
                }
                if !newer_than_exe {
                    if let (Ok(meta), Some(em)) = (entry.metadata(), exe_write_utc) {
                        if let Ok(fm) = meta.modified() {
                            if fm > em + Duration::from_secs(300) {
                                newer_than_exe = true;
                            }
                        }
                    }
                }
            }
        }
        if scanned > 200 {
            break;
        }
    }

    if !is_named_data_folder && direct_config_count == 0 {
        return 0;
    }

    let mut score = 0;
    if config_count >= 1 {
        score += 25;
    }
    if config_count >= 3 {
        score += 15;
    }
    if newer_than_exe {
        score += 30;
    }
    if has_portable_marker && config_count > 0 && bin_count == 0 {
        score += 25;
    }
    if bin_count > 0 && config_count == 0 {
        score -= 100;
    } else if bin_count > config_count * 3 && bin_count > 5 {
        score -= 40;
    }
    score
}

fn is_generic_company_term(term: &str) -> bool {
    matches!(
        term.trim().to_ascii_lowercase().as_str(),
        "" | "microsoft"
            | "microsoft corporation"
            | "windows"
            | "google"
            | "adobe"
            | "oracle"
            | "intel"
            | "amd"
            | "nvidia"
            | "valve"
            | "valve corporation"
    )
}

fn normalize_comparable_path(p: &str) -> String {
    expand_portable_path(p)
        .replace('/', "\\")
        .trim_end_matches('\\')
        .to_string()
}

fn add_unique_path(paths: &mut Vec<String>, candidate: &str) {
    if candidate.trim().is_empty() {
        return;
    }
    let norm_cand = normalize_comparable_path(candidate);
    if norm_cand.is_empty() {
        return;
    }
    let cand_lower = norm_cand.to_lowercase();
    for existing in paths.iter() {
        let ex_lower = normalize_comparable_path(existing).to_lowercase();
        if ex_lower == cand_lower || ex_lower.starts_with(&(cand_lower.clone() + "\\")) {
            return;
        }
    }
    paths.push(candidate.to_string());
}

pub fn prune_redundant_parent_paths(paths: &mut Vec<String>) {
    let norms: Vec<String> = paths
        .iter()
        .map(|p| {
            expand_portable_path(p)
                .replace('/', "\\")
                .trim_end_matches('\\')
                .to_string()
        })
        .collect();
    let mut keep = Vec::with_capacity(paths.len());
    for (i, n_i) in norms.iter().enumerate() {
        let has_child = norms.iter().enumerate().any(|(j, n_j)| {
            i != j && !n_j.eq_ignore_ascii_case(n_i) && has_path_prefix(n_j, n_i)
        });
        if !has_child {
            keep.push(paths[i].clone());
        }
    }
    *paths = keep;
}

pub fn prune_redundant_parent_registry_keys(keys: &mut Vec<String>) {
    let norms: Vec<String> = keys
        .iter()
        .map(|k| normalize_registry_key(k).trim_end_matches('\\').to_lowercase())
        .collect();
    let mut keep = Vec::with_capacity(keys.len());
    for (i, n_i) in norms.iter().enumerate() {
        let sub_prefix = format!("{n_i}\\");
        let has_child = norms
            .iter()
            .enumerate()
            .any(|(j, n_j)| i != j && n_j.starts_with(&sub_prefix));
        if !has_child {
            keep.push(keys[i].clone());
        }
    }
    *keys = keep;
}

fn add_unique_reg_key(keys: &mut Vec<String>, candidate: &str) {
    if candidate.trim().is_empty() {
        return;
    }
    let norm = normalize_registry_key(candidate);
    if !norm.is_empty() && !keys.iter().any(|x| x.eq_ignore_ascii_case(&norm)) {
        keys.push(norm);
    }
}

fn extract_paths_from_arguments(arguments: &str) -> Vec<String> {
    let mut found = Vec::new();
    if arguments.trim().is_empty() {
        return found;
    }
    let Ok(re) = Regex::new(
        r#"(?i)(?:--user-data-dir|--data-dir|--profile-dir|--config|-config)\s*=\s*"([^"]+)"|(?:--user-data-dir|--data-dir|--profile-dir|--config|-config)\s+"([^"]+)"|(?:--user-data-dir|--data-dir|--profile-dir|--config|-config)(?:=|\s+)([^\s"]+)"#,
    ) else {
        return found;
    };
    for cap in re.captures_iter(arguments) {
        for idx in 1..=3 {
            if let Some(m) = cap.get(idx) {
                let exp = normalize_comparable_path(m.as_str().trim());
                if !exp.is_empty() && Path::new(&exp).exists() {
                    found.push(exp);
                }
                break;
            }
        }
    }
    found
}

fn parse_bootstrapper_configs(exe_dir: &Path, result: &mut ProgramDetectionResult) {
    if !exe_dir.is_dir() {
        return;
    }
    let Ok(rd) = fs::read_dir(exe_dir) else {
        return;
    };
    let path_regexes: Vec<Regex> = [
        "InstanceDir",
        "DataPath",
        "AppDataPath",
        "ConfigDir",
        "ConfigPath",
        "UserDataDir",
    ]
    .iter()
    .filter_map(|pk| {
        let pat = format!(
            r#"(?im)(?:^|[\r\n,])\s*(?:"{pk}"\s*:\s*"([^"]+)"|{pk}\s*=\s*([^\r\n;"]+)|<{pk}>([^<]+)</{pk}>)"#
        );
        Regex::new(&pat).ok()
    })
    .collect();
    let Ok(re_reg) = Regex::new(
        r#"(?im)(?:^|[\r\n,])\s*(?:"RegistryKey"\s*:\s*"([^"]+)"|RegistryKey\s*=\s*([^\r\n;"]+)|<RegistryKey>([^<]+)</RegistryKey>)"#,
    ) else {
        return;
    };

    for entry in rd.flatten() {
        let path = entry.path();
        if !path.is_file() {
            continue;
        }
        let ext = path
            .extension()
            .and_then(|e| e.to_str())
            .map(|e| format!(".{}", e.to_ascii_lowercase()))
            .unwrap_or_default();
        if !matches!(ext.as_str(), ".ini" | ".cfg" | ".json" | ".xml") {
            continue;
        }
        let file_name = entry.file_name().to_string_lossy().to_string();
        if is_ignored_engine_or_config_file(&file_name) {
            continue;
        }
        if entry.metadata().map(|m| m.len()).unwrap_or(u64::MAX) > 512 * 1024 {
            continue;
        }
        let Ok(content) = fs::read_to_string(&path) else {
            continue;
        };
        if content.trim().is_empty() {
            continue;
        }

        for re in &path_regexes {
            for cap in re.captures_iter(&content) {
                for g in 1..=3 {
                    if let Some(m) = cap.get(g) {
                        let raw_val = m.as_str().trim().replace("\\\\", "\\");
                        if !raw_val.is_empty() {
                            let exp = expand_portable_path(&raw_val);
                            let resolved = if Path::new(&exp).is_absolute() {
                                PathBuf::from(exp)
                            } else {
                                exe_dir.join(exp)
                            };
                            if resolved.exists() {
                                let port =
                                    convert_to_portable_path(&resolved.to_string_lossy());
                                add_unique_path(&mut result.paths, &port);
                            }
                        }
                        break;
                    }
                }
            }
        }

        for cap in re_reg.captures_iter(&content) {
            for g in 1..=3 {
                if let Some(m) = cap.get(g) {
                    let raw_reg = m.as_str().trim().replace("\\\\", "\\");
                    if !raw_reg.is_empty() {
                        add_unique_reg_key(&mut result.registry_keys, &raw_reg);
                    }
                    break;
                }
            }
        }
    }
}

pub fn detect_program_data(exe_or_lnk_path: &str, lang: Language) -> ProgramDetectionResult {
    let mut result = ProgramDetectionResult::default();
    if exe_or_lnk_path.trim().is_empty() {
        return result;
    }

    let is_en = lang == Language::En;
    let shortcut = resolve_shortcut(Path::new(exe_or_lnk_path)).unwrap_or_default();
    let target_path = if shortcut.target_path.is_empty() {
        exe_or_lnk_path.to_string()
    } else {
        shortcut.target_path
    };
    let lnk_args = shortcut.arguments;
    result.exe_path = target_path.clone();

    let target_p = Path::new(&target_path);
    let exe_name = target_p
        .file_stem()
        .and_then(|s| s.to_str())
        .unwrap_or("")
        .to_string();
    let exe_dir = if target_p.is_file() {
        target_p.parent().map(Path::to_path_buf)
    } else {
        None
    };

    let pe = if target_p.is_file() {
        read_pe_version_info(target_p).unwrap_or_default()
    } else {
        Default::default()
    };

    let orig_name = Path::new(pe.original_filename.trim())
        .file_stem()
        .and_then(|s| s.to_str())
        .unwrap_or("")
        .to_string();
    let internal_name = Path::new(pe.internal_name.trim())
        .file_stem()
        .and_then(|s| s.to_str())
        .unwrap_or("")
        .to_string();

    let mut clean_name = if !pe.product_name.is_empty()
        && !pe.product_name.to_ascii_lowercase().ends_with(".exe")
    {
        pe.product_name.clone()
    } else if !pe.file_description.is_empty() {
        pe.file_description.clone()
    } else {
        exe_name.clone()
    };

    let unity_info = exe_dir.as_deref().and_then(detect_unity_app_info);
    let mut unity_company = String::new();
    let mut unity_product = String::new();
    if let Some((u_comp, u_prod, u_data_dir)) = unity_info {
        unity_company = u_comp;
        unity_product = u_prod;
        if (pe.product_name.is_empty() || pe.product_name.to_ascii_lowercase().ends_with(".exe"))
            && !unity_product.is_empty()
        {
            clean_name = unity_product.clone();
        }
        for sd in find_unity_streaming_save_dirs(&u_data_dir) {
            add_unique_path(&mut result.paths, &convert_to_portable_path(&sd.to_string_lossy()));
        }
    }

    result.suggested_name = clean_name.clone();
    result.suggested_type = "App".to_string();
    result.suggested_description = if is_en {
        "Application settings and profiles".to_string()
    } else {
        "Настройки и профили приложения".to_string()
    };

    let exe_low_pre = exe_name.to_ascii_lowercase();
    let prod_low_pre = clean_name.to_ascii_lowercase();
    let is_known_app_or_browser = matches!(
        exe_low_pre.as_str(),
        "chrome"
            | "msedge"
            | "brave"
            | "vivaldi"
            | "opera"
            | "firefox"
            | "waterfox"
            | "librewolf"
            | "zen"
            | "floorp"
            | "browser"
            | "windhawk"
            | "notepad++"
            | "prismlauncher"
            | "telegram"
            | "discord"
    ) || prod_low_pre.contains("obs studio")
        || prod_low_pre.contains("windhawk")
        || prod_low_pre.contains("prism launcher")
        || prod_low_pre.contains("notepad++");

    if !is_known_app_or_browser {
        let engine = exe_dir.as_deref().and_then(detect_game_engine);
        let manifest_match = if engine.is_none() {
            crate::scanner::is_known_manifest_game(
                &crate::config::determine_app_dir(),
                &[&clean_name, &exe_name, &pe.product_name, &unity_product],
            )
        } else {
            None
        };
        if engine.is_some() || manifest_match.is_some() {
            if let Some(m_title) = manifest_match {
                if clean_name.eq_ignore_ascii_case(&exe_name) && !m_title.is_empty() {
                    clean_name = m_title;
                    result.suggested_name = clean_name.clone();
                }
            }
            result.suggested_type = "Game".to_string();
            result.suggested_description = if is_en {
                "Game saves and configuration".to_string()
            } else {
                "Сохранения и настройки игры".to_string()
            };
        }
    }

    for arg_path in extract_paths_from_arguments(&lnk_args) {
        add_unique_path(&mut result.paths, &convert_to_portable_path(&arg_path));
    }

    let app_data = known_folders::roaming_appdata_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let local_app_data = known_folders::local_appdata_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let prog_data = known_folders::program_data_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let user_profile = known_folders::user_profile_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let docs = known_folders::documents_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let saved_games = known_folders::saved_games_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();
    let local_low = known_folders::local_appdata_low_dir()
        .map(|p| p.to_string_lossy().to_string())
        .unwrap_or_default();

    let mut search_terms: HashSet<String> = HashSet::new();
    for t in [
        &exe_name,
        &clean_name,
        &pe.product_name,
        &pe.company_name,
        &unity_company,
        &unity_product,
        &orig_name,
        &internal_name,
    ] {
        if !t.is_empty() {
            search_terms.insert(t.clone());
            let compact: String = t
                .chars()
                .filter(|c| *c != ' ' && *c != '-' && *c != '_')
                .collect();
            if compact.len() >= 3 {
                search_terms.insert(compact);
            }
        }
    }

    let exe_lower = exe_name.to_ascii_lowercase();
    let prod_lower = clean_name.to_ascii_lowercase();
    let is_obs_studio = exe_lower.contains("obs") || prod_lower.contains("obs studio");

    // Level 0: Special known profiles
    if exe_lower == "windhawk" || prod_lower.contains("windhawk") {
        result.suggested_name = "Windhawk".to_string();
        result.suggested_description = if is_en {
            "Windhawk mods (ModsSource), settings and configuration".to_string()
        } else {
            "Моды Windhawk (ModsSource), их параметры и конфигурация".to_string()
        };
        let mut ini_portable = String::from("0");
        let mut ini_appdata = String::new();
        let mut ini_reg = String::new();
        if let Some(ref ed) = exe_dir {
            let wh_ini = ed.join("windhawk.ini");
            if wh_ini.is_file() {
                add_unique_path(&mut result.paths, &wh_ini.to_string_lossy());
                if let Ok(ini_txt) = fs::read_to_string(&wh_ini) {
                    for raw in ini_txt.lines() {
                        let line = raw.trim();
                        if line.is_empty() || line.starts_with(';') || line.starts_with('#') || line.starts_with('[') {
                            continue;
                        }
                        if let Some((k, v)) = line.split_once('=') {
                            let kt = k.trim();
                            let vt = v.trim();
                            if kt.eq_ignore_ascii_case("Portable") {
                                ini_portable = vt.to_string();
                            } else if kt.eq_ignore_ascii_case("AppDataPath") {
                                ini_appdata = vt.to_string();
                            } else if kt.eq_ignore_ascii_case("RegistryKey") {
                                ini_reg = vt.to_string();
                            }
                        }
                    }
                }
            }
            let portable_data = ed.join("Data");
            if ini_portable == "1" || portable_data.is_dir() {
                for sub in [
                    portable_data.join("ModsSource"),
                    portable_data.join("Settings.ini"),
                    portable_data.join("Engine").join("Mods"),
                ] {
                    if sub.exists() {
                        add_unique_path(&mut result.paths, &sub.to_string_lossy());
                    }
                }
            }
        }
        if ini_portable != "1" {
            let raw_data = if !ini_appdata.is_empty() {
                normalize_comparable_path(&ini_appdata)
            } else {
                Path::new(&prog_data).join("Windhawk").to_string_lossy().to_string()
            };
            let base = Path::new(&raw_data);
            let mut any_added = false;
            for sub in [base.join("ModsSource"), base.join("Engine").join("Mods")] {
                if sub.exists() {
                    add_unique_path(
                        &mut result.paths,
                        &convert_to_portable_path(&sub.to_string_lossy()),
                    );
                    any_added = true;
                }
            }
            if !any_added && base.exists() {
                add_unique_path(&mut result.paths, &convert_to_portable_path(&raw_data));
            }
            let reg_use = if ini_reg.is_empty() {
                r"HKEY_LOCAL_MACHINE\SOFTWARE\Windhawk"
            } else {
                &ini_reg
            };
            add_unique_reg_key(&mut result.registry_keys, reg_use);
            let wow_key = r"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Windhawk";
            if registry_key_exists(wow_key) {
                add_unique_reg_key(&mut result.registry_keys, wow_key);
            }
        }
    } else if exe_lower.contains("prismlauncher") || prod_lower.contains("prism launcher") {
        result.suggested_name = "Prism Launcher".to_string();
        result.suggested_description = if is_en {
            "Prism Launcher configs, accounts, icons and modpack instances".to_string()
        } else {
            "Конфигурация, аккаунты, иконки и сборки с мирами Prism Launcher".to_string()
        };
        let mut roots = Vec::new();
        if let Some(ref ed) = exe_dir {
            if ed.join("prismlauncher.cfg").is_file() {
                roots.push(ed.clone());
            }
        }
        roots.push(Path::new(&app_data).join("PrismLauncher"));
        roots.push(
            Path::new(&user_profile)
                .join("scoop")
                .join("persist")
                .join("prismlauncher"),
        );
        for r in roots {
            if !r.is_dir() {
                continue;
            }
            if r.join("prismlauncher.cfg").is_file() {
                add_unique_path(
                    &mut result.paths,
                    &convert_to_portable_path(&r.join("prismlauncher.cfg").to_string_lossy()),
                );
                parse_bootstrapper_configs(&r, &mut result);
            }
            for item in ["accounts.json", "icons", "instances"] {
                let p = r.join(item);
                if p.exists() {
                    add_unique_path(
                        &mut result.paths,
                        &convert_to_portable_path(&p.to_string_lossy()),
                    );
                }
            }
        }
    } else if exe_lower.contains("multimc") || prod_lower.contains("multimc") {
        result.suggested_name = "MultiMC".to_string();
        for r in [
            exe_dir.clone().unwrap_or_default(),
            Path::new(&app_data).join("MultiMC"),
        ] {
            if r.as_os_str().is_empty() || !r.is_dir() {
                continue;
            }
            for item in ["multimc.cfg", "accounts.json", "icons", "instances"] {
                let p = r.join(item);
                if p.exists() {
                    add_unique_path(
                        &mut result.paths,
                        &convert_to_portable_path(&p.to_string_lossy()),
                    );
                }
            }
        }
    } else if exe_lower.contains("modrinth") || prod_lower.contains("modrinth") {
        result.suggested_name = "Modrinth App".to_string();
        for name in ["ModrinthApp", "com.modrinth.theseus"] {
            let p = Path::new(&app_data).join(name);
            if p.exists() {
                add_unique_path(&mut result.paths, &convert_to_portable_path(&p.to_string_lossy()));
            }
        }
    } else if exe_lower.contains("atlauncher") || prod_lower.contains("atlauncher") {
        result.suggested_name = "ATLauncher".to_string();
        for r in [
            exe_dir.clone().unwrap_or_default(),
            Path::new(&app_data).join("ATLauncher"),
        ] {
            if r.as_os_str().is_empty() || !r.is_dir() {
                continue;
            }
            for item in ["configs", "instances"] {
                let p = r.join(item);
                if p.exists() {
                    add_unique_path(
                        &mut result.paths,
                        &convert_to_portable_path(&p.to_string_lossy()),
                    );
                }
            }
        }
    } else if is_obs_studio {
        result.suggested_name = "OBS Studio".to_string();
        result.suggested_description = if is_en {
            "OBS Studio scenes, profiles, plugins config, and referenced media assets".to_string()
        } else {
            "Сцены, профили, настройки плагинов и внешние медиафайлы OBS Studio".to_string()
        };
        let obs_roam = Path::new(&app_data).join("obs-studio");
        if obs_roam.exists() {
            add_unique_path(
                &mut result.paths,
                &convert_to_portable_path(&obs_roam.to_string_lossy()),
            );
        }
        if let Some(ref ed) = exe_dir {
            let ed_low = ed.to_string_lossy().to_ascii_lowercase();
            let obs_root = if ed_low.ends_with(r"\bin\64bit") || ed_low.ends_with(r"\bin\32bit") {
                ed.parent()
                    .and_then(|p| p.parent())
                    .unwrap_or(ed)
                    .to_path_buf()
            } else {
                ed.clone()
            };
            let portable_cfg = obs_root.join("config").join("obs-studio");
            if portable_cfg.is_dir() {
                add_unique_path(
                    &mut result.paths,
                    &convert_to_portable_path(&portable_cfg.to_string_lossy()),
                );
            }
        }
        let pd_plugins = Path::new(&prog_data).join("obs-studio").join("plugins");
        if pd_plugins.is_dir() {
            add_unique_path(
                &mut result.paths,
                &convert_to_portable_path(&pd_plugins.to_string_lossy()),
            );
        }
    } else if matches!(
        exe_lower.as_str(),
        "chrome" | "msedge" | "brave" | "opera" | "vivaldi" | "browser"
    ) {
        let candidates = match exe_lower.as_str() {
            "chrome" => vec![Path::new(&local_app_data).join("Google").join("Chrome").join("User Data")],
            "msedge" => vec![Path::new(&local_app_data).join("Microsoft").join("Edge").join("User Data")],
            "brave" => vec![Path::new(&local_app_data).join("BraveSoftware").join("Brave-Browser").join("User Data")],
            "opera" => vec![Path::new(&app_data).join("Opera Software").join("Opera Stable")],
            "vivaldi" => vec![Path::new(&local_app_data).join("Vivaldi").join("User Data")],
            _ => vec![Path::new(&local_app_data).join("Yandex").join("YandexBrowser").join("User Data")],
        };
        for c in candidates {
            if c.is_dir() {
                add_unique_path(&mut result.paths, &convert_to_portable_path(&c.to_string_lossy()));
            }
        }
    } else if matches!(exe_lower.as_str(), "firefox" | "librewolf" | "zen") {
        let candidates = match exe_lower.as_str() {
            "librewolf" => vec![Path::new(&app_data).join("librewolf").join("Profiles")],
            "zen" => vec![Path::new(&app_data).join("zen").join("Profiles")],
            _ => vec![Path::new(&app_data).join("Mozilla").join("Firefox").join("Profiles")],
        };
        for c in candidates {
            if c.is_dir() {
                add_unique_path(&mut result.paths, &convert_to_portable_path(&c.to_string_lossy()));
            }
        }
    } else if exe_lower.contains("telegram") || exe_lower.contains("ayugram") {
        for p in [
            Path::new(&app_data).join("Telegram Desktop").join("tdata"),
            Path::new(&app_data).join("AyuGram").join("tdata"),
        ] {
            if p.exists() {
                add_unique_path(&mut result.paths, &convert_to_portable_path(&p.to_string_lossy()));
            }
        }
    } else if exe_lower == "code" || prod_lower.contains("visual studio code") {
        let p = Path::new(&app_data).join("Code").join("User");
        if p.exists() {
            add_unique_path(&mut result.paths, &convert_to_portable_path(&p.to_string_lossy()));
        }
    } else if exe_lower.contains("discord") {
        let p = Path::new(&app_data).join("discord");
        if p.exists() {
            add_unique_path(&mut result.paths, &convert_to_portable_path(&p.to_string_lossy()));
        }
        add_unique_reg_key(&mut result.registry_keys, r"HKEY_CURRENT_USER\Software\Discord");
    } else if exe_lower.contains("qbittorrent") {
        for p in [
            Path::new(&app_data).join("qBittorrent"),
            Path::new(&local_app_data).join("qBittorrent"),
        ] {
            if p.exists() {
                add_unique_path(&mut result.paths, &convert_to_portable_path(&p.to_string_lossy()));
            }
        }
        add_unique_reg_key(&mut result.registry_keys, r"HKEY_CURRENT_USER\Software\qBittorrent");
    } else if exe_lower.contains("notepad++") {
        let p = Path::new(&app_data).join("Notepad++");
        if p.exists() {
            add_unique_path(&mut result.paths, &convert_to_portable_path(&p.to_string_lossy()));
        }
        add_unique_reg_key(&mut result.registry_keys, r"HKEY_CURRENT_USER\Software\Notepad++");
    }

    // Level 2: Bootstrapper configs next to .exe
    if let Some(ref ed) = exe_dir {
        parse_bootstrapper_configs(ed, &mut result);
    }

    // Level 3: Portable BFS (depth <= 6, max 120 visited) + Scoop persist
    if let Some(ref ed) = exe_dir {
        let pf64 = known_folders::program_files_dir().unwrap_or_default();
        let pf86 = known_folders::program_files_x86_dir().unwrap_or_default();
        let win_dir = PathBuf::from(std::env::var("SystemRoot").unwrap_or_else(|_| r"C:\Windows".to_string()));
        let in_protected = [pf64, pf86, win_dir]
            .into_iter()
            .filter(|x| !x.as_os_str().is_empty())
            .any(|sys| {
                ed.to_string_lossy()
                    .to_lowercase()
                    .starts_with(&sys.to_string_lossy().to_lowercase())
            });

        if !in_protected && ed.is_dir() {
            let portable_names: HashSet<&'static str> = [
                "data", "appdata", "portabledata", "config", "configs", "configuration", "cfg",
                "settings", "profile", "profiles", "presets", "themes", "skins", "mods",
                "modssource", "scripts", "saves", "save", "savedata", "instances",
                "userdata", "tdata", "user", "state", "storage", "prefs", "preferences",
                "playlists", "db", "database",
            ]
            .into_iter()
            .collect();

            let has_marker = ["portable", "portable.txt", "portable.dat", ".portable"]
                .iter()
                .any(|m| ed.join(m).exists());
            let exe_write = fs::metadata(target_p).and_then(|m| m.modified()).ok();

            let mut queue: VecDeque<(PathBuf, usize)> = VecDeque::new();
            if let Ok(rd) = fs::read_dir(ed) {
                for sub in rd.flatten() {
                    if sub.path().is_dir() {
                        queue.push_back((sub.path(), 1));
                    }
                }
            }

            let mut visited = 0usize;
            while let Some((cur, depth)) = queue.pop_front() {
                if visited >= 120 {
                    break;
                }
                visited += 1;
                let dir_name = cur
                    .file_name()
                    .and_then(|n| n.to_str())
                    .unwrap_or("")
                    .to_string();
                if is_junk_subfolder(&dir_name)
                    || is_engine_or_runtime_dir(&dir_name)
                    || is_engine_relative_path(&cur)
                    || is_ignored_auto_detect_folder(&dir_name, &cur)
                {
                    continue;
                }
                let norm_name = normalize_alpha_num(&dir_name);
                let is_named = portable_names.contains(norm_name.as_str());
                let mut score = if is_named { 50 } else { 0 };
                score += score_portable_subfolder(&cur, exe_write, has_marker, is_named);
                if score >= 45 {
                    add_unique_path(&mut result.paths, &convert_to_portable_path(&cur.to_string_lossy()));
                    continue;
                }
                if depth < 6 {
                    if let Ok(rd) = fs::read_dir(&cur) {
                        for child in rd.flatten() {
                            if child.path().is_dir() {
                                queue.push_back((child.path(), depth + 1));
                            }
                        }
                    }
                }
            }

            if let Ok(rd) = fs::read_dir(ed) {
                for f in rd.flatten() {
                    if !f.path().is_file() {
                        continue;
                    }
                    let fn_str = f.file_name().to_string_lossy().to_string();
                    let ext = f
                        .path()
                        .extension()
                        .and_then(|e| e.to_str())
                        .map(|e| format!(".{}", e.to_ascii_lowercase()))
                        .unwrap_or_default();
                    if matches!(
                        ext.as_str(),
                        ".ini" | ".json" | ".xml" | ".yaml" | ".yml" | ".toml" | ".cfg" | ".conf" | ".db" | ".sqlite"
                    ) && (is_valid_portable_config_file(&fn_str)
                        || matches!(ext.as_str(), ".toml" | ".db" | ".sqlite"))
                    {
                        add_unique_path(&mut result.paths, &f.path().to_string_lossy());
                    }
                }
            }
        }
    }

    let scoop_persist = Path::new(&user_profile).join("scoop").join("persist");
    if let Ok(rd) = fs::read_dir(scoop_persist) {
        for sd in rd.flatten() {
            if !sd.path().is_dir() {
                continue;
            }
            let dir_name = sd.file_name().to_string_lossy().to_string();
            if is_junk_subfolder(&dir_name) {
                continue;
            }
            let dir_low = dir_name.to_lowercase();
            if search_terms
                .iter()
                .any(|t| t.len() >= 3 && dir_low.contains(&t.to_lowercase()))
            {
                add_unique_path(
                    &mut result.paths,
                    &convert_to_portable_path(&sd.path().to_string_lossy()),
                );
            }
        }
    }

    // Level 4: User profiles & ProgramData
    let my_games = if docs.is_empty() {
        String::new()
    } else {
        Path::new(&docs).join("My Games").to_string_lossy().to_string()
    };
    let dot_config = if user_profile.is_empty() {
        String::new()
    } else {
        Path::new(&user_profile).join(".config").to_string_lossy().to_string()
    };
    let mut company_candidates: Vec<&str> = Vec::new();
    for c in [&pe.company_name, &unity_company] {
        let ct = c.trim();
        if !ct.is_empty() && !company_candidates.iter().any(|x| x.eq_ignore_ascii_case(ct)) {
            company_candidates.push(ct);
        }
    }
    let mut product_candidates: Vec<&str> = Vec::new();
    for p in [&clean_name, &exe_name, &pe.product_name, &unity_product] {
        let pt = p.trim();
        if !pt.is_empty() && !product_candidates.iter().any(|x| x.eq_ignore_ascii_case(pt)) {
            product_candidates.push(pt);
        }
    }

    let default_cfg = AppConfig::default();

    for base_str in [
        &app_data,
        &local_app_data,
        &local_low,
        &prog_data,
        &docs,
        &my_games,
        &saved_games,
        &dot_config,
    ] {
        let base_dir = Path::new(base_str);
        if base_str.is_empty() || !base_dir.is_dir() {
            continue;
        }
        let is_pd = base_str.eq_ignore_ascii_case(&prog_data);
        if let Ok(rd) = fs::read_dir(base_dir) {
            for sd in rd.flatten() {
                if !sd.path().is_dir() {
                    continue;
                }
                let dir_name = sd.file_name().to_string_lossy().to_string();
                if is_junk_subfolder(&dir_name)
                    || is_ignored_auto_detect_folder(&dir_name, &sd.path())
                {
                    continue;
                }
                let dir_low = dir_name.to_lowercase();
                let matched = search_terms.iter().any(|term| {
                    if term.len() < 3 || (is_pd && is_generic_company_term(term)) {
                        return false;
                    }
                    dir_low.contains(&term.to_lowercase())
                });
                if matched && dir_has_real_files(&sd.path(), &default_cfg) {
                    add_unique_path(
                        &mut result.paths,
                        &convert_to_portable_path(&sd.path().to_string_lossy()),
                    );
                }
            }
        }
        for c_cand in &company_candidates {
            for p_cand in &product_candidates {
                let nested = base_dir.join(c_cand).join(p_cand);
                if nested.is_dir()
                    && !is_ignored_auto_detect_folder(p_cand, &nested)
                    && dir_has_real_files(&nested, &default_cfg)
                {
                    add_unique_path(
                        &mut result.paths,
                        &convert_to_portable_path(&nested.to_string_lossy()),
                    );
                }
            }
        }
    }

    // Level 5: UWP / MSIX containers
    let packages_root = Path::new(&local_app_data).join("Packages");
    if let Ok(rd) = fs::read_dir(packages_root) {
        for pkg in rd.flatten() {
            if !pkg.path().is_dir() {
                continue;
            }
            let pkg_low = pkg.file_name().to_string_lossy().to_lowercase();
            let matched = search_terms.iter().any(|t| {
                t.len() >= 4
                    && !is_generic_company_term(t)
                    && pkg_low.contains(&t.to_lowercase())
            });
            if !matched {
                continue;
            }
            for sub in ["LocalState", "RoamingState", "Settings"] {
                let sd = pkg.path().join(sub);
                if sd.is_dir() && dir_has_real_files(&sd, &default_cfg) {
                    add_unique_path(
                        &mut result.paths,
                        &convert_to_portable_path(&sd.to_string_lossy()),
                    );
                }
            }
        }
    }

    // Level 6: Registry (HKCU\Software, HKLM\SOFTWARE, HKLM\SOFTWARE\WOW6432Node)
    for c_cand in &company_candidates {
        for p_cand in &product_candidates {
            let full_key = format!(r"HKEY_CURRENT_USER\Software\{c_cand}\{p_cand}");
            if registry_key_exists(&full_key) {
                add_unique_reg_key(&mut result.registry_keys, &full_key);
            }
        }
    }
    for (root, sub_path, is_hklm, prefix) in [
        (HKeyRoot::Hkcu, "Software", false, r"HKEY_CURRENT_USER\Software\"),
        (HKeyRoot::Hklm, "SOFTWARE", true, r"HKEY_LOCAL_MACHINE\SOFTWARE\"),
        (
            HKeyRoot::Hklm,
            r"SOFTWARE\WOW6432Node",
            true,
            r"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\",
        ),
    ] {
        if let Ok(subkeys) = list_subkeys(root, sub_path) {
            for sk in subkeys {
                if is_junk_subfolder(&sk) {
                    continue;
                }
                let sk_low = sk.to_lowercase();
                let matched = search_terms.iter().any(|t| {
                    if t.len() < 3 || (is_hklm && is_generic_company_term(t)) {
                        return false;
                    }
                    sk_low.contains(&t.to_lowercase())
                });
                if matched {
                    add_unique_reg_key(&mut result.registry_keys, &format!("{prefix}{sk}"));
                }
            }
        }
    }

    if let Some(ref ed) = exe_dir {
        let ed_norm = normalize_comparable_path(&ed.to_string_lossy());
        result.paths.retain(|p| {
            let expanded = expand_portable_path(p);
            let p_norm = normalize_comparable_path(&expanded);
            !p_norm.eq_ignore_ascii_case(&ed_norm)
        });
    }

    prune_redundant_parent_paths(&mut result.paths);
    prune_redundant_parent_registry_keys(&mut result.registry_keys);

    if !result.paths.is_empty() || !result.registry_keys.is_empty() {
        result.status_message = if is_en {
            format!(
                "Found: {} settings folder(s) and {} registry key(s) for \"{}\".",
                result.paths.len(),
                result.registry_keys.len(),
                clean_name
            )
        } else {
            format!(
                "Найдено: {} папок настроек и {} веток реестра для «{}».",
                result.paths.len(),
                result.registry_keys.len(),
                clean_name
            )
        };
    } else {
        result.status_message = if is_en {
            format!(
                "Program \"{clean_name}\" detected, but no settings folders were found in standard locations."
            )
        } else {
            format!(
                "Программа «{clean_name}» определена, но папки настроек в стандартных местах не найдены."
            )
        };
    }

    if is_obs_studio {
        let obs_dirs = get_obs_config_dirs(&result.paths);
        let mut obs_assets = HashSet::new();
        let mut obs_plugins = HashSet::new();
        for od in obs_dirs {
            for a in collect_obs_referenced_assets(&od) {
                obs_assets.insert(a.original_path);
            }
            for p in collect_obs_third_party_plugins(&od) {
                obs_plugins.insert(p);
            }
        }
        if !obs_assets.is_empty() || !obs_plugins.is_empty() {
            let extra = if is_en {
                format!(
                    "\nExternal media assets in scenes: {}, third-party plugins: {}.",
                    obs_assets.len(),
                    obs_plugins.len()
                )
            } else {
                format!(
                    "\nВнешних медиафайлов из сцен: {}, сторонних плагинов: {}.",
                    obs_assets.len(),
                    obs_plugins.len()
                )
            };
            result.status_message.push_str(&extra);
        }
    }

    result
}

#[cfg(test)]
mod tests {
    use super::*;

    fn temp_test_dir(tag: &str) -> PathBuf {
        let dir = std::env::temp_dir().join(format!("clearcore_det_{tag}_{}", uuid::Uuid::new_v4()));
        fs::create_dir_all(&dir).expect("mkdir temp");
        dir
    }

    #[test]
    fn unity_game_detects_app_info_streaming_saves_and_excludes_engine_dirs() {
        let root = temp_test_dir("unity");
        let data_dir = root.join("CoolGame_Data");
        let il2cpp = data_dir.join("il2cpp_data");
        let mono = root.join("MonoBleedingEdge");
        let save_files = data_dir.join("StreamingAssets").join("SaveFiles");
        let custom_mode = data_dir.join("StreamingAssets").join("CustomMode");
        fs::create_dir_all(&il2cpp).expect("mkdir il2cpp");
        fs::create_dir_all(&mono).expect("mkdir mono");
        fs::create_dir_all(&save_files).expect("mkdir savefiles");
        fs::create_dir_all(&custom_mode).expect("mkdir custommode");

        let exe = root.join("CoolGame.exe");
        fs::write(&exe, b"MZ").expect("write exe");
        fs::write(root.join("UnityPlayer.dll"), b"DLL").expect("write unityplayer");
        fs::write(data_dir.join("app.info"), b"Acme Studio\nCool Game Title\n").expect("write app.info");
        fs::write(save_files.join("slot1.sav"), b"SAVE").expect("write sav");
        fs::write(custom_mode.join("custom.json"), b"{}").expect("write custom");

        let res = detect_program_data(&exe.to_string_lossy(), Language::En);
        assert_eq!(res.suggested_type, "Game");
        assert_eq!(res.suggested_name, "Cool Game Title");
        assert!(
            res.paths.iter().any(|p| p.to_ascii_lowercase().ends_with(r"streamingassets\savefiles")),
            "StreamingAssets\\SaveFiles should be detected: {:?}",
            res.paths
        );
        assert!(
            res.paths.iter().any(|p| p.to_ascii_lowercase().ends_with(r"streamingassets\custommode")),
            "StreamingAssets\\CustomMode should be detected: {:?}",
            res.paths
        );
        assert!(
            !res.paths.iter().any(|p| p.to_ascii_lowercase().ends_with("coolgame_data")),
            "CoolGame_Data must never be added whole: {:?}",
            res.paths
        );
        assert!(
            !res.paths.iter().any(|p| p.to_ascii_lowercase().contains("monobleedingedge")),
            "MonoBleedingEdge must never be added: {:?}",
            res.paths
        );

        let _ = fs::remove_dir_all(&root);
    }

    #[test]
    fn unreal_game_is_classified_as_game_and_excludes_engine() {
        let root = temp_test_dir("unreal");
        let eng_bin = root.join("Engine").join("Binaries").join("Win64");
        fs::create_dir_all(&eng_bin).expect("mkdir engine");
        let exe = root.join("MyUnrealGame.exe");
        fs::write(&exe, b"MZ").expect("write exe");

        let res = detect_program_data(&exe.to_string_lossy(), Language::Ru);
        assert_eq!(res.suggested_type, "Game");
        assert!(!res.paths.iter().any(|p| p.to_ascii_lowercase().ends_with(r"\engine")));

        let _ = fs::remove_dir_all(&root);
    }

    #[test]
    fn portable_app_browser_and_cyrillic_paths_behave_correctly() {
        let root = temp_test_dir("app_cyrillic");
        let app_dir = root.join("Утилита Тест");
        let logs_dir = app_dir.join("logs");
        let cache_dir = app_dir.join("cache");
        let saves_dir = app_dir.join("saves");
        fs::create_dir_all(&logs_dir).expect("mkdir logs");
        fs::create_dir_all(&cache_dir).expect("mkdir cache");
        fs::create_dir_all(&saves_dir).expect("mkdir saves");

        let exe = app_dir.join("МояУтилита.exe");
        fs::write(&exe, b"MZ").expect("write exe");
        fs::write(app_dir.join("settings.ini"), b"[Main]\nlang=ru\n").expect("write ini");
        fs::write(logs_dir.join("app.log"), b"log").expect("write log");
        fs::write(cache_dir.join("c.bin"), b"cache").expect("write cache");
        fs::write(saves_dir.join("слот1.sav"), b"save").expect("write sav");

        let res = detect_program_data(&exe.to_string_lossy(), Language::Ru);
        assert_eq!(res.suggested_type, "App");
        assert!(res.paths.iter().any(|p| p.ends_with("settings.ini")));
        assert!(res.paths.iter().any(|p| p.to_ascii_lowercase().ends_with("saves")));
        assert!(!res.paths.iter().any(|p| p.to_ascii_lowercase().ends_with("logs")));
        assert!(!res.paths.iter().any(|p| p.to_ascii_lowercase().ends_with("cache")));

        let browser_res = detect_program_data(r"C:\NonExistent\chrome.exe", Language::En);
        assert_eq!(browser_res.suggested_type, "App");

        let _ = fs::remove_dir_all(&root);
    }

    #[test]
    fn prunes_redundant_parent_paths_and_registry_keys() {
        let mut paths = vec![
            r"%LOCALAPPDATALOW%\Studio".to_string(),
            r"%LOCALAPPDATALOW%\Studio\MyGame".to_string(),
            r"D:\Saves\Other".to_string(),
        ];
        prune_redundant_parent_paths(&mut paths);
        assert_eq!(
            paths,
            vec![
                r"%LOCALAPPDATALOW%\Studio\MyGame".to_string(),
                r"D:\Saves\Other".to_string(),
            ]
        );

        let mut regs = vec![
            r"HKEY_CURRENT_USER\Software\Studio".to_string(),
            r"HKCU\Software\Studio\MyGame".to_string(),
            r"HKEY_CURRENT_USER\Software\OtherApp".to_string(),
        ];
        prune_redundant_parent_registry_keys(&mut regs);
        assert_eq!(
            regs,
            vec![
                r"HKCU\Software\Studio\MyGame".to_string(),
                r"HKEY_CURRENT_USER\Software\OtherApp".to_string(),
            ]
        );
    }

    #[test]
    fn dir_has_real_files_rejects_telemetry_only_folder() {
        let root = temp_test_dir("telemetry_only");
        let unity_analytics = root.join("Unity").join("guid-1").join("Insights");
        fs::create_dir_all(&unity_analytics).expect("mkdir insights");
        fs::write(root.join("Player.log"), b"log").expect("write log");
        fs::write(unity_analytics.join("session.json"), b"{}").expect("write insights");

        let cfg = AppConfig::default();
        assert!(!dir_has_real_files(&root, &cfg));

        let _ = fs::remove_dir_all(&root);
    }
}
