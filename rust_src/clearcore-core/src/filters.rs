use std::fs;
use std::path::{Path, PathBuf};

use clearcore_win::registry::normalize_registry_key;

use crate::models::AppConfig;
use crate::paths::expand_portable_path;

/// Case-insensitive glob matcher supporting `*` and `?` without compiling regex on every path.
pub fn wildcard_match(text: &str, pattern: &str) -> bool {
    let t: Vec<char> = text.to_lowercase().chars().collect();
    let p: Vec<char> = pattern.to_lowercase().chars().collect();
    let (mut ti, mut pi) = (0usize, 0usize);
    let mut star_pi: Option<usize> = None;
    let mut star_ti = 0usize;

    while ti < t.len() {
        if pi < p.len() && (p[pi] == '?' || p[pi] == t[ti]) {
            ti += 1;
            pi += 1;
        } else if pi < p.len() && p[pi] == '*' {
            star_pi = Some(pi);
            star_ti = ti;
            pi += 1;
        } else if let Some(sp) = star_pi {
            pi = sp + 1;
            star_ti += 1;
            ti = star_ti;
        } else {
            return false;
        }
    }

    while pi < p.len() && p[pi] == '*' {
        pi += 1;
    }
    pi == p.len()
}

pub fn is_junk_subfolder(dir_name: &str) -> bool {
    let d = dir_name.trim().to_ascii_lowercase();
    matches!(
        d.as_str(),
        "" | "logs"
            | "log"
            | "cache"
            | "caches"
            | ".cache"
            | "update_cache"
            | "component_crx_cache"
            | "wasmttsengine"
            | "img-cache"
            | "imagecache"
            | "image_cache"
            | "code cache"
            | "gpucache"
            | "dawncache"
            | "shadercache"
            | "shader-cache"
            | "grshadercache"
            | "crashpad"
            | "crashes"
            | "profiler_data"
            | ".sentinel"
            | "crashdumps"
            | "crash-reports"
            | "temp"
            | "tmp"
            | "update"
            | "updates"
            | "installer"
            | "ebwebview"
            | "blob_storage"
            | "assets"
            | "libraries"
            | "meta"
            | "versions"
            | "runtimes"
            | "jre"
            | "jdk"
            | "java"
            | "webview2"
            | "cef"
            | ".fabric"
            | ".quilt"
            | ".mixin.out"
    )
}

