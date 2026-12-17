#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]
#![cfg_attr(not(test), deny(clippy::unwrap_used, clippy::expect_used))]

mod background;
mod icons;
mod state;
mod theme;
mod views;

use std::collections::HashSet;
use std::os::windows::process::CommandExt;
use std::path::{Path, PathBuf};
use std::process::Command;
use std::time::{Duration, Instant};

use clearcore_core::backup::{
    has_item_changed_since, parse_local_timestamp, perform_backup, perform_restore,
    requires_admin_for_items,
};
use clearcore_core::config::{
    append_log_line, determine_app_dir, ensure_storage_structure, get_storage_root,
    load_config_from_path, save_config_to_path,
};
use clearcore_core::detector::detect_program_data;
use clearcore_core::i18n::{t, Language};
use clearcore_core::models::{
    normalize_store_key, AppConfig, AppUpdateInfo, BackupItem, RedirectRule, RootFolder,
    CURRENT_VERSION,
};
use clearcore_core::paths::{expand_portable_path, sanitize_file_name};
use clearcore_core::profiles::running_browser_processes_for_item;
use clearcore_core::rclone::{find_rclone_path, get_rclone_remotes, get_rclone_version, sync_cloud};
use clearcore_core::scanner::{scan_games, update_manifest};
use clearcore_core::updater::{check_for_updates, download_and_prepare_update};
use clearcore_win::known_folders::is_system_light_theme;
use clearcore_win::schedule_shutdown::{inspect_system_state, update_tasks, ShutdownBlocker};
use clearcore_win::uac_service::{is_running_as_administrator, launch_elevated};
use clearcore_win::window_chrome::{
    apply_dwm_window_chrome, begin_drag_move, begin_drag_resize, cursor_norm_in_window,
    install_work_area_maximize_hook, trim_working_set, ResizeEdge,
};
use iced::keyboard;
use iced::mouse;
use iced::widget::image::Handle;
use iced::widget::{
    button, column, container, horizontal_space, image, mouse_area, row, shader, stack,
    vertical_space,
};
use iced::{
    window, Alignment, Background, Color, ContentFit, Element, Event, Font, Length, Padding, Size,
    Subscription, Task, Theme,
};

use crate::background::{build_wallpaper_handle, SilkBackgroundState, SilkShaderProgram};
use crate::icons::svg_icon;
use crate::state::{
    format_bytes, CloudStoreKind, ColorField, ConfirmAction, FilterTab, Message, Overlay,
    PromptTarget, ScannerSelectKind, SettingsTab,
};
use crate::theme::{
    hsv_to_rgb, parse_hex_color, primary_button_style, rgb_to_hsv, spinner_ring,
    try_parse_hex_color, win_chrome_btn_style, ThemePalette, THEME_PRESETS,
};
use crate::views::main_view::{view_main, MainViewProps};
use crate::views::overlays::view_overlay;
use crate::views::settings_view::{view_settings, SettingsViewProps};

const CREATE_NO_WINDOW: u32 = 0x0800_0000;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum CliMode {
    Gui,
    ForceBackupNow,
    StartupTrigger,
    ShutdownTrigger,
}

fn parse_cli_mode<'a, I>(args: I) -> CliMode
where
    I: IntoIterator<Item = &'a str>,
{
    let lower: Vec<String> = args.into_iter().map(|s| s.trim().to_ascii_lowercase()).collect();
    if lower.iter().any(|x| x == "--now" || x == "--force-backup") {
        return CliMode::ForceBackupNow;
    }
    if lower
        .iter()
        .any(|x| x == "--shutdown" || x == "--backup-on-shutdown")
    {
        return CliMode::ShutdownTrigger;
    }
    if lower.iter().any(|x| {
        x == "--startup"
            || x == "--logon"
            || x == "--backup-on-start"
            || x == "--silent"
            || x == "--auto"
            || x == "-s"
    }) {
        return CliMode::StartupTrigger;
    }
    CliMode::Gui
}

struct ClearCoreApp {
    cfg: AppConfig,
    lang: Language,
    pal: ThemePalette,
    app_dir: PathBuf,
    config_path: PathBuf,
    log_path: PathBuf,

    filter_tab: FilterTab,
    settings_tab: SettingsTab,
    expanded_cards: HashSet<String>,
    unchanged_ids: HashSet<String>,

    overlay_stack: Vec<Overlay>,
    status_text: String,
    is_busy: bool,
    spinner_phase: f32,
    social_shimmer_t: f32,
    pending_update: Option<AppUpdateInfo>,

    rclone_found_path: Option<String>,
    rclone_version: Option<String>,
    rclone_remotes: Vec<String>,
    rclone_checking: bool,

    win_size: (f32, f32),
    window_minimized: bool,
    window_maximized: bool,
    hwnd_raw: u64,
    last_drag_click: Option<Instant>,
    hook_installed: bool,
    bg_state: SilkBackgroundState,
    wp_handle: Option<Handle>,
    wp_gen: u64,
    theme_dropdown_open: bool,
}

impl ClearCoreApp {
    fn boot() -> (Self, Task<Message>) {
        let app_dir = determine_app_dir();
        let config_path = app_dir.join("config.json");
        let log_path = app_dir.join("backup.log");

        let (cfg, init_status) = match load_config_from_path(&config_path, &app_dir) {
            Ok(mut c) => {
                if let Err(err) = ensure_storage_structure(&c, &app_dir) {
                    let _ = append_log_line(&log_path, &format!("Storage warning: {err}"));
                }
                if let Ok(state) = inspect_system_state(std::env::current_exe().ok().as_deref()) {
                    let changed = c.auto_on_startup != state.has_any_startup_trigger()
                        || c.auto_on_shutdown != state.has_any_shutdown_trigger();
                    c.auto_on_startup = state.has_any_startup_trigger();
                    c.auto_on_shutdown = state.has_any_shutdown_trigger();
                    if changed {
                        let _ = save_config_to_path(&c, &config_path);
                    }
                }
                (c, String::new())
            }
            Err(err) => {
                let _ = append_log_line(&log_path, &format!("Config load error: {err}"));
                let mut c = AppConfig::default();
                c.normalize_and_migrate("{}", &app_dir);
                (c, format!("Config error: {err}"))
            }
        };

        let lang = Language::from_code(&cfg.language);
        let pal = ThemePalette::build(&cfg);
        let bg_state = SilkBackgroundState::new();
        let status_text = if init_status.is_empty() {
            t(lang, "StatusReady").to_string()
        } else {
            init_status
        };

        let mut app = Self {
            cfg,
            lang,
            pal,
            app_dir,
            config_path,
            log_path,
            filter_tab: FilterTab::All,
            settings_tab: SettingsTab::General,
            expanded_cards: HashSet::new(),
            unchanged_ids: HashSet::new(),
            overlay_stack: Vec::new(),
            status_text,
            is_busy: false,
            spinner_phase: 0.0,
            social_shimmer_t: 0.0,
            pending_update: None,
            rclone_found_path: None,
            rclone_version: None,
            rclone_remotes: Vec::new(),
            rclone_checking: true,
            win_size: (1240.0, 840.0),
            window_minimized: false,
            window_maximized: false,
            hwnd_raw: 0,
            last_drag_click: None,
            hook_installed: false,
            bg_state,
            wp_handle: None,
            wp_gen: 0,
            theme_dropdown_open: false,
        };
        app.recompute_unchanged_ids();

        let startup_tasks = vec![
            app.spawn_rclone_probe(),
            app.spawn_update_check(false),
            app.spawn_wallpaper_load(),
            window::get_latest()
                .and_then(window::get_raw_id::<Message>)
                .map(Message::HookWindow),
        ];
        (app, Task::batch(startup_tasks))
    }

    fn title(&self) -> String {
        t(self.lang, "AppTitle").to_string()
    }

    fn theme(&self) -> Theme {
        if self.pal.is_light {
            Theme::Light
        } else {
            Theme::Dark
        }
    }

    fn save_cfg(&self) {
        if let Err(err) = save_config_to_path(&self.cfg, &self.config_path) {
            let _ = append_log_line(&self.log_path, &format!("Ошибка сохранения config.json: {err}"));
        }
    }

    fn refresh_palette(&mut self) {
        self.pal = ThemePalette::build(&self.cfg);
        if self.hwnd_raw != 0 {
            apply_dwm_window_chrome(self.hwnd_raw, !self.pal.is_light);
        }
    }

    fn bg_anim_active(&self) -> bool {
        self.cfg.enable_background_animation
            && !self.window_minimized
            && !self.is_opaque_wallpaper_active()
    }

    fn spinner_active(&self) -> bool {
        !self.window_minimized
            && (self.is_busy
                || self
                    .overlay_stack
                    .iter()
                    .any(|ov| matches!(ov, Overlay::Scanner { scanning: true, .. })))
    }

    fn settings_open_and_visible(&self) -> bool {
        !self.window_minimized
            && self
                .overlay_stack
                .iter()
                .any(|ov| matches!(ov, Overlay::Settings))
    }

    fn is_opaque_wallpaper_active(&self) -> bool {
        if self.wp_handle.is_none() {
            return false;
        }
        let in_settings = matches!(self.overlay_stack.last(), Some(Overlay::Settings));
        if in_settings && self.cfg.wallpaper_show_on == "main" {
            return false;
        }
        let vis = if in_settings {
            self.cfg.wallpaper_settings_opacity
        } else {
            self.cfg.wallpaper_opacity
        };
        vis >= 100
    }

    fn spawn_wallpaper_load(&mut self) -> Task<Message> {
        self.wp_gen = self.wp_gen.wrapping_add(1);
        let gen = self.wp_gen;
        let path = self.cfg.wallpaper_path.clone();
        if path.trim().is_empty() {
            self.wp_handle = None;
            return Task::none();
        }
        let effect = self.cfg.wallpaper_effect.clone();
        let blur_px = self.cfg.wallpaper_blur;
        let smooth_fade = self.cfg.wallpaper_smooth_fade;

        Task::perform(
            async move {
                tokio::task::spawn_blocking(move || {
                    build_wallpaper_handle(&path, &effect, blur_px, smooth_fade)
                })
                .await
                .ok()
                .flatten()
            },
            move |handle| Message::WallpaperLoaded(gen, handle),
        )
    }

