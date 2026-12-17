use std::fs;
use std::io::{Read, Write};
use std::path::PathBuf;
use std::thread;
use std::time::Duration;

use chrono::Local;
use clearcore_core::backup::{has_item_changed_since, perform_backup, perform_restore};
use clearcore_core::config::{get_storage_root, load_config_from_path};
use clearcore_core::filters::{is_path_excluded, is_registry_excluded};
use clearcore_core::models::{AppConfig, BackupItem, RedirectRule};
use zip::write::SimpleFileOptions;
use zip::{CompressionMethod, ZipArchive, ZipWriter};

fn new_temp_env(tag: &str) -> PathBuf {
    let dir = std::env::temp_dir().join(format!("clearcore_it_{tag}_{}", uuid::Uuid::new_v4()));
    fs::create_dir_all(&dir).expect("create temp test dir");
    dir
}

#[test]
fn full_diff_backup_restore_and_only_constructive_work() {
    let root = new_temp_env("diff_restore");
    let app_dir = root.join("App");
    let src_game = root.join("Мои Сохранения").join("Ведьмак 3");
    let src_cache = src_game.join("Code Cache");
    fs::create_dir_all(&app_dir).expect("mkdir app");
    fs::create_dir_all(&src_cache).expect("mkdir cache");

    fs::write(src_game.join("slot1.sav"), b"SAVE_V1_ALPHA").expect("write save1");
    fs::write(src_game.join("settings.ini"), b"volume=80").expect("write ini");
    fs::write(src_cache.join("junk.bin"), b"CACHE_IGNORE").expect("write cache");

    let mut cfg = AppConfig {
        backup_format: "both".to_string(),
        create_zip_archive: true,
        differential_limit: 2,
        only_constructive: true,
        items: vec![BackupItem {
            id: "witcher3".to_string(),
            name: "Ведьмак 3".to_string(),
            item_type: "Game".to_string(),
            enabled: true,
            paths: vec![src_game.to_string_lossy().to_string()],
            ..Default::default()
        }],
        ..Default::default()
    };

    // 1. First backup -> Full ZIP + Simple folder
    let sum1 = perform_backup(&mut cfg, &app_dir, |_, _| {}).expect("1st backup");
    assert_eq!(sum1.backed_up_count, 1);
    let full_zip = sum1.created_archive.expect("full zip created");
    assert!(full_zip
        .file_name()
        .expect("fname")
        .to_string_lossy()
        .starts_with("Backup_2"));

    let storage = get_storage_root(&cfg, &app_dir);
    let simple_item_dir = storage.join("Games").join("Ведьмак 3").join("Ведьмак 3");
    assert!(simple_item_dir.join("slot1.sav").is_file());
    assert!(!simple_item_dir.join("Code Cache").exists(), "cache must be excluded");
    assert!(storage
        .join("Games")
        .join("Ведьмак 3")
        .join("ВОССТАНОВИТЬ_ВРУЧНУЮ.bat")
        .is_file());

    // 2. No changes yet -> Differential backup skips creating an empty diff archive!
    let sum_noop = perform_backup(&mut cfg, &app_dir, |_, _| {}).expect("noop diff backup");
    assert!(
        sum_noop.created_archive.is_none(),
        "empty diff archive should not be created when nothing changed since Full backup"
    );

    // 3. Modify one file -> Differential ZIP contains only modified file + _diff_meta.json
    thread::sleep(Duration::from_millis(50));
    fs::write(src_game.join("slot1.sav"), b"SAVE_V2_BETA").expect("update save1");
    thread::sleep(Duration::from_millis(1100));
    let sum2 = perform_backup(&mut cfg, &app_dir, |_, _| {}).expect("2nd backup");
    let diff_zip = sum2.created_archive.expect("diff zip created");
    let diff_name = diff_zip.file_name().expect("dname").to_string_lossy().to_string();
    assert!(diff_name.starts_with("Backup_Diff_"));

    {
        let mut za = ZipArchive::new(fs::File::open(&diff_zip).expect("open diff zip")).expect("zip");
        assert!(za.by_name("_diff_meta.json").is_ok());
        assert!(za.by_name("Games/Ведьмак 3/Ведьмак 3/slot1.sav").is_ok());
        assert!(za.by_name("Games/Ведьмак 3/Ведьмак 3/settings.ini").is_err());
    }

    // 4. Only Constructive protection: delete live folder, restore format to "both", run backup -> must preserve existing backup!
    fs::remove_dir_all(&src_game).expect("delete live source");
    cfg.backup_format = "both".to_string();
    let sum4 = perform_backup(&mut cfg, &app_dir, |_, _| {}).expect("4th backup");
    assert_eq!(sum4.backed_up_count, 0, "onlyConstructive must skip deleted source");
    assert!(simple_item_dir.join("slot1.sav").is_file(), "prior simple backup preserved");

    // 5. Restore purely from Full + Diff ZIPs (delete simple folder first)
    fs::remove_dir_all(storage.join("Games")).expect("remove simple folder to force ZIP restore");
    let restored = perform_restore(&cfg, &app_dir, &["witcher3".to_string()], |_, _| {})
        .expect("restore from full+diff zip");
    assert_eq!(restored, 1);

    let mut content = Vec::new();
    fs::File::open(src_game.join("slot1.sav"))
        .expect("restored save1")
        .read_to_end(&mut content)
        .expect("read restored");
    assert_eq!(content, b"SAVE_V2_BETA", "diff version must overlay full version");
    assert_eq!(
        fs::read(src_game.join("settings.ini")).expect("restored ini"),
        b"volume=80"
    );

    let _ = fs::remove_dir_all(&root);
}

