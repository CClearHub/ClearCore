use std::collections::{BTreeMap, BTreeSet};
use std::fs::{self, File};
use std::io::Read;
use std::path::{Path, PathBuf};

use clearcore_core::detector::detect_program_data;
use clearcore_core::filters::{
    detect_game_engine, is_engine_or_runtime_dir, is_engine_relative_path, is_junk_subfolder,
    is_path_excluded,
};
use clearcore_core::i18n::Language;
use clearcore_core::models::AppConfig;
use clearcore_core::paths::expand_portable_path;
use serde::Deserialize;
use zip::ZipArchive;

#[derive(Debug, Default, Deserialize)]
#[serde(rename_all = "camelCase")]
struct ArchiveMeta {
    #[serde(default)]
    paths: Vec<String>,
    #[serde(default)]
    registry_keys: Vec<String>,
}

#[derive(Default)]
struct ItemStats {
    files: usize,
    bytes: u64,
    junk_hits: Vec<String>,
    engine_hits: Vec<String>,
    meta: Option<ArchiveMeta>,
}

fn find_latest_archive(dir: &Path) -> Option<PathBuf> {
    let rd = fs::read_dir(dir).ok()?;
    let mut best: Option<(std::time::SystemTime, PathBuf)> = None;
    for entry in rd.flatten() {
        let p = entry.path();
        if !p.is_file() {
            continue;
        }
        let name = entry.file_name().to_string_lossy().to_ascii_lowercase();
        if name.starts_with("backup_2") && name.ends_with(".zip") {
            let mt = entry
                .metadata()
                .and_then(|m| m.modified())
                .unwrap_or(std::time::UNIX_EPOCH);
            if best.as_ref().is_none_or(|(b_mt, _)| mt > *b_mt) {
                best = Some((mt, p));
            }
        }
    }
    best.map(|(_, p)| p)
}

fn verify_archives_dir(dir: &Path) -> i32 {
    let Some(zip_path) = find_latest_archive(dir) else {
        eprintln!("No Backup_2*.zip found in {}", dir.display());
        return 2;
    };
    println!("[READ-ONLY] Inspecting archive: {}", zip_path.display());

    let Ok(file) = File::open(&zip_path) else {
        eprintln!("Failed to open archive: {}", zip_path.display());
        return 2;
    };
    let Ok(mut za) = ZipArchive::new(file) else {
        eprintln!("Failed to parse ZIP directory: {}", zip_path.display());
        return 2;
    };

    let cfg = AppConfig::default();
    let mut items: BTreeMap<String, ItemStats> = BTreeMap::new();

    for i in 0..za.len() {
        let Ok(mut entry) = za.by_index(i) else {
            continue;
        };
        if entry.is_dir() {
            continue;
        }
        let norm = entry.name().replace('\\', "/");
        let parts: Vec<&str> = norm.split('/').collect();
        if parts.len() < 3 {
            continue;
        }
        let key = format!("{}/{}", parts[0], parts[1]);
        let st = items.entry(key).or_default();
        st.files += 1;
        st.bytes = st.bytes.saturating_add(entry.size());

        let file_name = *parts.last().unwrap_or(&"");
        if parts.len() == 3 && file_name.eq_ignore_ascii_case("_meta.json") {
            let mut raw = String::new();
            if entry.read_to_string(&mut raw).is_ok() {
                if let Ok(meta) = serde_json::from_str::<ArchiveMeta>(raw.trim_start_matches('\u{FEFF}')) {
                    st.meta = Some(meta);
                }
            }
            continue;
        }

        if parts.len() == 3
            && (file_name.eq_ignore_ascii_case("ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt")
                || file_name.eq_ignore_ascii_case("ВОССТАНОВИТЬ_ВРУЧНУЮ.bat")
                || file_name.eq_ignore_ascii_case("HOW_TO_RESTORE.txt")
                || file_name.eq_ignore_ascii_case("RESTORE_MANUALLY.bat")
                || file_name.to_ascii_lowercase().ends_with(".reg"))
        {
            continue;
        }

        let win_rel = norm.replace('/', "\\");
        let fake_abs = format!("C:\\{win_rel}");
        if is_path_excluded(&fake_abs, &cfg) {
            if st.junk_hits.len() < 5 {
                st.junk_hits.push(norm.clone());
            }
            continue;
        }

        let rel_dirs = &parts[2..parts.len() - 1];
        if rel_dirs
            .iter()
            .any(|d| is_junk_subfolder(d) || is_engine_or_runtime_dir(d))
            || is_engine_relative_path(Path::new(&fake_abs))
        {
            let is_unity_streaming_save = norm.to_ascii_lowercase().contains("_data/streamingassets/save");
            if !is_unity_streaming_save && st.engine_hits.len() < 5 {
                st.engine_hits.push(norm.clone());
            }
        }
    }

    let mut total_junk_items = 0usize;
    let mut total_engine_items = 0usize;
    for (name, st) in &items {
        let mb = (st.bytes as f64) / (1024.0 * 1024.0);
        let status = if !st.junk_hits.is_empty() || !st.engine_hits.is_empty() {
            if !st.junk_hits.is_empty() {
                total_junk_items += 1;
            }
            if !st.engine_hits.is_empty() {
                total_engine_items += 1;
            }
            "WARN"
        } else {
            "OK"
        };
        println!("[{status}] {name} | files={} | {mb:.2} MB", st.files);
        if let Some(ref m) = st.meta {
            if !m.paths.is_empty() {
                println!("  paths: {}", m.paths.join(" | "));
            }
            if !m.registry_keys.is_empty() {
                println!("  reg:   {}", m.registry_keys.join(" | "));
            }
        }
        for j in &st.junk_hits {
            println!("  [FALSE-POSITIVE:JUNK] {j}");
        }
        for e in &st.engine_hits {
            println!("  [FALSE-POSITIVE:ENGINE] {e}");
        }
    }

    println!(
        "\nSummary: items={}, items_with_junk={}, items_with_engine={}",
        items.len(),
        total_junk_items,
        total_engine_items
    );
    0
}