    fn recompute_unchanged_ids(&mut self) {
        self.unchanged_ids.clear();
        for it in &self.cfg.items {
            if let Some(ref ts) = it.last_backup {
                if let Some(dt) = parse_local_timestamp(ts) {
                    if !has_item_changed_since(it, &self.cfg, dt) {
                        self.unchanged_ids.insert(it.id.clone());
                    }
                }
            }
        }
    }

    fn spawn_rclone_probe(&self) -> Task<Message> {
        let cfg = self.cfg.clone();
        let app_dir = self.app_dir.clone();
        Task::perform(
            async move {
                let res = tokio::task::spawn_blocking(move || {
                    let found = find_rclone_path(&cfg, &app_dir);
                    match found {
                        Some(p) => {
                            let ver = get_rclone_version(&p);
                            let remotes = get_rclone_remotes(&p);
                            (Some(p.to_string_lossy().to_string()), ver, remotes)
                        }
                        None => (None, None, Vec::new()),
                    }
                })
                .await;
                res.unwrap_or((None, None, Vec::new()))
            },
            |(found_path, version, remotes)| Message::RcloneStatusLoaded {
                found_path,
                version,
                remotes,
            },
        )
    }

    fn spawn_update_check(&self, manual: bool) -> Task<Message> {
        if !manual && !self.cfg.auto_check_updates {
            return Task::none();
        }
        Task::perform(
            async move {
                tokio::task::spawn_blocking(check_for_updates)
                    .await
                    .unwrap_or_default()
            },
            move |info| Message::UpdatesChecked { info, manual },
        )
    }