#[test]
fn backup_and_restore_with_redirects_and_obs_assets() {
    let root = new_temp_env("obs_redirect");
    let app_dir = root.join("App");
    let obs_cfg_dir = root.join("obs-studio");
    let scenes_dir = obs_cfg_dir.join("basic").join("scenes");
    let external_media = root.join("Внешние Картинки");
    fs::create_dir_all(&app_dir).expect("mkdir app");
    fs::create_dir_all(&scenes_dir).expect("mkdir scenes");
    fs::create_dir_all(&external_media).expect("mkdir media");

    let overlay_png = external_media.join("оверлей лого.png");
    fs::write(&overlay_png, b"PNG_DATA_123").expect("write png");

    let scene_json = serde_json::json!({
        "sources": [
            {
                "name": "Overlay",
                "settings": { "file": overlay_png.to_string_lossy().to_string() }
            }
        ]
    });
    fs::write(
        scenes_dir.join("MainScene.json"),
        serde_json::to_string(&scene_json).expect("json"),
    )
    .expect("write scene");

    let redirected_obs = root.join("RedirectedOBS");
    fs::create_dir_all(&redirected_obs).expect("mkdir redirected");

    let mut cfg_first = AppConfig {
        backup_format: "simple".to_string(),
        create_zip_archive: false,
        reverse_redirects_on_restore: true,
        redirects: vec![RedirectRule {
            source: obs_cfg_dir.to_string_lossy().to_string(),
            target: redirected_obs.to_string_lossy().to_string(),
        }],
        items: vec![BackupItem {
            id: "obs".to_string(),
            name: "OBS Studio".to_string(),
            item_type: "App".to_string(),
            enabled: true,
            paths: vec![obs_cfg_dir.to_string_lossy().to_string()],
            ..Default::default()
        }],
        ..Default::default()
    };
    cfg_first.redirects.clear();

    let sum = perform_backup(&mut cfg_first, &app_dir, |_, _| {}).expect("obs backup");
    assert_eq!(sum.backed_up_count, 1);

    let storage = get_storage_root(&cfg_first, &app_dir);
    let obs_backup = storage.join("Apps").join("OBS Studio");
    assert!(obs_backup.join("_obs_assets_map.json").is_file());
    assert!(obs_backup.join("_obs_assets").exists());

    // Delete original media and config, then restore
    fs::remove_dir_all(&obs_cfg_dir).expect("rm obs");
    fs::remove_file(&overlay_png).expect("rm png");

    let restored =
        perform_restore(&cfg_first, &app_dir, &["obs".to_string()], |_, _| {}).expect("restore obs");
    assert_eq!(restored, 1);
    assert!(scenes_dir.join("MainScene.json").is_file());
    assert_eq!(fs::read(&overlay_png).expect("restored png"), b"PNG_DATA_123");

    // Verify saved config reloads cleanly
    let loaded = load_config_from_path(&app_dir.join("config.json"), &app_dir).expect("reload cfg");
    assert_eq!(loaded.items.len(), 1);

    let _ = fs::remove_dir_all(&root);
}