pub fn is_junk_relative_path(full_path: &str) -> bool {
    if full_path.is_empty() {
        return false;
    }
    let norm = full_path.replace('/', "\\").to_ascii_lowercase();
    norm.ends_with(r"\local storage\leveldb") || norm.contains(r"\local storage\leveldb\")
}

pub fn is_path_excluded(full_path: &str, cfg: &AppConfig) -> bool {
    if full_path.trim().is_empty() {
        return false;
    }

    let lower = full_path.replace('/', "\\").to_lowercase();
    let name = Path::new(full_path)
        .file_name()
        .and_then(|n| n.to_str())
        .unwrap_or("")
        .to_lowercase();

    // 1. Installers & updaters
    if matches!(name.as_str(), "installer.exe" | "update.exe")
        || name.ends_with("setup.exe")
        || name.ends_with("updater.exe")
        || name.ends_with(".msi")
        || name.ends_with(".msix")
        || name.ends_with(".appx")
        || name.ends_with(".nupkg")
    {
        return true;
    }

    // 2. Updater / updates directories
    if lower.contains(r"\-updater\")
        || lower.contains(r"\updater\")
        || lower.ends_with("-updater")
        || lower.ends_with("_updater")
        || lower.contains(r"-updater\")
        || lower.contains(r"\updates\")
        || lower.ends_with(r"\updates")
    {
        return true;
    }

    // 3. Engine metadata/runtime blobs (Electron/Chromium/Vulkan/DirectX)
    if matches!(
        name.as_str(),
        "vk_swiftshader_icd.json"
            | "dxil.json"
            | "package.json"
            | "package-lock.json"
            | "tsconfig.json"
            | "icudtl.dat"
            | "v8_context_snapshot.bin"
            | "snapshot_blob.bin"
    ) || name.starts_with("vulkan_icd")
    {
        return true;
    }

    // 4. Heavy browser / WebView2 / Electron / CEF / GPU caches
    const CACHE_SEGMENTS: [&str; 29] = [
        "ebwebview",
        "code cache",
        "gpucache",
        "dawncache",
        "dawngraphitecache",
        "dawnwebgpucache",
        "shadercache",
        "grshadercache",
        "d3dscache",
        "directxshadercache",
        "dxcompletecache",
        "glcache",
        "vkcache",
        "blob_storage",
        "cachestorage",
        "cache_data",
        "shared dictionary",
        "session storage",
        "__pycache__",
        r"node_modules\.cache",
        "deriveddatacache",
        "intermediate",
        ".cache",
        "update_cache",
        "component_crx_cache",
        "wasmttsengine",
        "img-cache",
        "imagecache",
        "image_cache",
    ];
    for seg in CACHE_SEGMENTS {
        let mid = format!(r"\{seg}\");
        let end = format!(r"\{seg}");
        if lower.contains(&mid) || lower.ends_with(&end) {
            return true;
        }
    }

    // 5. Crash dumps, logs & OS junk
    if name.ends_with(".dmp")
        || name.ends_with(".mdmp")
        || name.ends_with(".hdmp")
        || name.ends_with(".stackdump")
        || name.ends_with(".etl")
        || name.starts_with("hs_err_pid")
        || name.ends_with(".hprof")
        || matches!(
            name.as_str(),
            "thumbs.db"
                | "desktop.ini"
                | ".ds_store"
                | "localsimtexturecache.package"
                | "localthumbcache.package"
                | "player.log"
                | "player-prev.log"
        )
    {
        return true;
    }
    const JUNK_FOLDERS: [&str; 8] = [
        "crashpad",
        "crashreports",
        "crashes",
        "minidumps",
        "logs",
        r"saved\crashes",
        r"saved\logs",
        r"saved\config\crashreportclient",
    ];
    for seg in JUNK_FOLDERS {
        let mid = format!(r"\{seg}\");
        let end = format!(r"\{seg}");
        if lower.contains(&mid) || lower.ends_with(&end) {
            return true;
        }
    }

    // 6. Store screenshots exclusion
    if cfg.exclude_store_screenshots {
        if lower.contains(r"\screenshots\")
            || lower.ends_with(r"\screenshots")
            || lower.contains(r"\screenshot\")
            || lower.ends_with(r"\screenshot")
            || lower.contains(r"\captures\")
            || lower.ends_with(r"\captures")
        {
            return true;
        }
        if lower.contains(r"\760\remote\")
            && (lower.ends_with(".jpg")
                || lower.ends_with(".jpeg")
                || lower.ends_with(".png")
                || lower.ends_with(".bmp")
                || lower.ends_with(".tga")
                || lower.ends_with(".webp"))
        {
            return true;
        }
    }

    // 7. User-configured exclusionPaths
    if !cfg.exclusion_paths.is_empty() {
        let norm_path = full_path.replace('/', "\\").trim_end_matches('\\').to_string();
        let norm_lower = norm_path.to_lowercase();
        let file_name_only = Path::new(&norm_path)
            .file_name()
            .and_then(|n| n.to_str())
            .unwrap_or("")
            .to_lowercase();

        for raw_ex in &cfg.exclusion_paths {
            let trimmed = raw_ex.trim();
            if trimmed.is_empty() {
                continue;
            }
            let norm_ex = expand_portable_path(trimmed)
                .replace('/', "\\")
                .trim_end_matches('\\')
                .to_string();
            if norm_ex.is_empty() {
                continue;
            }
            let ex_lower = norm_ex.to_lowercase();

            if norm_lower == ex_lower || norm_lower.starts_with(&(ex_lower.clone() + "\\")) {
                return true;
            }

            if ex_lower.contains('*') || ex_lower.contains('?') {
                let target = if ex_lower.contains('\\') {
                    &norm_lower
                } else {
                    &file_name_only
                };
                if wildcard_match(target, &ex_lower) {
                    return true;
                }
            } else if !ex_lower.contains('\\')
                && (file_name_only == ex_lower
                    || norm_lower.contains(&format!(r"\{ex_lower}\")))
            {
                return true;
            }
        }
    }

    false
}

pub fn is_registry_excluded(reg_key: &str, cfg: &AppConfig) -> bool {
    if cfg.exclusion_registry.is_empty() || reg_key.trim().is_empty() {
        return false;
    }
    let norm = normalize_registry_key(reg_key).to_lowercase();
    for raw_ex in &cfg.exclusion_registry {
        if raw_ex.trim().is_empty() {
            continue;
        }
        let ex_norm = normalize_registry_key(raw_ex).to_lowercase();
        if norm == ex_norm || norm.starts_with(&(ex_norm + "\\")) {
            return true;
        }
    }
    false
}

/// Returns `true` if `dir_name` is a known game-engine, runtime, or redistributable directory
/// that must never be proposed as a whole save/settings folder.
pub fn is_engine_or_runtime_dir(dir_name: &str) -> bool {
    let raw_low = dir_name.trim().to_ascii_lowercase();
    if raw_low.is_empty() || raw_low.ends_with("_data") {
        return true;
    }
    let alnum: String = raw_low
        .chars()
        .filter(|c| c.is_ascii_alphanumeric())
        .collect();
    matches!(
        alnum.as_str(),
        "" | "monobleedingedge"
            | "mono"
            | "il2cppdata"
            | "etc"
            | "engine"
            | "commonredist"
            | "redist"
            | "vcredist"
            | "directx"
            | "dotnet"
            | "crashreportclient"
            | "locales"
            | "locale"
            | "resources"
            | "bin"
            | "lib"
            | "libs"
            | "plugins"
            | "shaders"
            | "cache"
            | "logs"
            | "log"
            | "temp"
            | "tmp"
            | "runtimes"
            | "nodemodules"
            | "pycache"
            | "cef"
            | "webview2"
            | "jre"
            | "jdk"
            | "java"
            | "python"
            | "assets"
            | "icons"
            | "fonts"
            | "docs"
            | "doc"
            | "help"
            | "licenses"
            | "legal"
            | "samples"
            | "examples"
            | "tests"
            | "test"
            | "tools"
            | "x64"
            | "x86"
            | "amd64"
            | "win32"
            | "win64"
            | "internal"
            | "managed"
            | "streamingassets"
    )
}

/// Returns `true` if `path` points inside a known game-engine runtime hierarchy.
pub fn is_engine_relative_path(path: &Path) -> bool {
    let low = path
        .to_string_lossy()
        .replace('/', "\\")
        .to_ascii_lowercase();
    low.contains(r"\etc\mono")
        || low.ends_with(r"\etc\mono")
        || low.contains(r"\engine\binaries")
        || low.contains(r"\engine\content")
        || low.contains(r"_data\managed")
        || low.contains(r"_data\il2cpp_data")
        || low.contains(r"_data\plugins")
        || low.contains(r"\monobleedingedge")
}

/// Reads Unity `<Product>_Data\app.info` if present next to the game executable,
/// returning `(company, product, data_dir)`.
pub fn detect_unity_app_info(exe_dir: &Path) -> Option<(String, String, PathBuf)> {
    let rd = fs::read_dir(exe_dir).ok()?;
    for entry in rd.flatten() {
        let path = entry.path();
        if !path.is_dir() {
            continue;
        }
        let name_low = entry.file_name().to_string_lossy().to_ascii_lowercase();
        if !name_low.ends_with("_data") {
            continue;
        }
        let app_info = path.join("app.info");
        if app_info.is_file() {
            if let Ok(raw) = fs::read_to_string(&app_info) {
                let lines: Vec<String> = raw
                    .lines()
                    .map(|l| l.trim().trim_start_matches('\u{FEFF}').to_string())
                    .filter(|l| !l.is_empty())
                    .collect();
                if lines.len() >= 2 {
                    return Some((lines[0].clone(), lines[1].clone(), path));
                } else if lines.len() == 1 {
                    return Some((String::new(), lines[0].clone(), path));
                }
            }
        }
    }
    None
}

/// Detects the game engine (`"Unity"`, `"Unreal"`, or `"Godot"`) from markers in `exe_dir`.
pub fn detect_game_engine(exe_dir: &Path) -> Option<&'static str> {
    if !exe_dir.is_dir() {
        return None;
    }
    if exe_dir.join("UnityPlayer.dll").is_file() {
        return Some("Unity");
    }
    if exe_dir.join("Engine").join("Binaries").is_dir()
        || exe_dir.join("Engine").join("Content").is_dir()
    {
        return Some("Unreal");
    }
    // Unreal binaries often live in `<Game>\<Project>\Binaries\Win64\` while `Engine\` is two levels up
    if let Some(p1) = exe_dir.parent() {
        if let Some(p2) = p1.parent() {
            if p2.join("Engine").join("Binaries").is_dir() {
                return Some("Unreal");
            }
        }
        if let Some(p3) = p1.parent().and_then(Path::parent) {
            if p3.join("Engine").join("Binaries").is_dir() {
                return Some("Unreal");
            }
        }
    }

    if let Ok(rd) = fs::read_dir(exe_dir) {
        for entry in rd.flatten() {
            let p = entry.path();
            let name_low = entry.file_name().to_string_lossy().to_ascii_lowercase();
            if p.is_dir() && name_low.ends_with("_data") {
                if p.join("Managed").is_dir()
                    || p.join("il2cpp_data").is_dir()
                    || p.join("app.info").is_file()
                    || p.join("globalgamemanagers").is_file()
                {
                    return Some("Unity");
                }
            } else if p.is_file()
                && (name_low.ends_with(".pck")
                    || name_low.starts_with("godot")
                    || name_low.starts_with("libgodot"))
            {
                return Some("Godot");
            }
        }
    }
    None
}

/// Returns non-empty save subdirectories (`SaveFiles`, `Saves`, `SaveData`) inside `<data_dir>\StreamingAssets`.
pub fn find_unity_streaming_save_dirs(data_dir: &Path) -> Vec<PathBuf> {
    let mut out = Vec::new();
    let sa = data_dir.join("StreamingAssets");
    if !sa.is_dir() {
        return out;
    }
    if let Ok(rd) = fs::read_dir(&sa) {
        for entry in rd.flatten() {
            let p = entry.path();
            if !p.is_dir() {
                continue;
            }
            let low = entry.file_name().to_string_lossy().to_ascii_lowercase();
            if matches!(low.as_str(), "savefiles" | "saves" | "savedata")
                && fs::read_dir(&p).map(|mut r| r.next().is_some()).unwrap_or(false)
            {
                out.push(p);
            }
        }
    }
    out
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn excludes_chromium_caches_and_screenshots_when_enabled() {
        let mut cfg = AppConfig::default();
        assert!(is_path_excluded(
            r"C:\Users\u\AppData\Local\Google\Chrome\User Data\Default\Code Cache\js\a.bin",
            &cfg
        ));
        assert!(is_path_excluded(
            r"C:\Users\u\AppData\Roaming\App\GPUCache\index",
            &cfg
        ));
        assert!(!is_path_excluded(
            r"C:\Program Files (x86)\Steam\userdata\123\760\remote\10\screenshots\shot.jpg",
            &cfg
        ));

        cfg.exclude_store_screenshots = true;
        assert!(is_path_excluded(
            r"C:\Program Files (x86)\Steam\userdata\123\760\remote\10\screenshots\shot.jpg",
            &cfg
        ));
        assert!(is_path_excluded(
            r"C:\Program Files (x86)\Steam\userdata\123\760\remote\10\20260101.png",
            &cfg
        ));
    }

    #[test]
    fn wildcard_and_registry_exclusions_work() {
        let mut cfg = AppConfig::default();
        cfg.exclusion_paths.push("*.tmp".to_string());
        cfg.exclusion_paths.push("Мод Кэш".to_string());
        cfg.exclusion_registry
            .push(r"HKCU\Software\TestApp\Cache".to_string());

        assert!(is_path_excluded(r"D:\Saves\slot1.TMP", &cfg));
        assert!(is_path_excluded(r"D:\Games\Мод Кэш\data.bin", &cfg));
        assert!(is_registry_excluded(
            r"HKEY_CURRENT_USER\Software\TestApp\Cache\Sub",
            &cfg
        ));
        assert!(!is_registry_excluded(
            r"HKEY_CURRENT_USER\Software\TestApp\Settings",
            &cfg
        ));
    }

    #[test]
    fn real_archive_cache_and_engine_filters_work() {
        let cfg = AppConfig::default();
        for p in [
            r"C:\App\themes\.cache\theme.bin",
            r"C:\App\update_cache\pending_update.bin",
            r"C:\App\obs-browser\component_crx_cache\abc.bin",
            r"C:\App\obs-browser\WasmTtsEngine\bindings.wasm",
            r"C:\App\img-cache\avatar.bin",
            r"C:\Users\u\Documents\Electronic Arts\The Sims 4\localsimtexturecache.package",
            r"C:\Users\u\AppData\LocalLow\Studio\Game\Player.log",
            r"C:\Users\u\AppData\LocalLow\Studio\Game\Player-prev.log",
        ] {
            assert!(is_path_excluded(p, &cfg), "expected excluded: {p}");
        }

        assert!(is_engine_or_runtime_dir("CoolGame_Data"));
        assert!(is_engine_or_runtime_dir("MonoBleedingEdge"));
        assert!(is_engine_or_runtime_dir("il2cpp_data"));
        assert!(is_engine_or_runtime_dir("CrashReportClient"));
        assert!(!is_engine_or_runtime_dir("SaveFiles"));
        assert!(is_engine_relative_path(Path::new(r"D:\Games\X\X_Data\Managed\Assembly-CSharp.dll")));
        assert!(is_engine_relative_path(Path::new(r"D:\Games\X\etc\mono\2.0\machine.config")));
    }
}