fn verify_target(target: &str) -> i32 {
    println!("[DRY-RUN] Detecting target: {target}");
    let res = detect_program_data(target, Language::Ru);
    println!("  exe_path:       {}", res.exe_path);
    println!("  suggested_type: {}", res.suggested_type);
    println!("  suggested_name: {}", res.suggested_name);
    println!("  paths ({}):", res.paths.len());
    for p in &res.paths {
        println!("    - {p}");
    }
    println!("  registry_keys ({}):", res.registry_keys.len());
    for r in &res.registry_keys {
        println!("    - {r}");
    }

    let exe_p = Path::new(&res.exe_path);
    let exe_dir = exe_p.parent();
    let engine = exe_dir.and_then(detect_game_engine);
    let mut warnings = BTreeSet::new();

    if let Some(eng) = engine {
        println!("  detected_engine: {eng}");
        if res.suggested_type != "Game" {
            warnings.insert(format!(
                "MISS: engine {eng} detected, but suggested_type is '{}'",
                res.suggested_type
            ));
        }
        if eng == "Unity"
            && !res
                .paths
                .iter()
                .any(|p| p.to_ascii_lowercase().contains("localappdatalow") || p.to_ascii_lowercase().contains("locallow"))
        {
            warnings.insert("NOTE: Unity game has no LocalLow folder matched (may use registry/portable saves)".to_string());
        }
    }

    let cfg = AppConfig::default();
    for p in &res.paths {
        let exp = expand_portable_path(p);
        let exp_p = Path::new(&exp);
        if let Some(ed) = exe_dir {
            if exp.eq_ignore_ascii_case(&ed.to_string_lossy()) {
                warnings.insert(format!("FALSE-POSITIVE: returned install root {p}"));
            }
        }
        if is_path_excluded(&exp, &cfg) || is_engine_relative_path(exp_p) {
            warnings.insert(format!("FALSE-POSITIVE: excluded/engine path {p}"));
        }
        if let Some(fname) = exp_p.file_name().and_then(|n| n.to_str()) {
            if is_junk_subfolder(fname) || is_engine_or_runtime_dir(fname) {
                warnings.insert(format!("FALSE-POSITIVE: junk/engine folder {p}"));
            }
        }
    }

    if warnings.is_empty() {
        println!("  [OK] No false positives or classification misses.");
        0
    } else {
        for w in &warnings {
            println!("  [{w}]");
        }
        1
    }
}

fn main() {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let mut archives_dir: Option<String> = None;
    let mut target: Option<String> = None;

    let mut i = 0;
    while i < args.len() {
        match args[i].as_str() {
            "--archives" if i + 1 < args.len() => {
                archives_dir = Some(args[i + 1].clone());
                i += 2;
            }
            "--target" if i + 1 < args.len() => {
                target = Some(args[i + 1].clone());
                i += 2;
            }
            _ => {
                i += 1;
            }
        }
    }

    if archives_dir.is_none() && target.is_none() {
        eprintln!("Usage: verify_search [--archives <DIR>] [--target <EXE_OR_LNK>]");
        std::process::exit(2);
    }

    let mut exit_code = 0;
    if let Some(dir) = archives_dir {
        let rc = verify_archives_dir(Path::new(&dir));
        if rc != 0 {
            exit_code = rc;
        }
    }
    if let Some(t) = target {
        let rc = verify_target(&t);
        if rc != 0 {
            exit_code = rc;
        }
    }
    std::process::exit(exit_code);
}