#[test]
fn zip_restore_blocks_zip_slip_handles_backslash_and_skips_meta_files() {
    let root = new_temp_env("zip_security");
    let app_dir = root.join("App");
    let live_dir = root.join("LiveGame");
    let archives_dir = app_dir.join("Storage").join("Archives");
    fs::create_dir_all(&archives_dir).expect("mkdir archives");

    let zip_path = archives_dir.join("Backup_2026-01-01_12-00-00.zip");
    {
        let file = fs::File::create(&zip_path).expect("create zip");
        let mut zw = ZipWriter::new(file);
        let opts = SimpleFileOptions::default().compression_method(CompressionMethod::Deflated);

        zw.start_file(r"Games\MyGame\save..bak", opts).expect("start save..bak");
        zw.write_all(b"SAFE_SAVE").expect("write save..bak");

        zw.start_file("Games/MyGame/_meta.json", opts).expect("start meta");
        zw.write_all(b"{}").expect("write meta");

        zw.start_file("Games/MyGame/ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt", opts).expect("start txt");
        zw.write_all(b"manual").expect("write txt");

        zw.start_file("Games/MyGame/ВОССТАНОВИТЬ_ВРУЧНУЮ.bat", opts).expect("start bat");
        zw.write_all(b"@echo off").expect("write bat");

        zw.start_file("Games/MyGame/../../evil.txt", opts).expect("start evil");
        zw.write_all(b"PWNED").expect("write evil");

        zw.finish().expect("finish zip");
    }

    let cfg = AppConfig {
        items: vec![BackupItem {
            id: "mygame".to_string(),
            name: "MyGame".to_string(),
            item_type: "Game".to_string(),
            enabled: true,
            paths: vec![live_dir.to_string_lossy().to_string()],
            ..Default::default()
        }],
        ..Default::default()
    };

    let restored = perform_restore(&cfg, &app_dir, &["mygame".to_string()], |_, _| {})
        .expect("restore from zip");
    assert_eq!(restored, 1);

    assert_eq!(fs::read(live_dir.join("save..bak")).expect("save..bak"), b"SAFE_SAVE");
    assert!(!live_dir.join("_meta.json").exists(), "_meta.json must not leak");
    assert!(!live_dir.join("ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt").exists());
    assert!(!live_dir.join("ВОССТАНОВИТЬ_ВРУЧНУЮ.bat").exists());
    assert!(!root.join("evil.txt").exists(), "Zip Slip must be blocked");
    assert!(!live_dir.join("evil.txt").exists(), "Zip Slip must be blocked");

    let _ = fs::remove_dir_all(&root);
}