    fn update(&mut self, msg: Message) -> Task<Message> {
        match msg {
            Message::NoOp => Task::none(),

            Message::TickBackground => {
                if self.bg_anim_active() {
                    self.bg_state.set_mouse_norm(cursor_norm_in_window(self.hwnd_raw));
                    self.bg_state.tick();
                }
                Task::none()
            }

            Message::TickSpinner => {
                if self.spinner_active() {
                    self.spinner_phase = (self.spinner_phase + 0.15) % std::f32::consts::TAU;
                }
                Task::none()
            }

            Message::TickSocialShimmer(dt) => {
                if self.settings_open_and_visible() {
                    self.social_shimmer_t = (self.social_shimmer_t + dt) % 7.0;
                }
                Task::none()
            }

            Message::WindowResized(w, h) => {
                if w <= 1.0 || h <= 1.0 {
                    self.window_minimized = true;
                    Task::none()
                } else {
                    self.window_minimized = false;
                    self.win_size = (w, h);
                    let mut tasks = vec![window::get_latest()
                        .and_then(window::get_maximized)
                        .map(Message::WindowMaximizedState)];
                    if !self.hook_installed {
                        tasks.push(
                            window::get_latest()
                                .and_then(window::get_raw_id::<Message>)
                                .map(Message::HookWindow),
                        );
                    }
                    Task::batch(tasks)
                }
            }

            Message::WindowMaximizedState(maxed) => {
                self.window_maximized = maxed;
                Task::none()
            }

            Message::HookWindow(raw_id) => {
                if raw_id != 0 {
                    self.hwnd_raw = raw_id;
                    install_work_area_maximize_hook(raw_id);
                    apply_dwm_window_chrome(raw_id, !self.pal.is_light);
                    trim_working_set();
                    self.hook_installed = true;
                }
                Task::none()
            }

            Message::DragStripPressed => {
                let now = Instant::now();
                let is_double = self
                    .last_drag_click
                    .is_some_and(|prev| now.duration_since(prev) <= Duration::from_millis(350));
                if is_double {
                    self.last_drag_click = None;
                    window::get_latest().and_then(|id| {
                        window::toggle_maximize(id)
                            .chain(window::get_maximized(id).map(Message::WindowMaximizedState))
                    })
                } else {
                    self.last_drag_click = Some(now);
                    if self.window_maximized {
                        Task::none()
                    } else if self.hwnd_raw != 0 {
                        begin_drag_move(self.hwnd_raw);
                        Task::none()
                    } else {
                        window::get_latest().and_then(window::drag)
                    }
                }
            }

            Message::MinimizeWindow => {
                window::get_latest().and_then(|id| window::minimize(id, true))
            }

            Message::ToggleMaximizeWindow => window::get_latest().and_then(|id| {
                window::toggle_maximize(id)
                    .chain(window::get_maximized(id).map(Message::WindowMaximizedState))
            }),

            Message::CloseWindow => window::get_latest().and_then(window::close),

            Message::StartResize(edge) => {
                if self.window_maximized {
                    Task::none()
                } else if self.hwnd_raw != 0 {
                    begin_drag_resize(self.hwnd_raw, edge);
                    Task::none()
                } else {
                    window::get_latest()
                        .and_then(window::get_raw_id::<Message>)
                        .map(move |raw_id| Message::PerformResize(raw_id, edge))
                }
            }

            Message::PerformResize(raw_id, edge) => {
                begin_drag_resize(raw_id, edge);
                Task::none()
            }

            Message::FileDropped(path) => {
                if matches!(self.overlay_stack.last(), Some(Overlay::AddProgram { .. })) {
                    let lang = self.lang;
                    let p_str = path.to_string_lossy().to_string();
                    return Task::perform(
                        async move {
                            tokio::task::spawn_blocking(move || detect_program_data(&p_str, lang))
                                .await
                                .unwrap_or_default()
                        },
                        Message::AddProgDetectionReady,
                    );
                }
                Task::none()
            }

            Message::EscapePressed | Message::CloseOverlay => {
                self.theme_dropdown_open = false;
                self.overlay_stack.pop();
                Task::none()
            }

            Message::SetFilterTab(tab) => {
                self.filter_tab = tab;
                Task::none()
            }

            Message::ToggleCardExpand(id) => {
                if !self.expanded_cards.remove(&id) {
                    self.expanded_cards.insert(id);
                }
                Task::none()
            }

            Message::ToggleItemEnabled(id, enabled) => {
                if let Some(it) = self.cfg.items.iter_mut().find(|x| x.id == id) {
                    it.enabled = enabled;
                    self.save_cfg();
                }
                Task::none()
            }

            Message::DeleteItemRequested(id) => {
                if let Some(it) = self.cfg.items.iter().find(|x| x.id == id) {
                    let body = t(self.lang, "CardDeleteConfirm").replace("{0}", &it.name);
                    self.overlay_stack.push(Overlay::Confirm {
                        title: t(self.lang, "CardDeleteTitle").to_string(),
                        body,
                        action: ConfirmAction::DeleteItem(id),
                    });
                }
                Task::none()
            }

            Message::ConfirmActionProceed(action) => {
                self.overlay_stack.pop();
                match action {
                    ConfirmAction::BackupNow => self.update(Message::RunBackupStart),
                    ConfirmAction::DeleteItem(id) => {
                        self.cfg.items.retain(|x| x.id != id);
                        self.save_cfg();
                        Task::none()
                    }
                    ConfirmAction::ElevateAdminForTasks => {
                        if let Ok(exe) = std::env::current_exe() {
                            if let Err(err) = launch_elevated(&exe, None) {
                                self.overlay_stack.push(Overlay::Alert {
                                    title: t(self.lang, "TaskErrorTitle").to_string(),
                                    body: err.to_string(),
                                    is_error: true,
                                });
                            } else {
                                return iced::exit();
                            }
                        }
                        Task::none()
                    }
                    ConfirmAction::ApplyUpdate(url) => {
                        self.is_busy = true;
                        Task::perform(
                            async move {
                                tokio::task::spawn_blocking(move || download_and_prepare_update(&url))
                                    .await
                                    .unwrap_or_else(|e| Err(e.to_string()))
                            },
                            Message::UpdateApplyFinished,
                        )
                    }
                }
            }

            Message::UpdateApplyFinished(res) => {
                self.is_busy = false;
                match res {
                    Ok(bat) => {
                        let _ = Command::new("cmd.exe")
                            .creation_flags(CREATE_NO_WINDOW)
                            .args(["/C", &bat.to_string_lossy()])
                            .spawn();
                        return iced::exit();
                    }
                    Err(e) => {
                        self.overlay_stack.push(Overlay::Alert {
                            title: "ClearCore Update".to_string(),
                            body: e,
                            is_error: true,
                        });
                    }
                }
                Task::none()
            }

            Message::OpenBackupDir(id) => {
                if let Some(it) = self.cfg.items.iter().find(|x| x.id == id) {
                    let dir = get_storage_root(&self.cfg, &self.app_dir)
                        .join(format!("{}s", it.item_type))
                        .join(sanitize_file_name(&it.name));
                    let _ = std::fs::create_dir_all(&dir);
                    let _ = Command::new("explorer.exe").arg(&dir).spawn();
                }
                Task::none()
            }

            Message::OpenLiveDir(id) => {
                if let Some(it) = self.cfg.items.iter().find(|x| x.id == id) {
                    if let Some(raw) = it.paths.first() {
                        let exp = expand_portable_path(raw);
                        let target = if Path::new(&exp).is_file() {
                            Path::new(&exp)
                                .parent()
                                .map(|p| p.to_path_buf())
                                .unwrap_or_else(|| PathBuf::from(&exp))
                        } else {
                            PathBuf::from(&exp)
                        };
                        if target.exists() {
                            let _ = Command::new("explorer.exe").arg(&target).spawn();
                        } else {
                            let body = if self.lang == Language::En {
                                format!("Folder does not exist on disk yet:\n{}", target.display())
                            } else {
                                format!("Папка пока не существует на диске:\n{}", target.display())
                            };
                            self.overlay_stack.push(Overlay::Alert {
                                title: it.name.clone(),
                                body,
                                is_error: false,
                            });
                        }
                    } else {
                        let body = t(self.lang, "CardOnlyRegistryNote").to_string();
                        self.overlay_stack.push(Overlay::Alert {
                            title: it.name.clone(),
                            body,
                            is_error: false,
                        });
                    }
                }
                Task::none()
            }

            Message::OpenStorageRoot => {
                let root = get_storage_root(&self.cfg, &self.app_dir);
                if let Err(err) = clearcore_win::fs_win::is_directory_writable(&root) {
                    self.overlay_stack.push(Overlay::Alert {
                        title: t(self.lang, "StorageNotWritableTitle").to_string(),
                        body: t(self.lang, "StorageNotWritableMsg")
                            .replace("{0}", &root.to_string_lossy())
                            .replace("{1}", &err.to_string()),
                        is_error: true,
                    });
                } else {
                    let _ = Command::new("explorer.exe").arg(&root).spawn();
                }
                Task::none()
            }

            Message::OpenUrl(url) => {
                let _ = Command::new("cmd.exe")
                    .creation_flags(CREATE_NO_WINDOW)
                    .args(["/C", "start", "", &url])
                    .spawn();
                Task::none()
            }

            Message::OpenSettings(tab) => {
                self.settings_tab = tab;
                self.social_shimmer_t = 0.0;
                self.overlay_stack.clear();
                self.overlay_stack.push(Overlay::Settings);
                self.spawn_rclone_probe()
            }

            Message::SwitchSettingsTab(tab) => {
                self.theme_dropdown_open = false;
                self.settings_tab = tab;
                Task::none()
            }

            Message::ShowInfo(title, body) => {
                self.overlay_stack.push(Overlay::Info { title, body });
                Task::none()
            }

            Message::RequestBackupNow => {
                self.overlay_stack.push(Overlay::Confirm {
                    title: t(self.lang, "ConfirmBackupNowTitle").to_string(),
                    body: t(self.lang, "ConfirmBackupNowMsg").to_string(),
                    action: ConfirmAction::BackupNow,
                });
                Task::none()
            }

            Message::RunBackupStart => {
                if self.is_busy {
                    return Task::none();
                }
                self.is_busy = true;
                self.status_text = t(self.lang, "StatusBackingUp").to_string();
                let mut cfg_clone = self.cfg.clone();
                let app_dir = self.app_dir.clone();
                Task::perform(
                    async move {
                        tokio::task::spawn_blocking(move || {
                            let sum = perform_backup(&mut cfg_clone, &app_dir, |_, _| {})
                                .map_err(|e| e.to_string())?;
                            Ok((cfg_clone, sum.backed_up_count, sum.total_bytes))
                        })
                        .await
                        .unwrap_or_else(|e| Err(e.to_string()))
                    },
                    Message::BackupFinished,
                )
            }

            Message::BackupFinished(res) => {
                self.is_busy = false;
                match res {
                    Ok((new_cfg, count, bytes)) => {
                        self.cfg = new_cfg;
                        self.recompute_unchanged_ids();
                        let summary_str = if count == 0 {
                            if self.lang == Language::En {
                                "Backup completed. No active items were backed up.".to_string()
                            } else {
                                "Резервное копирование завершено. Нет активных элементов для копирования.".to_string()
                            }
                        } else if self.lang == Language::En {
                            format!(
                                "Backup completed! Items backed up: {count} ({})",
                                format_bytes(bytes)
                            )
                        } else {
                            format!(
                                "Резервное копирование завершено! Элементов: {count} ({})",
                                format_bytes(bytes)
                            )
                        };
                        self.status_text = format!(
                            "{} ({count}, {})",
                            t(self.lang, "StatusDone"),
                            format_bytes(bytes)
                        );
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "StatusDone").to_string(),
                            body: summary_str,
                            is_error: false,
                        });
                    }
                    Err(err) => {
                        self.status_text = err.clone();
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "StorageNotWritableTitle").to_string(),
                            body: err,
                            is_error: true,
                        });
                    }
                }
                Task::none()
            }

            // Restore
            Message::OpenRestore => {
                let selected_ids: HashSet<String> =
                    self.cfg.items.iter().map(|i| i.id.clone()).collect();
                let uac_needed = !is_running_as_administrator().unwrap_or(false)
                    && requires_admin_for_items(self.cfg.items.iter(), true);
                let mut running = Vec::new();
                for it in &self.cfg.items {
                    for proc_name in running_browser_processes_for_item(it) {
                        if !running.contains(&proc_name) {
                            running.push(proc_name);
                        }
                    }
                }
                self.overlay_stack.push(Overlay::Restore {
                    selected_ids,
                    uac_needed,
                    running_browsers: running,
                });
                Task::none()
            }

            Message::ToggleRestoreItem(id, checked) => {
                if let Some(Overlay::Restore {
                    selected_ids,
                    uac_needed,
                    running_browsers,
                }) = self.overlay_stack.last_mut()
                {
                    if checked {
                        selected_ids.insert(id);
                    } else {
                        selected_ids.remove(&id);
                    }
                    let sel_items: Vec<&BackupItem> = self
                        .cfg
                        .items
                        .iter()
                        .filter(|x| selected_ids.contains(&x.id))
                        .collect();
                    *uac_needed = !is_running_as_administrator().unwrap_or(false)
                        && requires_admin_for_items(sel_items.iter().copied(), true);
                    running_browsers.clear();
                    for it in sel_items {
                        for p in running_browser_processes_for_item(it) {
                            if !running_browsers.contains(&p) {
                                running_browsers.push(p);
                            }
                        }
                    }
                }
                Task::none()
            }

            Message::RestoreSelectAll(all) => {
                if let Some(Overlay::Restore {
                    selected_ids,
                    uac_needed,
                    running_browsers,
                }) = self.overlay_stack.last_mut()
                {
                    if all {
                        *selected_ids = self.cfg.items.iter().map(|i| i.id.clone()).collect();
                    } else {
                        selected_ids.clear();
                    }
                    let sel_items: Vec<&BackupItem> = self
                        .cfg
                        .items
                        .iter()
                        .filter(|x| selected_ids.contains(&x.id))
                        .collect();
                    *uac_needed = !is_running_as_administrator().unwrap_or(false)
                        && requires_admin_for_items(sel_items.iter().copied(), true);
                    running_browsers.clear();
                    for it in sel_items {
                        for p in running_browser_processes_for_item(it) {
                            if !running_browsers.contains(&p) {
                                running_browsers.push(p);
                            }
                        }
                    }
                }
                Task::none()
            }

            Message::RunRestoreStart => {
                let ids: Vec<String> = match self.overlay_stack.last() {
                    Some(Overlay::Restore { selected_ids, .. }) => {
                        selected_ids.iter().cloned().collect()
                    }
                    _ => Vec::new(),
                };
                if ids.is_empty() || self.is_busy {
                    return Task::none();
                }
                self.is_busy = true;
                let cfg_clone = self.cfg.clone();
                let app_dir = self.app_dir.clone();
                Task::perform(
                    async move {
                        tokio::task::spawn_blocking(move || {
                            perform_restore(&cfg_clone, &app_dir, &ids, |_, _| {})
                                .map_err(|e| e.to_string())
                        })
                        .await
                        .unwrap_or_else(|e| Err(e.to_string()))
                    },
                    Message::RestoreFinished,
                )
            }

            Message::RestoreFinished(res) => {
                self.is_busy = false;
                self.overlay_stack.pop();
                match res {
                    Ok(cnt) => {
                        let msg = if self.lang == Language::En {
                            format!("Restore completed successfully! Restored: {cnt}")
                        } else {
                            format!("Восстановление успешно завершено! Элементов: {cnt}")
                        };
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "StatusDone").to_string(),
                            body: msg,
                            is_error: false,
                        });
                    }
                    Err(e) => {
                        self.overlay_stack.push(Overlay::Alert {
                            title: "Error".to_string(),
                            body: e,
                            is_error: true,
                        });
                    }
                }
                Task::none()
            }

            // Scanner
            Message::OpenScanner => {
                self.overlay_stack.push(Overlay::Scanner {
                    scanning: true,
                    search: String::new(),
                    results: Vec::new(),
                });
                let cfg_clone = self.cfg.clone();
                let app_dir = self.app_dir.clone();
                Task::perform(
                    async move {
                        tokio::task::spawn_blocking(move || scan_games(&cfg_clone, &app_dir))
                            .await
                            .unwrap_or_default()
                    },
                    Message::ScanGamesFinished,
                )
            }

            Message::ScanGamesFinished(games) => {
                if let Some(Overlay::Scanner {
                    scanning, results, ..
                }) = self.overlay_stack.last_mut()
                {
                    *scanning = false;
                    *results = games;
                }
                Task::none()
            }

            Message::ScannerSearchChanged(s) => {
                if let Some(Overlay::Scanner { search, .. }) = self.overlay_stack.last_mut() {
                    *search = s;
                }
                Task::none()
            }

            Message::ToggleScannedGame(id, checked) => {
                if let Some(Overlay::Scanner { results, .. }) = self.overlay_stack.last_mut() {
                    if let Some(g) = results.iter_mut().find(|x| x.id == id) {
                        g.is_selected = checked;
                    }
                }
                Task::none()
            }

            Message::ScannerSelectMode(kind) => {
                if let Some(Overlay::Scanner { results, .. }) = self.overlay_stack.last_mut() {
                    for g in results.iter_mut() {
                        g.is_selected = match kind {
                            ScannerSelectKind::All => true,
                            ScannerSelectKind::None => false,
                            ScannerSelectKind::NewOnly => !g.already_added,
                        };
                    }
                }
                Task::none()
            }

            Message::AddSelectedScannedGames => {
                let mut added = 0usize;
                if let Some(Overlay::Scanner { results, .. }) = self.overlay_stack.last() {
                    for g in results {
                        if !g.is_selected {
                            continue;
                        }
                        if self.cfg.items.iter().any(|it| it.id == g.id) {
                            continue;
                        }
                        self.cfg.items.push(BackupItem {
                            id: g.id.clone(),
                            name: g.name.clone(),
                            item_type: "Game".to_string(),
                            enabled: true,
                            description: None,
                            paths: g.paths.clone(),
                            registry_keys: g.registry_keys.clone(),
                            last_backup: None,
                            last_size: g.total_bytes,
                            cloud_stores: g.cloud_stores.clone(),
                        });
                        added += 1;
                    }
                }
                if added > 0 {
                    self.save_cfg();
                }
                self.overlay_stack.pop();
                Task::none()
            }

            // Add Program
            Message::OpenAddProgram => {
                self.overlay_stack.push(Overlay::AddProgram {
                    name: String::new(),
                    is_game: false,
                    paths: vec![String::new()],
                    registry_keys: vec![String::new()],
                    description: String::new(),
                    status_msg: String::new(),
                });
                Task::none()
            }

            Message::AddProgPickFile => {
                if let Some(file) = rfd::FileDialog::new()
                    .add_filter("Programs / Shortcuts", &["exe", "lnk"])
                    .pick_file()
                {
                    let lang = self.lang;
                    let p_str = file.to_string_lossy().to_string();
                    return Task::perform(
                        async move {
                            tokio::task::spawn_blocking(move || detect_program_data(&p_str, lang))
                                .await
                                .unwrap_or_default()
                        },
                        Message::AddProgDetectionReady,
                    );
                }
                Task::none()
            }

            Message::AddProgPickFolder => {
                if let Some(dir) = rfd::FileDialog::new().pick_folder() {
                    if let Some(Overlay::AddProgram { paths, .. }) = self.overlay_stack.last_mut() {
                        let s = dir.to_string_lossy().to_string();
                        if paths.len() == 1 && paths[0].trim().is_empty() {
                            paths[0] = s;
                        } else {
                            paths.push(s);
                        }
                    }
                }
                Task::none()
            }

            Message::AddProgDetectionReady(det) => {
                if let Some(Overlay::AddProgram {
                    name,
                    is_game,
                    paths,
                    registry_keys,
                    description,
                    status_msg,
                }) = self.overlay_stack.last_mut()
                {
                    if !det.suggested_name.is_empty() {
                        *name = det.suggested_name;
                    }
                    *is_game = det.suggested_type.eq_ignore_ascii_case("Game");
                    *paths = if det.paths.is_empty() {
                        vec![String::new()]
                    } else {
                        det.paths
                    };
                    *registry_keys = if det.registry_keys.is_empty() {
                        vec![String::new()]
                    } else {
                        det.registry_keys
                    };
                    *description = det.suggested_description;
                    *status_msg = det.status_message;
                }
                Task::none()
            }

            Message::AddProgNameChanged(v) => {
                if let Some(Overlay::AddProgram { name, .. }) = self.overlay_stack.last_mut() {
                    *name = v;
                }
                Task::none()
            }
            Message::AddProgTypeChanged(g) => {
                if let Some(Overlay::AddProgram { is_game, .. }) = self.overlay_stack.last_mut() {
                    *is_game = g;
                }
                Task::none()
            }
            Message::AddProgPathChanged(idx, v) => {
                if let Some(Overlay::AddProgram { paths, .. }) = self.overlay_stack.last_mut() {
                    if let Some(slot) = paths.get_mut(idx) {
                        *slot = v;
                    }
                }
                Task::none()
            }
            Message::AddProgAddPathRow => {
                if let Some(Overlay::AddProgram { paths, .. }) = self.overlay_stack.last_mut() {
                    paths.push(String::new());
                }
                Task::none()
            }
            Message::AddProgRemovePathRow(idx) => {
                if let Some(Overlay::AddProgram { paths, .. }) = self.overlay_stack.last_mut() {
                    if paths.len() <= 1 {
                        if let Some(first) = paths.first_mut() {
                            first.clear();
                        }
                    } else if idx < paths.len() {
                        paths.remove(idx);
                    }
                }
                Task::none()
            }
            Message::AddProgRegistryChanged(idx, v) => {
                if let Some(Overlay::AddProgram { registry_keys, .. }) =
                    self.overlay_stack.last_mut()
                {
                    if let Some(slot) = registry_keys.get_mut(idx) {
                        *slot = v;
                    }
                }
                Task::none()
            }
            Message::AddProgAddRegistryRow => {
                if let Some(Overlay::AddProgram { registry_keys, .. }) =
                    self.overlay_stack.last_mut()
                {
                    registry_keys.push(String::new());
                }
                Task::none()
            }
            Message::AddProgRemoveRegistryRow(idx) => {
                if let Some(Overlay::AddProgram { registry_keys, .. }) =
                    self.overlay_stack.last_mut()
                {
                    if registry_keys.len() <= 1 {
                        if let Some(first) = registry_keys.first_mut() {
                            first.clear();
                        }
                    } else if idx < registry_keys.len() {
                        registry_keys.remove(idx);
                    }
                }
                Task::none()
            }
            Message::AddProgDescChanged(v) => {
                if let Some(Overlay::AddProgram { description, .. }) = self.overlay_stack.last_mut()
                {
                    *description = v;
                }
                Task::none()
            }

            Message::AddProgSave => {
                let valid_entry = if let Some(Overlay::AddProgram {
                    name,
                    is_game,
                    paths,
                    registry_keys,
                    description,
                    ..
                }) = self.overlay_stack.last()
                {
                    let clean_name = name.trim().to_string();
                    let collected_paths: Vec<String> = paths
                        .iter()
                        .flat_map(|row| row.split([';', '\n']))
                        .map(str::trim)
                        .filter(|s| !s.is_empty())
                        .map(str::to_string)
                        .collect();
                    let regs: Vec<String> = registry_keys
                        .iter()
                        .flat_map(|row| row.split([';', '\n']))
                        .map(str::trim)
                        .filter(|s| !s.is_empty())
                        .map(str::to_string)
                        .collect();

                    if !clean_name.is_empty() && (!collected_paths.is_empty() || !regs.is_empty()) {
                        Some(BackupItem {
                            name: clean_name,
                            item_type: if *is_game { "Game" } else { "App" }.to_string(),
                            enabled: true,
                            description: if description.trim().is_empty() {
                                None
                            } else {
                                Some(description.trim().to_string())
                            },
                            paths: collected_paths,
                            registry_keys: regs,
                            last_backup: None,
                            last_size: 0,
                            cloud_stores: Vec::new(),
                            ..Default::default()
                        })
                    } else {
                        None
                    }
                } else {
                    None
                };

                if let Some(item) = valid_entry {
                    self.cfg.items.push(item);
                    self.save_cfg();
                    self.overlay_stack.pop();
                } else if let Some(Overlay::AddProgram { status_msg, .. }) =
                    self.overlay_stack.last_mut()
                {
                    *status_msg = if self.lang == Language::En {
                        "Enter a name and at least one path or registry key.".to_string()
                    } else {
                        "Укажите название и хотя бы один путь или ветку реестра.".to_string()
                    };
                }
                Task::none()
            }

            // General settings
            Message::SetLanguage(l) => {
                self.lang = l;
                self.cfg.language = l.as_code().to_string();
                self.save_cfg();
                Task::none()
            }

            Message::ToggleAutoUpdates(v) => {
                self.cfg.auto_check_updates = v;
                self.save_cfg();
                Task::none()
            }

            Message::CheckUpdatesNow => self.spawn_update_check(true),

            Message::UpdatesChecked { info, manual } => {
                if info.update_available {
                    let dl_url = info.download_url.clone();
                    let latest = info.latest_version.clone();
                    self.pending_update = Some(info);
                    if manual {
                        let body = if self.lang == Language::En {
                            format!("Download and install ClearCore v{latest} now?")
                        } else {
                            format!("Скачать и установить обновление ClearCore v{latest} сейчас?")
                        };
                        self.overlay_stack.push(Overlay::Confirm {
                            title: "ClearCore Update".to_string(),
                            body,
                            action: ConfirmAction::ApplyUpdate(dl_url),
                        });
                    }
                } else if manual && info.check_succeeded {
                    let body = if self.lang == Language::En {
                        format!("You are using the latest version: v{CURRENT_VERSION}")
                    } else {
                        format!("У вас установлена актуальная версия: v{CURRENT_VERSION}")
                    };
                    self.overlay_stack.push(Overlay::Alert {
                        title: t(self.lang, "AutoCheckUpdates").to_string(),
                        body,
                        is_error: false,
                    });
                } else if manual && !info.check_succeeded {
                    let body = if info.error_message.trim().is_empty() {
                        if self.lang == Language::En {
                            "Failed to check for updates. Check your internet connection."
                                .to_string()
                        } else {
                            "Не удалось проверить обновления. Проверьте подключение к интернету."
                                .to_string()
                        }
                    } else if self.lang == Language::En {
                        format!("Failed to check for updates:\n{}", info.error_message)
                    } else {
                        format!("Не удалось проверить обновления:\n{}", info.error_message)
                    };
                    self.overlay_stack.push(Overlay::Alert {
                        title: t(self.lang, "AutoCheckUpdates").to_string(),
                        body,
                        is_error: true,
                    });
                }
                Task::none()
            }

            Message::ApplyPendingUpdate => {
                if let Some(ref upd) = self.pending_update {
                    let url = upd.download_url.clone();
                    let body = if self.lang == Language::En {
                        format!("Download and install ClearCore v{} now?", upd.latest_version)
                    } else {
                        format!("Скачать и установить обновление ClearCore v{} сейчас?", upd.latest_version)
                    };
                    self.overlay_stack.push(Overlay::Confirm {
                        title: "ClearCore Update".to_string(),
                        body,
                        action: ConfirmAction::ApplyUpdate(url),
                    });
                }
                Task::none()
            }

            Message::ToggleBgAnim(v) => {
                self.cfg.enable_background_animation = v;
                self.save_cfg();
                Task::none()
            }

            Message::ToggleOverrideThreads(v) => {
                self.cfg.override_max_threads = v;
                self.save_cfg();
                Task::none()
            }

            Message::ToggleExcludeScreenshots(v) => {
                self.cfg.exclude_store_screenshots = v;
                self.save_cfg();
                Task::none()
            }

            Message::ToggleShowDeselected(v) => {
                self.cfg.show_deselected_games = v;
                self.save_cfg();
                Task::none()
            }

            Message::ToggleShowUnchanged(v) => {
                self.cfg.show_unchanged_games = v;
                self.save_cfg();
                Task::none()
            }

            Message::ToggleShowUnscanned(v) => {
                self.cfg.show_unscanned_games = v;
                self.save_cfg();
                Task::none()
            }

            Message::ToggleCloudExclude(store, v) => {
                match store {
                    CloudStoreKind::Epic => self.cfg.cloud_exclude_epic = v,
                    CloudStoreKind::Gog => self.cfg.cloud_exclude_gog = v,
                    CloudStoreKind::Origin => self.cfg.cloud_exclude_origin = v,
                    CloudStoreKind::Steam => self.cfg.cloud_exclude_steam = v,
                    CloudStoreKind::Uplay => self.cfg.cloud_exclude_uplay = v,
                }
                self.save_cfg();
                Task::none()
            }

            Message::AdjustFullLimit(delta) => {
                self.cfg.max_zip_archives_to_keep =
                    (self.cfg.max_zip_archives_to_keep + delta).clamp(1, 30);
                self.save_cfg();
                Task::none()
            }

            Message::AdjustDiffLimit(delta) => {
                self.cfg.differential_limit = (self.cfg.differential_limit + delta).clamp(0, 10);
                self.save_cfg();
                Task::none()
            }

            Message::SetBackupFormat(fmt) => {
                self.cfg.backup_format = fmt.clone();
                self.cfg.create_zip_archive = fmt != "simple";
                self.save_cfg();
                Task::none()
            }

            Message::ToggleAutoStartup(desired) => {
                let cur_shutdown = self.cfg.auto_on_shutdown;
                let exe = std::env::current_exe().unwrap_or_else(|_| self.app_dir.join("ClearCore.exe"));
                Task::perform(
                    async move {
                        tokio::task::spawn_blocking(move || {
                            let res = update_tasks(&exe, desired, cur_shutdown);
                            Ok((
                                res.effective_startup_enabled,
                                res.effective_shutdown_enabled,
                                res.access_denied,
                                res.errors,
                            ))
                        })
                        .await
                        .unwrap_or_else(|e| Err(e.to_string()))
                    },
                    Message::TasksSyncFinished,
                )
            }

            Message::ToggleAutoShutdown(desired) => {
                let cur_startup = self.cfg.auto_on_startup;
                let exe = std::env::current_exe().unwrap_or_else(|_| self.app_dir.join("ClearCore.exe"));
                Task::perform(
                    async move {
                        tokio::task::spawn_blocking(move || {
                            let res = update_tasks(&exe, cur_startup, desired);
                            Ok((
                                res.effective_startup_enabled,
                                res.effective_shutdown_enabled,
                                res.access_denied,
                                res.errors,
                            ))
                        })
                        .await
                        .unwrap_or_else(|e| Err(e.to_string()))
                    },
                    Message::TasksSyncFinished,
                )
            }

            Message::TasksSyncFinished(res) => {
                match res {
                    Ok((eff_start, eff_shut, denied, errors)) => {
                        self.cfg.auto_on_startup = eff_start;
                        self.cfg.auto_on_shutdown = eff_shut;
                        self.save_cfg();
                        if !errors.is_empty() {
                            if denied {
                                self.overlay_stack.push(Overlay::Confirm {
                                    title: t(self.lang, "TaskAdminRequiredTitle").to_string(),
                                    body: t(self.lang, "TaskAdminRequiredPrompt").to_string(),
                                    action: ConfirmAction::ElevateAdminForTasks,
                                });
                            } else {
                                self.overlay_stack.push(Overlay::Alert {
                                    title: t(self.lang, "TaskErrorTitle").to_string(),
                                    body: errors.join("\n"),
                                    is_error: true,
                                });
                            }
                        }
                    }
                    Err(e) => {
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "TaskErrorTitle").to_string(),
                            body: e,
                            is_error: true,
                        });
                    }
                }
                Task::none()
            }

            Message::ToggleOnlyConstructive(v) => {
                self.cfg.only_constructive = v;
                self.save_cfg();
                Task::none()
            }

            Message::ToggleLightMods(v) => {
                self.cfg.light_mods_mode = v;
                self.save_cfg();
                Task::none()
            }

            Message::BackupFolderChanged(v) => {
                self.cfg.backup_folder = v;
                self.save_cfg();
                Task::none()
            }

            Message::BrowseBackupFolder => {
                if let Some(dir) = rfd::FileDialog::new().pick_folder() {
                    if let Err(err) = clearcore_win::fs_win::is_directory_writable(&dir) {
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "StorageNotWritableTitle").to_string(),
                            body: t(self.lang, "StorageNotWritableMsg")
                                .replace("{0}", &dir.to_string_lossy())
                                .replace("{1}", &err.to_string()),
                            is_error: true,
                        });
                    } else {
                        self.cfg.backup_folder = dir.to_string_lossy().to_string();
                        self.save_cfg();
                    }
                }
                Task::none()
            }

            Message::ManifestUrlChanged(v) => {
                self.cfg.manifest_url = v;
                self.save_cfg();
                Task::none()
            }

            Message::UpdateManifestNow => {
                if self.is_busy {
                    return Task::none();
                }
                self.is_busy = true;
                let mut cfg_clone = self.cfg.clone();
                let app_dir = self.app_dir.clone();
                let log_path = self.log_path.clone();
                let lang = self.lang;
                Task::perform(
                    async move {
                        tokio::task::spawn_blocking(move || {
                            let res = update_manifest(&mut cfg_clone, &app_dir, &log_path, lang)
                                .map_err(|e| e.to_string());
                            (Some(cfg_clone), res)
                        })
                        .await
                        .unwrap_or_else(|e| (None, Err(e.to_string())))
                    },
                    |(cfg_opt, res)| Message::ManifestUpdated(cfg_opt, res),
                )
            }

            Message::ManifestUpdated(cfg_opt, res) => {
                self.is_busy = false;
                match res {
                    Ok(()) => {
                        if let Some(new_cfg) = cfg_opt {
                            self.cfg = new_cfg;
                        }
                        let ok_msg = if self.lang == Language::En {
                            "Game database updated successfully."
                        } else {
                            "База игр успешно обновлена."
                        };
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "SectionManifest").to_string(),
                            body: ok_msg.to_string(),
                            is_error: false,
                        });
                    }
                    Err(e) => {
                        if let Some(new_cfg) = cfg_opt {
                            self.cfg.manifest_last_checked = new_cfg.manifest_last_checked;
                        }
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "SectionManifest").to_string(),
                            body: t(self.lang, "ManifestInvalidMsg").replace("{0}", &e),
                            is_error: true,
                        });
                    }
                }
                Task::none()
            }

            // Rclone
            Message::RclonePathChanged(v) => {
                self.cfg.rclone_path = v;
                self.save_cfg();
                self.rclone_checking = true;
                self.spawn_rclone_probe()
            }

            Message::BrowseRcloneExe => {
                if let Some(f) = rfd::FileDialog::new()
                    .add_filter("rclone.exe", &["exe"])
                    .pick_file()
                {
                    self.cfg.rclone_path = f.to_string_lossy().to_string();
                    self.save_cfg();
                    self.rclone_checking = true;
                    return self.spawn_rclone_probe();
                }
                Task::none()
            }

            Message::DownloadRclone => self.update(Message::OpenUrl(
                "https://rclone.org/downloads/".to_string(),
            )),

            Message::RcloneStatusLoaded {
                found_path,
                version,
                remotes,
            } => {
                self.rclone_checking = false;
                self.rclone_found_path = found_path;
                self.rclone_version = version;
                self.rclone_remotes = remotes;
                Task::none()
            }

            Message::SetRcloneRemote(r) => {
                if !r.starts_with('(') {
                    self.cfg.rclone_remote = r;
                    self.save_cfg();
                }
                Task::none()
            }

            Message::RcloneArgsChanged(v) => {
                self.cfg.rclone_args = v;
                self.save_cfg();
                Task::none()
            }

            Message::SyncCloudNow => {
                if self.is_busy {
                    return Task::none();
                }
                self.is_busy = true;
                let cfg_clone = self.cfg.clone();
                let app_dir = self.app_dir.clone();
                let log_path = self.log_path.clone();
                let lang = self.lang;
                Task::perform(
                    async move {
                        tokio::task::spawn_blocking(move || {
                            sync_cloud(&cfg_clone, &app_dir, &log_path, lang)
                        })
                        .await
                        .unwrap_or_else(|e| Err(e.to_string()))
                    },
                    Message::SyncCloudFinished,
                )
            }

            Message::SyncCloudFinished(res) => {
                self.is_busy = false;
                match res {
                    Ok(ok_msg) => {
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "SectionCloud").to_string(),
                            body: ok_msg,
                            is_error: false,
                        });
                    }
                    Err(e) => {
                        self.overlay_stack.push(Overlay::Alert {
                            title: t(self.lang, "SectionCloud").to_string(),
                            body: e,
                            is_error: true,
                        });
                    }
                }
                Task::none()
            }

            Message::ToggleSyncCloudOnBackup(v) => {
                self.cfg.sync_cloud_on_backup = v;
                self.save_cfg();
                Task::none()
            }

            // Roots, Exclusions & Redirects
            Message::AddRootFolder => {
                if let Some(dir) = rfd::FileDialog::new().pick_folder() {
                    let p = dir.to_string_lossy().to_string();
                    if !self
                        .cfg
                        .roots
                        .iter()
                        .any(|r| r.path.eq_ignore_ascii_case(&p))
                    {
                        self.cfg.roots.push(RootFolder {
                            path: p,
                            store: "other".to_string(),
                        });
                        self.save_cfg();
                    }
                }
                Task::none()
            }

            Message::SetRootStore(idx, store) => {
                if let Some(r) = self.cfg.roots.get_mut(idx) {
                    r.store = normalize_store_key(&store).to_string();
                    self.save_cfg();
                }
                Task::none()
            }

            Message::RemoveRootFolder(idx) => {
                if idx < self.cfg.roots.len() {
                    self.cfg.roots.remove(idx);
                    self.save_cfg();
                }
                Task::none()
            }

            Message::AddExclusionFolder => {
                if let Some(dir) = rfd::FileDialog::new().pick_folder() {
                    let p = dir.to_string_lossy().to_string();
                    if !self
                        .cfg
                        .exclusion_paths
                        .iter()
                        .any(|x| x.eq_ignore_ascii_case(&p))
                    {
                        self.cfg.exclusion_paths.push(p);
                        self.save_cfg();
                    }
                }
                Task::none()
            }

            Message::AddExclusionFile => {
                if let Some(f) = rfd::FileDialog::new().pick_file() {
                    let p = f.to_string_lossy().to_string();
                    if !self
                        .cfg
                        .exclusion_paths
                        .iter()
                        .any(|x| x.eq_ignore_ascii_case(&p))
                    {
                        self.cfg.exclusion_paths.push(p);
                        self.save_cfg();
                    }
                }
                Task::none()
            }

            Message::OpenPrompt(target) => {
                let (title, label) = match target {
                    PromptTarget::ExclusionPath => (
                        t(self.lang, "BtnAddExManual").to_string(),
                        if self.lang == Language::En {
                            "Folder name, path or mask (*.tmp, Cache):".to_string()
                        } else {
                            "Имя папки, путь или маска (*.tmp, Cache):".to_string()
                        },
                    ),
                    PromptTarget::ExclusionRegistry => (
                        t(self.lang, "BtnAddExRegistry").to_string(),
                        r"HKEY_CURRENT_USER\Software\Example".to_string(),
                    ),
                };
                self.overlay_stack.push(Overlay::Prompt {
                    title,
                    label,
                    value: String::new(),
                    target,
                });
                Task::none()
            }

            Message::PromptValueChanged(v) => {
                if let Some(Overlay::Prompt { value, .. }) = self.overlay_stack.last_mut() {
                    *value = v;
                }
                Task::none()
            }

            Message::PromptSubmit => {
                if let Some(Overlay::Prompt { value, target, .. }) = self.overlay_stack.pop() {
                    let v = value.trim().to_string();
                    if !v.is_empty() {
                        match target {
                            PromptTarget::ExclusionPath => {
                                if !self
                                    .cfg
                                    .exclusion_paths
                                    .iter()
                                    .any(|x| x.eq_ignore_ascii_case(&v))
                                {
                                    self.cfg.exclusion_paths.push(v);
                                    self.save_cfg();
                                }
                            }
                            PromptTarget::ExclusionRegistry => {
                                if !self
                                    .cfg
                                    .exclusion_registry
                                    .iter()
                                    .any(|x| x.eq_ignore_ascii_case(&v))
                                {
                                    self.cfg.exclusion_registry.push(v);
                                    self.save_cfg();
                                }
                            }
                        }
                    }
                }
                Task::none()
            }

            Message::RemoveExclusionPath(idx) => {
                if idx < self.cfg.exclusion_paths.len() {
                    self.cfg.exclusion_paths.remove(idx);
                    self.save_cfg();
                }
                Task::none()
            }

            Message::RemoveExclusionRegistry(idx) => {
                if idx < self.cfg.exclusion_registry.len() {
                    self.cfg.exclusion_registry.remove(idx);
                    self.save_cfg();
                }
                Task::none()
            }

            Message::ToggleReverseRedirects(v) => {
                self.cfg.reverse_redirects_on_restore = v;
                self.save_cfg();
                Task::none()
            }

            Message::OpenAddRedirect => {
                self.overlay_stack.push(Overlay::AddRedirect {
                    source: String::new(),
                    target: String::new(),
                });
                Task::none()
            }

            Message::RedirectSourceChanged(v) => {
                if let Some(Overlay::AddRedirect { source, .. }) = self.overlay_stack.last_mut() {
                    *source = v;
                }
                Task::none()
            }

            Message::RedirectTargetChanged(v) => {
                if let Some(Overlay::AddRedirect { target, .. }) = self.overlay_stack.last_mut() {
                    *target = v;
                }
                Task::none()
            }

            Message::BrowseRedirectSource => {
                if let Some(dir) = rfd::FileDialog::new().pick_folder() {
                    if let Some(Overlay::AddRedirect { source, .. }) =
                        self.overlay_stack.last_mut()
                    {
                        *source = dir.to_string_lossy().to_string();
                    }
                }
                Task::none()
            }

            Message::BrowseRedirectTarget => {
                if let Some(dir) = rfd::FileDialog::new().pick_folder() {
                    if let Some(Overlay::AddRedirect { target, .. }) =
                        self.overlay_stack.last_mut()
                    {
                        *target = dir.to_string_lossy().to_string();
                    }
                }
                Task::none()
            }

            Message::SubmitRedirect => {
                let valid = if let Some(Overlay::AddRedirect { source, target }) =
                    self.overlay_stack.last()
                {
                    let s = source.trim().to_string();
                    let tgt = target.trim().to_string();
                    if !s.is_empty() && !tgt.is_empty() {
                        Some((s, tgt))
                    } else {
                        None
                    }
                } else {
                    None
                };
                if let Some((s, tgt)) = valid {
                    self.overlay_stack.pop();
                    self.cfg.redirects.push(RedirectRule {
                        source: s,
                        target: tgt,
                    });
                    self.save_cfg();
                }
                Task::none()
            }

            Message::RemoveRedirect(idx) => {
                if idx < self.cfg.redirects.len() {
                    self.cfg.redirects.remove(idx);
                    self.save_cfg();
                }
                Task::none()
            }

            // Appearance
            Message::SetThemeMode(mode) => {
                self.theme_dropdown_open = false;
                self.cfg.theme_mode = mode.clone();
                let effective_light = if mode == "system" {
                    is_system_light_theme()
                } else {
                    mode == "light"
                };
                if effective_light {
                    self.cfg.theme = "light".to_string();
                    if self.cfg.theme_preset == "ClearCore Midnight" {
                        self.cfg.theme_preset = "Clean Daylight".to_string();
                        self.cfg.accent_color = "#4F46E5".to_string();
                        self.cfg.background_color = "#F1F5F9".to_string();
                        self.cfg.text_color = "#0F172A".to_string();
                    }
                } else {
                    self.cfg.theme = "dark".to_string();
                    if self.cfg.theme_preset == "Clean Daylight" {
                        self.cfg.theme_preset = "ClearCore Midnight".to_string();
                        self.cfg.accent_color = "#818CF8".to_string();
                        self.cfg.background_color = "#0F1117".to_string();
                        self.cfg.text_color = "#F1F5F9".to_string();
                    }
                }
                self.save_cfg();
                self.refresh_palette();
                Task::none()
            }

            Message::ToggleThemeDropdown => {
                self.theme_dropdown_open = !self.theme_dropdown_open;
                Task::none()
            }

            Message::SetThemePreset(name) => {
                self.theme_dropdown_open = false;
                if let Some(p) = THEME_PRESETS.iter().find(|x| x.name == name) {
                    self.cfg.theme_preset = p.name.to_string();
                    self.cfg.accent_color = p.accent_hex.to_string();
                    self.cfg.background_color = p.background_hex.to_string();
                    self.cfg.text_color = p.text_hex.to_string();
                    self.cfg.theme_mode = if p.is_light { "light" } else { "dark" }.to_string();
                    self.cfg.theme = self.cfg.theme_mode.clone();
                } else {
                    self.cfg.theme_preset = name;
                    self.cfg.accent_color = self.cfg.custom_accent_color.clone();
                    self.cfg.background_color = self.cfg.custom_background_color.clone();
                    self.cfg.text_color = self.cfg.custom_text_color.clone();
                }
                self.save_cfg();
                self.refresh_palette();
                Task::none()
            }

            Message::OpenColorPicker(field) => {
                let cur = match field {
                    ColorField::Accent => self.cfg.accent_color.clone(),
                    ColorField::Background => self.cfg.background_color.clone(),
                    ColorField::Text => self.cfg.text_color.clone(),
                    ColorField::Constellation => self.cfg.constellation_color.clone(),
                };
                let rgb = parse_hex_color(&cur, self.pal.accent_rgb);
                let (hue, sat, val) = rgb_to_hsv(rgb);
                self.overlay_stack.push(Overlay::ColorPicker {
                    field,
                    hex_input: cur,
                    hue,
                    sat,
                    val,
                });
                Task::none()
            }

            Message::ColorPickerHexChanged(hex) => {
                if let Some(Overlay::ColorPicker {
                    hex_input,
                    hue,
                    sat,
                    val,
                    ..
                }) = self.overlay_stack.last_mut()
                {
                    *hex_input = hex.clone();
                    if let Some(rgb) = try_parse_hex_color(&hex) {
                        let (nh, ns, nv) = rgb_to_hsv(rgb);
                        if ns > 0.001 {
                            *hue = nh;
                        }
                        *sat = ns;
                        *val = nv;
                    }
                }
                Task::none()
            }

            Message::ColorPickerHsvChanged(h, s, v) => {
                if let Some(Overlay::ColorPicker {
                    hex_input,
                    hue,
                    sat,
                    val,
                    ..
                }) = self.overlay_stack.last_mut()
                {
                    let nh = h.clamp(0.0, 360.0);
                    let ns = s.clamp(0.0, 1.0);
                    let nv = v.clamp(0.0, 1.0);
                    *hue = nh;
                    *sat = ns;
                    *val = nv;
                    let rgb = hsv_to_rgb(nh, ns, nv);
                    *hex_input = format!("#{:02X}{:02X}{:02X}", rgb.r, rgb.g, rgb.b);
                }
                Task::none()
            }

            Message::ApplyColorPicker => {
                if let Some(Overlay::ColorPicker { field, hex_input, .. }) = self.overlay_stack.pop() {
                    let clean = hex_input.trim().to_string();
                    if !clean.is_empty() {
                        match field {
                            ColorField::Accent => {
                                self.cfg.accent_color = clean.clone();
                                self.cfg.custom_accent_color = clean;
                                self.cfg.theme_preset = t(self.lang, "ThemeCustom").to_string();
                            }
                            ColorField::Background => {
                                self.cfg.background_color = clean.clone();
                                self.cfg.custom_background_color = clean;
                                self.cfg.theme_preset = t(self.lang, "ThemeCustom").to_string();
                            }
                            ColorField::Text => {
                                self.cfg.text_color = clean.clone();
                                self.cfg.custom_text_color = clean;
                                self.cfg.theme_preset = t(self.lang, "ThemeCustom").to_string();
                            }
                            ColorField::Constellation => {
                                self.cfg.constellation_color = clean;
                            }
                        }
                        self.save_cfg();
                        self.refresh_palette();
                    }
                }
                Task::none()
            }

            Message::ResetColorField(field) => {
                let is_light = self.pal.is_light;
                match field {
                    ColorField::Accent => {
                        let def = if is_light { "#4F46E5" } else { "#818CF8" };
                        self.cfg.accent_color = def.to_string();
                        self.cfg.custom_accent_color = def.to_string();
                    }
                    ColorField::Background => {
                        let def = if is_light { "#F1F5F9" } else { "#0F1117" };
                        self.cfg.background_color = def.to_string();
                        self.cfg.custom_background_color = def.to_string();
                    }
                    ColorField::Text => {
                        let def = if is_light { "#0F172A" } else { "#F1F5F9" };
                        self.cfg.text_color = def.to_string();
                        self.cfg.custom_text_color = def.to_string();
                    }
                    ColorField::Constellation => {
                        self.cfg.constellation_color = "#FFFFFF".to_string();
                    }
                }
                self.save_cfg();
                self.refresh_palette();
                Task::none()
            }

            Message::SetContrast(val) => {
                self.cfg.contrast = i32::from(val).clamp(0, 100);
                self.save_cfg();
                self.refresh_palette();
                Task::none()
            }

            Message::ChooseWallpaper => {
                if let Some(f) = rfd::FileDialog::new()
                    .add_filter("Images", &["png", "jpg", "jpeg", "bmp", "webp"])
                    .pick_file()
                {
                    self.cfg.wallpaper_path = f.to_string_lossy().to_string();
                    self.save_cfg();
                    return self.spawn_wallpaper_load();
                }
                Task::none()
            }

            Message::RemoveWallpaper => {
                self.cfg.wallpaper_path.clear();
                self.wp_gen = self.wp_gen.wrapping_add(1);
                self.wp_handle = None;
                self.save_cfg();
                trim_working_set();
                Task::none()
            }

            Message::SetWallpaperShowOn(v) => {
                self.cfg.wallpaper_show_on = v;
                self.save_cfg();
                Task::none()
            }

            Message::SetWallpaperEffect(v) => {
                self.cfg.wallpaper_effect = v;
                self.save_cfg();
                self.spawn_wallpaper_load()
            }

            Message::SetWallpaperScaling(v) => {
                self.cfg.wallpaper_scaling = v;
                self.save_cfg();
                Task::none()
            }

            Message::SetWallpaperOpacity(v) => {
                self.cfg.wallpaper_opacity = i32::from(v).clamp(0, 100);
                self.save_cfg();
                Task::none()
            }

            Message::SetWallpaperSettingsOpacity(v) => {
                self.cfg.wallpaper_settings_opacity = i32::from(v).clamp(0, 100);
                self.save_cfg();
                Task::none()
            }

            Message::SetWallpaperBlur(v) => {
                self.cfg.wallpaper_blur = i32::from(v).clamp(0, 30);
                self.save_cfg();
                self.spawn_wallpaper_load()
            }

            Message::ToggleWallpaperSmoothFade(v) => {
                self.cfg.wallpaper_smooth_fade = v;
                self.save_cfg();
                self.spawn_wallpaper_load()
            }

            Message::WallpaperLoaded(gen, handle) => {
                if gen == self.wp_gen {
                    self.wp_handle = handle;
                }
                Task::none()
            }
        }
    }

    fn subscription(&self) -> Subscription<Message> {
        let mut subs = vec![
            keyboard::on_key_press(|key, _| match key {
                keyboard::Key::Named(keyboard::key::Named::Escape) => Some(Message::EscapePressed),
                _ => None,
            }),
            iced::event::listen_with(app_event),
        ];

        if self.bg_anim_active() {
            subs.push(iced::time::every(Duration::from_millis(16)).map(|_| Message::TickBackground));
        }
        if self.spinner_active() {
            subs.push(iced::time::every(Duration::from_millis(24)).map(|_| Message::TickSpinner));
        }
        if self.settings_open_and_visible() {
            if self.social_shimmer_t < 1.7 {
                subs.push(
                    iced::time::every(Duration::from_millis(20))
                        .map(|_| Message::TickSocialShimmer(0.020)),
                );
            } else {
                subs.push(
                    iced::time::every(Duration::from_millis(120))
                        .map(|_| Message::TickSocialShimmer(0.120)),
                );
            }
        }

        Subscription::batch(subs)
    }

    fn view(&self) -> Element<'_, Message> {
        let pal = self.pal;

        // Layer 0: Solid base + WGSL Liquid-Silk Shader on GPU (~0% CPU)
        let base_bg = container(vertical_space())
            .width(Length::Fill)
            .height(Length::Fill)
            .style(move |_| container::Style {
                background: Some(Background::Color(pal.bg)),
                ..Default::default()
            });

        let mut layers: Vec<Element<'_, Message>> = vec![base_bg.into()];
        if self.cfg.enable_background_animation && !self.is_opaque_wallpaper_active() {
            let smoke_accent = parse_hex_color(&self.cfg.constellation_color, pal.accent_rgb);
            layers.push(
                shader(SilkShaderProgram {
                    time: self.bg_state.elapsed_secs(),
                    mouse_x: self.bg_state.mx_val(),
                    mouse_y: self.bg_state.my_val(),
                    mouse_strength: self.bg_state.strength_val(),
                    is_light: pal.is_light,
                    accent: smoke_accent,
                })
                .width(Length::Fill)
                .height(Length::Fill)
                .into(),
            );
        }

        // Layer 1: Optional custom wallpaper + dimming scrim
        let in_settings = matches!(self.overlay_stack.last(), Some(Overlay::Settings));
        let show_wp = self.wp_handle.is_some()
            && !(in_settings && self.cfg.wallpaper_show_on == "main");
        if show_wp {
            if let Some(ref handle) = self.wp_handle {
                let fit = match self.cfg.wallpaper_scaling.as_str() {
                    "fit" | "fit_width" | "fit_height" => ContentFit::Contain,
                    "stretch" => ContentFit::Fill,
                    "original" => ContentFit::None,
                    _ => ContentFit::Cover,
                };
                layers.push(
                    image(handle.clone())
                        .width(Length::Fill)
                        .height(Length::Fill)
                        .content_fit(fit)
                        .into(),
                );
                let vis = if in_settings {
                    self.cfg.wallpaper_settings_opacity
                } else {
                    self.cfg.wallpaper_opacity
                };
                let dim_alpha = 1.0 - (f32::from(vis.clamp(0, 100) as u8) / 100.0);
                if dim_alpha > 0.01 {
                    let dim_col = Color {
                        a: dim_alpha,
                        ..pal.bg
                    };
                    layers.push(
                        container(vertical_space())
                            .width(Length::Fill)
                            .height(Length::Fill)
                            .style(move |_| container::Style {
                                background: Some(Background::Color(dim_col)),
                                ..Default::default()
                            })
                            .into(),
                    );
                }
            }
        }

        // Layer 2: Frameless Window Chrome + Main Content (no extra ClearCore header!)
        let mut caption_right = row![].spacing(4).align_y(Alignment::Center);
        if let Some(upd) = &self.pending_update {
            if upd.update_available {
                caption_right = caption_right.push(
                    button(
                        container(svg_icon(icons::DOWNLOAD, 15.5, pal.accent_on_text))
                            .width(Length::Fill)
                            .height(Length::Fill)
                            .center_x(Length::Fill)
                            .center_y(Length::Fill),
                    )
                    .width(28)
                    .height(28)
                    .padding(0)
                    .style(primary_button_style(pal, 14.0))
                    .on_press(Message::ApplyPendingUpdate),
                );
            }
        }
        if self.is_busy {
            caption_right = caption_right.push(
                container(spinner_ring(self.spinner_phase, pal, 22.0, 2.8))
                    .padding(Padding {
                        top: 0.0,
                        right: 6.0,
                        bottom: 0.0,
                        left: 0.0,
                    }),
            );
        }
        caption_right = caption_right.push(caption_right_overlay(pal));

        let drag_strip = mouse_area(container(horizontal_space()).width(Length::Fill).height(34))
            .on_press(Message::DragStripPressed);

        let top_chrome = container(
            row![drag_strip, caption_right]
                .width(Length::Fill)
                .align_y(Alignment::Center),
        )
        .padding(Padding {
            top: 6.0,
            right: 12.0,
            bottom: 0.0,
            left: 12.0,
        });

        let main_body = view_main(MainViewProps {
            cfg: &self.cfg,
            lang: self.lang,
            pal: self.pal,
            filter_tab: self.filter_tab,
            expanded_cards: &self.expanded_cards,
            unchanged_ids: &self.unchanged_ids,
            win_width: self.win_size.0,
        });

        let main_col = column![top_chrome, main_body];

        layers.push(
            main_col
                .width(Length::Fill)
                .height(Length::Fill)
                .into(),
        );

        // Layer 3+: Active rounded overlays (supporting stacked alerts/prompts over Settings)
        for ov in &self.overlay_stack {
            match ov {
                Overlay::Settings => {
                    layers.push(view_settings(SettingsViewProps {
                        cfg: &self.cfg,
                        lang: self.lang,
                        pal: self.pal,
                        active_tab: self.settings_tab,
                        rclone_found_path: self.rclone_found_path.as_deref(),
                        rclone_version: self.rclone_version.as_deref(),
                        rclone_remotes: &self.rclone_remotes,
                        rclone_checking: self.rclone_checking,
                        is_busy: self.is_busy,
                        win_width: self.win_size.0,
                        wp_handle: self.wp_handle.as_ref(),
                        theme_dropdown_open: self.theme_dropdown_open,
                        social_shimmer_t: self.social_shimmer_t,
                    }));
                }
                other => {
                    if let Some(el) = view_overlay(
                        other,
                        &self.cfg,
                        self.lang,
                        self.pal,
                        self.is_busy,
                        self.spinner_phase,
                        self.win_size,
                        &self.expanded_cards,
                    ) {
                        layers.push(el);
                    }
                }
            }
        }

        // Keep window close/min/max & drag strip accessible above overlays
        if !self.overlay_stack.is_empty() {
            let mut ov_chrome = row![drag_strip_dummy()];
            if self.is_busy {
                ov_chrome = ov_chrome.push(
                    container(spinner_ring(self.spinner_phase, pal, 22.0, 2.8))
                        .padding(Padding {
                            top: 0.0,
                            right: 8.0,
                            bottom: 0.0,
                            left: 0.0,
                        }),
                );
            }
            ov_chrome = ov_chrome.push(caption_right_overlay(pal));
            layers.push(
                container(ov_chrome.width(Length::Fill).align_y(Alignment::Center))
                    .padding(Padding {
                        top: 6.0,
                        right: 12.0,
                        bottom: 0.0,
                        left: 12.0,
                    })
                    .into(),
            );
        }

        // 8-direction frameless resize perimeter handles when windowed
        if !self.window_maximized {
            layers.push(build_resize_perimeter());
        }

        container(
            stack(layers)
                .width(Length::Fill)
                .height(Length::Fill),
        )
        .width(Length::Fill)
        .height(Length::Fill)
        .into()
    }
}

