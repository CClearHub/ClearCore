use std::fs;
use std::path::{Path, PathBuf};

use clearcore_win::known_folders;
use clearcore_win::registry::{list_subkeys, read_registry_string, HKeyRoot};
use clearcore_win::uac_service::get_ready_fixed_drives;
use regex::Regex;

use crate::models::{AppConfig, RootFolder};
use crate::paths::expand_portable_path;

fn add_detected_root(list: &mut Vec<RootFolder>, store: &str, raw_path: &str) {
    let clean = raw_path
        .replace('/', "\\")
        .trim()
        .trim_matches('"')
        .trim_end_matches('\\')
        .to_string();
    if clean.is_empty() || !Path::new(&clean).exists() {
        return;
    }
    if !list
        .iter()
        .any(|r| r.path.eq_ignore_ascii_case(&clean))
    {
        list.push(RootFolder {
            path: clean,
            store: store.to_string(),
        });
    }
}

/// Resolves Steam installation root from HKCU/HKLM registry or standard fallback folders.
pub fn get_steam_install_path() -> Option<String> {
    let reg_candidates = [
        (HKeyRoot::Hkcu, r"Software\Valve\Steam", "SteamPath"),
        (HKeyRoot::Hklm, r"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
        (HKeyRoot::Hklm, r"SOFTWARE\Valve\Steam", "InstallPath"),
    ];
    for (root, sub, val_name) in reg_candidates {
        if let Ok(Some(val)) = read_registry_string(root, sub, val_name) {
            let norm = val.replace('/', "\\").trim_end_matches('\\').to_string();
            if !norm.is_empty() && Path::new(&norm).exists() {
                return Some(norm);
            }
        }
    }

    for pf in [
        known_folders::program_files_x86_dir(),
        known_folders::program_files_dir(),
    ]
    .into_iter()
    .flatten()
    {
        let candidate = pf.join("Steam");
        if candidate.exists() {
            return Some(candidate.to_string_lossy().to_string());
        }
    }
    None
}

/// Determines the active SteamID3 folder under `<Steam>\userdata`.
pub fn get_active_steam_user_id(steam_path: Option<&str>) -> Option<String> {
    let resolved;
    let st = match steam_path {
        Some(s) if !s.trim().is_empty() => s,
        _ => {
            resolved = get_steam_install_path()?;
            &resolved
        }
    };

    let userdata = Path::new(st).join("userdata");
    if !userdata.exists() {
        return None;
    }

    if let Ok(Some(uid)) = read_registry_string(
        HKeyRoot::Hkcu,
        r"Software\Valve\Steam\ActiveProcess",
        "ActiveUser",
    ) {
        let trim = uid.trim();
        if !trim.is_empty() && trim != "0" && userdata.join(trim).exists() {
            return Some(trim.to_string());
        }
    }

    // Fallback: pick most recently modified numeric folder inside userdata
    let mut best: Option<(std::time::SystemTime, String)> = None;
    if let Ok(entries) = fs::read_dir(&userdata) {
        for entry in entries.flatten() {
            let path = entry.path();
            if !path.is_dir() {
                continue;
            }
            let name = entry.file_name().to_string_lossy().to_string();
            if name == "0" || name.eq_ignore_ascii_case("anonymous") || !name.chars().all(|c| c.is_ascii_digit()) {
                continue;
            }
            let mtime = entry
                .metadata()
                .and_then(|m| m.modified())
                .unwrap_or(std::time::SystemTime::UNIX_EPOCH);
            match &best {
                Some((best_t, _)) if mtime <= *best_t => {}
                _ => best = Some((mtime, name)),
            }
        }
    }
    best.map(|(_, id)| id)
}

pub fn get_all_steam_userdata_dirs(steam_path: Option<&str>, cfg: &AppConfig) -> Vec<String> {
    let mut dirs: Vec<String> = Vec::new();
    let mut push_if_new = |p: &Path| {
        if p.exists() {
            let s = p.to_string_lossy().to_string();
            if !dirs.iter().any(|d| d.eq_ignore_ascii_case(&s)) {
                dirs.push(s);
            }
        }
    };

    if let Some(st) = steam_path {
        push_if_new(&Path::new(st).join("userdata"));
    }
    for root in &cfg.roots {
        if root.store.eq_ignore_ascii_case("steam") && !root.path.trim().is_empty() {
            let exp = expand_portable_path(root.path.trim());
            push_if_new(&Path::new(&exp).join("userdata"));
        }
    }
    dirs
}

pub fn parse_steam_library_folders(steam_path: &str) -> Vec<String> {
    let mut libs = Vec::new();
    let vdf_path = Path::new(steam_path).join("steamapps").join("libraryfolders.vdf");
    let Ok(content) = fs::read_to_string(vdf_path) else {
        return libs;
    };
    let Ok(re_path) = Regex::new(r#""path"\s+"([^"]+)""#) else {
        return libs;
    };
    let Ok(re_legacy) = Regex::new(r#"^\s*"\d+"\s+"([A-Za-z]:\\[^"]+)""#) else {
        return libs;
    };

    for line in content.lines() {
        if let Some(cap) = re_path.captures(line) {
            if let Some(m) = cap.get(1) {
                libs.push(m.as_str().replace("\\\\", "\\").trim().to_string());
                continue;
            }
        }
        if let Some(cap) = re_legacy.captures(line) {
            if let Some(m) = cap.get(1) {
                libs.push(m.as_str().replace("\\\\", "\\").trim().to_string());
            }
        }
    }
    libs
}

/// Automatically discovers game store libraries across fixed drives and Windows registry.
pub fn detect_default_roots() -> Vec<RootFolder> {
    let mut list = Vec::new();

    // 1. Microsoft Store / XboxGames
    if let Some(pf) = known_folders::program_files_dir() {
        add_detected_root(
            &mut list,
            "microsoft",
            &pf.join("WindowsApps").to_string_lossy(),
        );
    }
    for drive in get_ready_fixed_drives() {
        add_detected_root(
            &mut list,
            "microsoft",
            &drive.join("XboxGames").to_string_lossy(),
        );
    }

    // 2. Steam + libraryfolders.vdf
    if let Some(steam_path) = get_steam_install_path() {
        add_detected_root(&mut list, "steam", &steam_path);
        for lib in parse_steam_library_folders(&steam_path) {
            add_detected_root(&mut list, "steam", &lib);
        }
    }

    // 3. Epic Games
    if let Ok(prog_data) = known_folders::program_data_dir() {
        let dat = prog_data
            .join("Epic")
            .join("UnrealEngineLauncher")
            .join("LauncherInstalled.dat");
        if dat.exists() {
            if let Ok(raw) = fs::read_to_string(&dat) {
                if let Ok(json) = serde_json::from_str::<serde_json::Value>(&raw) {
                    if let Some(arr) = json.get("InstallationList").and_then(|v| v.as_array()) {
                        for entry in arr {
                            if let Some(loc) = entry.get("InstallLocation").and_then(|v| v.as_str())
                            {
                                let clean = loc.replace('/', "\\").trim_end_matches('\\').to_string();
                                if Path::new(&clean).exists() {
                                    let target = Path::new(&clean)
                                        .parent()
                                        .map(|p| p.to_string_lossy().to_string())
                                        .filter(|s| !s.is_empty())
                                        .unwrap_or(clean);
                                    add_detected_root(&mut list, "epic", &target);
                                }
                            }
                        }
                    }
                }
            }
        }
    }
    for sub in [
        r"SOFTWARE\EpicGames\EpicGamesLauncher",
        r"SOFTWARE\WOW6432Node\EpicGames\EpicGamesLauncher",
    ] {
        if let Ok(Some(val)) = read_registry_string(HKeyRoot::Hklm, sub, "AppDataPath") {
            add_detected_root(&mut list, "epic", &val);
        }
    }

    // 4. GOG Galaxy
    for sub in [
        r"SOFTWARE\WOW6432Node\GOG.com\GalaxyClient\paths",
        r"SOFTWARE\GOG.com\GalaxyClient\paths",
    ] {
        if let Ok(Some(val)) = read_registry_string(HKeyRoot::Hklm, sub, "client") {
            add_detected_root(&mut list, "gog", &val);
        }
    }
    if let Ok(subs) = list_subkeys(HKeyRoot::Hklm, r"SOFTWARE\WOW6432Node\GOG.com\Games") {
        for game_sub in subs {
            let full_sub = format!(r"SOFTWARE\WOW6432Node\GOG.com\Games\{game_sub}");
            if let Ok(Some(gpath)) = read_registry_string(HKeyRoot::Hklm, &full_sub, "path") {
                let p = PathBuf::from(gpath.trim_end_matches('\\'));
                if p.exists() {
                    let parent = p
                        .parent()
                        .map(|x| x.to_string_lossy().to_string())
                        .unwrap_or(gpath);
                    add_detected_root(&mut list, "gog", &parent);
                }
            }
        }
    }

    // 5. EA App / Origin
    for (sub, val_name) in [
        (r"SOFTWARE\Electronic Arts\EA Desktop", "InstallLocation"),
        (r"SOFTWARE\WOW6432Node\Electronic Arts\EA Desktop", "InstallLocation"),
        (r"SOFTWARE\WOW6432Node\Origin", "ClientPath"),
    ] {
        if let Ok(Some(ea_loc)) = read_registry_string(HKeyRoot::Hklm, sub, val_name) {
            let p = Path::new(&ea_loc);
            let dir = if p.is_file() {
                p.parent()
                    .map(|x| x.to_string_lossy().to_string())
                    .unwrap_or(ea_loc)
            } else {
                ea_loc
            };
            add_detected_root(&mut list, "origin", &dir);
            break;
        }
    }

    // 6. Ubisoft Connect / Uplay
    for sub in [
        r"SOFTWARE\WOW6432Node\Ubisoft\Launcher",
        r"SOFTWARE\Ubisoft\Launcher",
    ] {
        if let Ok(Some(ubi_dir)) = read_registry_string(HKeyRoot::Hklm, sub, "InstallDir") {
            add_detected_root(&mut list, "uplay", &ubi_dir);
        }
    }
    if let Ok(subs) = list_subkeys(HKeyRoot::Hklm, r"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs") {
        for inst_sub in subs {
            let full_sub = format!(r"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs\{inst_sub}");
            if let Ok(Some(ipath)) = read_registry_string(HKeyRoot::Hklm, &full_sub, "InstallDir") {
                let clean = ipath.replace('/', "\\").trim_end_matches('\\').to_string();
                let p = Path::new(&clean);
                if p.exists() {
                    let parent = p
                        .parent()
                        .map(|x| x.to_string_lossy().to_string())
                        .unwrap_or(clean);
                    add_detected_root(&mut list, "uplay", &parent);
                }
            }
        }
    }

    list
}