#[test]
fn has_item_changed_since_and_diff_skips_cyrillic_manual_files() {
    let root = new_temp_env("diff_cyrillic");
    let app_dir = root.join("App");
    let src_game = root.join("SaveDir");
    fs::create_dir_all(&app_dir).expect("mkdir app");
    fs::create_dir_all(&src_game).expect("mkdir src");
    fs::write(src_game.join("data.sav"), b"V1").expect("write v1");

    let mut cfg = AppConfig {
        language: "ru".to_string(),
        backup_format: "both".to_string(),
        create_zip_archive: true,
        differential_limit: 2,
        items: vec![BackupItem {
            id: "g1".to_string(),
            name: "Игра".to_string(),
            item_type: "Game".to_string(),
            enabled: true,
            paths: vec![src_game.to_string_lossy().to_string()],
            ..Default::default()
        }],
        ..Default::default()
    };

    let past = Local::now() - chrono::Duration::seconds(60);
    assert!(has_item_changed_since(&cfg.items[0], &cfg, past));

    let _ = perform_backup(&mut cfg, &app_dir, |_, _| {}).expect("1st backup");
    let after_backup = Local::now() + chrono::Duration::seconds(2);
    assert!(!has_item_changed_since(&cfg.items[0], &cfg, after_backup));

    thread::sleep(Duration::from_millis(1100));
    fs::write(src_game.join("data.sav"), b"V2").expect("write v2");

    let sum2 = perform_backup(&mut cfg, &app_dir, |_, _| {}).expect("2nd diff backup");
    let diff_zip = sum2.created_archive.expect("diff zip");
    let mut za = ZipArchive::new(fs::File::open(&diff_zip).expect("open diff")).expect("zip");
    assert!(za.by_name("Games/Игра/ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt").is_err());
    assert!(za.by_name("Games/Игра/ВОССТАНОВИТЬ_ВРУЧНУЮ.bat").is_err());
    assert!(za.by_name("Games/Игра/_meta.json").is_err());

    let _ = fs::remove_dir_all(&root);
}

#[test]
fn exclusions_and_registry_filters_cover_games_browsers_and_stores() {
    let mut cfg = AppConfig {
        exclude_store_screenshots: true,
        exclusion_paths: vec!["*.tmp".to_string()],
        exclusion_registry: vec![r"HKCU\Software\BlockedApp".to_string()],
        ..Default::default()
    };

    assert!(!is_path_excluded(r"D:\Games\Witcher3\save.sav", &cfg));
    assert!(is_path_excluded(r"C:\Users\u\AppData\Local\Google\Chrome\User Data\Default\Code Cache\a.bin", &cfg));
    assert!(is_path_excluded(r"D:\Games\temp_save.TMP", &cfg));
    assert!(is_path_excluded(r"C:\Program Files (x86)\Steam\userdata\123\760\remote\10\screenshots\1.jpg", &cfg));

    cfg.exclude_store_screenshots = false;
    assert!(!is_path_excluded(r"C:\Program Files (x86)\Steam\userdata\123\760\remote\10\screenshots\1.jpg", &cfg));

    assert!(is_registry_excluded(r"HKEY_CURRENT_USER\Software\BlockedApp\Settings", &cfg));
    assert!(!is_registry_excluded(r"HKEY_CURRENT_USER\Software\AllowedApp", &cfg));
}

#[test]
fn zip_packing_filters_stale_caches_already_in_storage() {
    let root = new_temp_env("zip_stale_cache");
    let app_dir = root.join("App");
    let src_dir = root.join("LiveApp");
    fs::create_dir_all(&app_dir).expect("mkdir app");
    fs::create_dir_all(&src_dir).expect("mkdir src");
    fs::write(src_dir.join("config.json"), b"{\"ok\":true}").expect("write cfg");

    // Pre-seed stale cache & Player.log inside Storage\Apps\MyApp as if left over from an older version
    let stale_cache = app_dir
        .join("Storage")
        .join("Apps")
        .join("MyApp")
        .join("MyApp")
        .join("img-cache");
    fs::create_dir_all(&stale_cache).expect("mkdir stale cache");
    fs::write(stale_cache.join("old.bin"), b"JUNK").expect("write stale cache");
    fs::write(
        app_dir
            .join("Storage")
            .join("Apps")
            .join("MyApp")
            .join("Player.log"),
        b"LOG",
    )
    .expect("write stale log");

    let mut cfg = AppConfig {
        backup_format: "both".to_string(),
        create_zip_archive: true,
        only_constructive: true,
        items: vec![BackupItem {
            id: "myapp".to_string(),
            name: "MyApp".to_string(),
            item_type: "App".to_string(),
            enabled: true,
            paths: vec![src_dir.to_string_lossy().to_string()],
            ..Default::default()
        }],
        ..Default::default()
    };

    let sum = perform_backup(&mut cfg, &app_dir, |_, _| {}).expect("backup");
    let zip_path = sum.created_archive.expect("zip created");
    let mut za = ZipArchive::new(fs::File::open(&zip_path).expect("open zip")).expect("zip");

    assert!(za.by_name("Apps/MyApp/LiveApp/config.json").is_ok());
    assert!(za.by_name("Apps/MyApp/MyApp/img-cache/old.bin").is_err());
    assert!(za.by_name("Apps/MyApp/Player.log").is_err());

    let _ = fs::remove_dir_all(&root);
}