fn build_resize_perimeter<'a>() -> Element<'a, Message> {
    let nw = mouse_area(container(horizontal_space()).width(9).height(5))
        .interaction(mouse::Interaction::ResizingDiagonallyDown)
        .on_press(Message::StartResize(ResizeEdge::NorthWest));
    let n = mouse_area(container(horizontal_space()).width(Length::Fill).height(4))
        .interaction(mouse::Interaction::ResizingVertically)
        .on_press(Message::StartResize(ResizeEdge::North));
    let ne = mouse_area(container(horizontal_space()).width(9).height(5))
        .interaction(mouse::Interaction::ResizingDiagonallyUp)
        .on_press(Message::StartResize(ResizeEdge::NorthEast));

    let w = mouse_area(container(vertical_space()).width(6).height(Length::Fill))
        .interaction(mouse::Interaction::ResizingHorizontally)
        .on_press(Message::StartResize(ResizeEdge::West));
    let e = mouse_area(container(vertical_space()).width(6).height(Length::Fill))
        .interaction(mouse::Interaction::ResizingHorizontally)
        .on_press(Message::StartResize(ResizeEdge::East));

    let sw = mouse_area(container(horizontal_space()).width(10).height(8))
        .interaction(mouse::Interaction::ResizingDiagonallyUp)
        .on_press(Message::StartResize(ResizeEdge::SouthWest));
    let s = mouse_area(container(horizontal_space()).width(Length::Fill).height(6))
        .interaction(mouse::Interaction::ResizingVertically)
        .on_press(Message::StartResize(ResizeEdge::South));
    let se = mouse_area(container(horizontal_space()).width(10).height(8))
        .interaction(mouse::Interaction::ResizingDiagonallyDown)
        .on_press(Message::StartResize(ResizeEdge::SouthEast));

    column![
        row![nw, n, ne].width(Length::Fill).align_y(Alignment::Start),
        row![w, horizontal_space(), e]
            .width(Length::Fill)
            .height(Length::Fill),
        row![sw, s, se].width(Length::Fill).align_y(Alignment::End),
    ]
    .width(Length::Fill)
    .height(Length::Fill)
    .into()
}

fn drag_strip_dummy<'a>() -> Element<'a, Message> {
    mouse_area(container(horizontal_space()).width(Length::Fill).height(34))
        .on_press(Message::DragStripPressed)
        .into()
}

fn caption_right_overlay<'a>(pal: ThemePalette) -> Element<'a, Message> {
    row![
        button(
            container(svg_icon(icons::WIN_MIN, 11.0, pal.subtle_text))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(38)
        .height(30)
        .padding(0)
        .style(win_chrome_btn_style(pal, false))
        .on_press(Message::MinimizeWindow),
        button(
            container(svg_icon(icons::WIN_MAX, 11.0, pal.subtle_text))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(38)
        .height(30)
        .padding(0)
        .style(win_chrome_btn_style(pal, false))
        .on_press(Message::ToggleMaximizeWindow),
        button(
            container(svg_icon(icons::CLOSE, 12.0, pal.subtle_text))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(38)
        .height(30)
        .padding(0)
        .style(win_chrome_btn_style(pal, true))
        .on_press(Message::CloseWindow),
    ]
    .spacing(4)
    .align_y(Alignment::Center)
    .into()
}

fn app_event(event: Event, _status: iced::event::Status, _id: window::Id) -> Option<Message> {
    match event {
        Event::Window(window::Event::Resized(sz)) => Some(Message::WindowResized(sz.width, sz.height)),
        Event::Window(window::Event::FileDropped(path)) => Some(Message::FileDropped(path)),
        _ => None,
    }
}

fn main() -> anyhow::Result<()> {
    let raw_args: Vec<String> = std::env::args().skip(1).collect();
    let mode = parse_cli_mode(raw_args.iter().map(String::as_str));

    if mode != CliMode::Gui {
        let app_dir = determine_app_dir();
        let config_path = app_dir.join("config.json");
        let log_path = app_dir.join("backup.log");
        let mut cfg = load_config_from_path(&config_path, &app_dir)?;
        let cur_exe = std::env::current_exe().unwrap_or_else(|_| app_dir.join("ClearCore.exe"));

        match mode {
            CliMode::StartupTrigger if !cfg.auto_on_startup => {
                let _ = append_log_line(
                    &log_path,
                    "Автобэкап при входе отменён: autoOnStartup=false в config.json. Выполняется очистка задач.",
                );
                let _ = update_tasks(&cur_exe, cfg.auto_on_startup, cfg.auto_on_shutdown);
                return Ok(());
            }
            CliMode::ShutdownTrigger if !cfg.auto_on_shutdown => {
                let _ = append_log_line(
                    &log_path,
                    "Автобэкап при выключении отменён: autoOnShutdown=false в config.json.",
                );
                let _ = update_tasks(&cur_exe, cfg.auto_on_startup, cfg.auto_on_shutdown);
                return Ok(());
            }
            CliMode::ShutdownTrigger => {
                let lang = Language::from_code(&cfg.language);
                let _guard = ShutdownBlocker::new(0, t(lang, "ShutdownBlockReason"));
                perform_backup(&mut cfg, &app_dir, |_, _| {})?;
                return Ok(());
            }
            CliMode::StartupTrigger => {
                let _ = update_tasks(&cur_exe, cfg.auto_on_startup, cfg.auto_on_shutdown);
                perform_backup(&mut cfg, &app_dir, |_, _| {})?;
                return Ok(());
            }
            CliMode::ForceBackupNow => {
                perform_backup(&mut cfg, &app_dir, |_, _| {})?;
                return Ok(());
            }
            CliMode::Gui => {}
        }
    }

    let win_dir = std::env::var_os("WINDIR")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(r"C:\Windows"));

    // Pin wgpu to a single GPU backend so it does not load Vulkan + DX12 + OpenGL drivers simultaneously.
    if std::env::var_os("WGPU_BACKEND").is_none() {
        let has_vulkan = win_dir.join("System32").join("vulkan-1.dll").is_file();
        std::env::set_var("WGPU_BACKEND", if has_vulkan { "vulkan" } else { "dx12" });
    }

    let mut app_builder = iced::application(ClearCoreApp::title, ClearCoreApp::update, ClearCoreApp::view)
        .window(window::Settings {
            size: Size::new(1240.0, 840.0),
            min_size: Some(Size::new(900.0, 620.0)),
            decorations: false,
            ..Default::default()
        })
        .subscription(ClearCoreApp::subscription)
        .theme(ClearCoreApp::theme);

    let fonts_dir = win_dir.join("Fonts");
    let mut loaded_segoe = false;
    for font_file in ["segoeui.ttf", "seguisb.ttf", "segoeuib.ttf"] {
        if let Ok(bytes) = std::fs::read(fonts_dir.join(font_file)) {
            app_builder = app_builder.font(bytes);
            loaded_segoe = true;
        }
    }
    if loaded_segoe {
        app_builder = app_builder.default_font(Font::with_name("Segoe UI"));
    }

    app_builder
        .run_with(ClearCoreApp::boot)
        .map_err(|e| anyhow::anyhow!("Iced runtime error: {e}"))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn cli_mode_parses_all_clearcore_flags() {
        assert_eq!(parse_cli_mode([]), CliMode::Gui);
        assert_eq!(parse_cli_mode(["--now"]), CliMode::ForceBackupNow);
        assert_eq!(parse_cli_mode(["--force-backup"]), CliMode::ForceBackupNow);
        assert_eq!(parse_cli_mode(["--shutdown"]), CliMode::ShutdownTrigger);
        assert_eq!(
            parse_cli_mode(["--backup-on-shutdown"]),
            CliMode::ShutdownTrigger
        );
        assert_eq!(parse_cli_mode(["--startup"]), CliMode::StartupTrigger);
        assert_eq!(parse_cli_mode(["--auto"]), CliMode::StartupTrigger);
        assert_eq!(parse_cli_mode(["-s"]), CliMode::StartupTrigger);
    }
}