#[test]
fn perform_backup_deduplicates_legacy_parent_paths_and_excludes_universal_junk() {
    let root = new_temp_env("dedup_and_junk");
    let app_dir = root.join("App");
    let company_dir = root.join("LiveCompany");
    let game_dir = company_dir.join("CoolGame");
    let telemetry_dir = game_dir.join("Telemetry");
    let gpu_cache_dir = game_dir.join("GPUCache");
    fs::create_dir_all(&app_dir).expect("mkdir app");
    fs::create_dir_all(&telemetry_dir).expect("mkdir telemetry");
    fs::create_dir_all(&gpu_cache_dir).expect("mkdir gpucache");

    fs::write(game_dir.join("save.sav"), b"REAL_SAVE").expect("write save");
    fs::write(game_dir.join("runtime.log"), b"LOG").expect("write log");
    fs::write(game_dir.join("pending.tmp"), b"TMP").expect("write tmp");
    fs::write(telemetry_dir.join("events.bin"), b"TEL").expect("write tel");
    fs::write(gpu_cache_dir.join("index"), b"GPU").expect("write gpu");

    let mut cfg = AppConfig {
        backup_format: "both".to_string(),
        create_zip_archive: true,
        items: vec![BackupItem {
            id: "coolgame".to_string(),
            name: "CoolGame".to_string(),
            item_type: "Game".to_string(),
            enabled: true,
            paths: vec![
                company_dir.to_string_lossy().to_string(),
                game_dir.to_string_lossy().to_string(),
            ],
            ..Default::default()
        }],
        ..Default::default()
    };

    let sum = perform_backup(&mut cfg, &app_dir, |_, _| {}).expect("backup");
    assert_eq!(sum.backed_up_count, 1);

    let item_backup = get_storage_root(&cfg, &app_dir)
        .join("Games")
        .join("CoolGame");
    assert!(
        !item_backup.join("LiveCompany").exists(),
        "redundant parent folder must not be backed up"
    );
    assert!(item_backup.join("CoolGame").join("save.sav").is_file());
    assert!(!item_backup.join("CoolGame").join("runtime.log").exists());
    assert!(!item_backup.join("CoolGame").join("pending.tmp").exists());
    assert!(!item_backup.join("CoolGame").join("Telemetry").exists());
    assert!(!item_backup.join("CoolGame").join("GPUCache").exists());

    let zip_path = sum.created_archive.expect("zip created");
    let mut za = ZipArchive::new(fs::File::open(&zip_path).expect("open zip")).expect("zip");
    assert!(za.by_name("Games/CoolGame/CoolGame/save.sav").is_ok());
    assert!(za.by_name("Games/CoolGame/LiveCompany/CoolGame/save.sav").is_err());
    assert!(za.by_name("Games/CoolGame/CoolGame/runtime.log").is_err());
    assert!(za.by_name("Games/CoolGame/CoolGame/Telemetry/events.bin").is_err());

    let _ = fs::remove_dir_all(&root);
}
