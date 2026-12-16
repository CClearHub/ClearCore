use std::sync::OnceLock;

use clearcore_core::i18n::{t, Language};
use clearcore_core::models::{display_store_name, AppConfig, STORE_DISPLAY_OPTIONS};
use iced::widget::image::Handle;
use iced::widget::{
    button, checkbox, column, container, horizontal_space, image, mouse_area, opaque, pick_list,
    row, scrollable, slider, stack, text, text_input, tooltip, vertical_space,
};
use iced::{Alignment, Background, Border, Color, ContentFit, Element, Length, Padding};

use crate::icons::{self, svg_icon};
use crate::state::{CloudStoreKind, ColorField, Message, PromptTarget, SettingsTab};
use crate::theme::{
    card_style, chk_style, input_style, modal_style, parse_hex_color,
    pick_menu_style, pick_style, relative_luminance, scroll_style, secondary_button_style,
    segmented_btn_style, sidebar_nav_style, sidebar_style, sld_style, ThemePalette,
    THEME_PRESETS,
};

const TELEGRAM_ICON_BYTES: &[u8] = include_bytes!("../../../../_source/telegram.png");
const GITHUB_ICON_BYTES: &[u8] = include_bytes!("../../../../_source/github.png");

fn decode_png_handle(bytes: &[u8]) -> Handle {
    match ::image::load_from_memory(bytes) {
        Ok(dyn_img) => {
            let rgba = dyn_img.to_rgba8();
            let (w, h) = rgba.dimensions();
            Handle::from_rgba(w, h, rgba.into_raw())
        }
        Err(_) => Handle::from_rgba(1, 1, vec![0, 0, 0, 0]),
    }
}

fn telegram_icon_handle() -> Handle {
    static HANDLE: OnceLock<Handle> = OnceLock::new();
    HANDLE.get_or_init(|| decode_png_handle(TELEGRAM_ICON_BYTES)).clone()
}

fn github_icon_handle() -> Handle {
    static HANDLE: OnceLock<Handle> = OnceLock::new();
    HANDLE.get_or_init(|| decode_png_handle(GITHUB_ICON_BYTES)).clone()
}

pub struct SettingsViewProps<'a> {
    pub cfg: &'a AppConfig,
    pub lang: Language,
    pub pal: ThemePalette,
    pub active_tab: SettingsTab,
    pub rclone_found_path: Option<&'a str>,
    pub rclone_version: Option<&'a str>,
    pub rclone_remotes: &'a [String],
    pub rclone_checking: bool,
    pub is_busy: bool,
    pub win_width: f32,
    pub wp_handle: Option<&'a Handle>,
    pub theme_dropdown_open: bool,
}

fn truncate_middle(s: &str, max_chars: usize) -> String {
    let count = s.chars().count();
    if count <= max_chars {
        return s.to_string();
    }
    let keep = max_chars.saturating_sub(3);
    let left = keep / 2;
    let right = keep.saturating_sub(left);
    let prefix: String = s.chars().take(left).collect();
    let suffix: String = s.chars().skip(count.saturating_sub(right)).collect();
    format!("{prefix}...{suffix}")
}

fn section_header_above<'a>(
    pal: ThemePalette,
    lang: Language,
    title_key: &'static str,
    info_title_key: &'static str,
    info_desc_key: &'static str,
) -> Element<'a, Message> {
    let info_title = t(lang, info_title_key).to_string();
    let info_desc = t(lang, info_desc_key).to_string();
    row![
        text(t(lang, title_key)).size(17.5).color(pal.text),
        button(
            container(svg_icon(icons::INFO_OUTLINE, 18.0, pal.muted_text))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(26)
        .height(26)
        .padding(0)
        .style(move |_, status| {
            let bg = match status {
                button::Status::Hovered | button::Status::Pressed => pal.hover,
                _ => Color::TRANSPARENT,
            };
            button::Style {
                background: Some(Background::Color(bg)),
                border: Border {
                    radius: 12.0.into(),
                    ..Default::default()
                },
                ..Default::default()
            }
        })
        .on_press(Message::ShowInfo(info_title, info_desc)),
    ]
    .spacing(8)
    .align_y(Alignment::Center)
    .into()
}

fn neutral_remove_btn<'a>(pal: ThemePalette, msg: Message) -> Element<'a, Message> {
    button(
        container(svg_icon(icons::CLOSE, 12.0, pal.subtle_text))
            .width(Length::Fill)
            .height(Length::Fill)
            .center_x(Length::Fill)
            .center_y(Length::Fill),
    )
    .width(28)
    .height(28)
    .padding(0)
    .style(secondary_button_style(pal, 14.0))
    .on_press(msg)
    .into()
}

fn plus_button<'a>(
    pal: ThemePalette,
    label: &'a str,
    size: f32,
    pad: [u16; 2],
    msg: Message,
) -> Element<'a, Message> {
    button(
        row![
            svg_icon(icons::PLUS, 13.0, pal.text),
            text(label).size(size),
        ]
        .spacing(6)
        .align_y(Alignment::Center),
    )
    .padding(pad)
    .style(secondary_button_style(pal, 12.0))
    .on_press(msg)
    .into()
}

fn pill_toggle<'a, F>(pal: ThemePalette, is_on: bool, on_toggle: F) -> Element<'a, Message>
where
    F: Fn(bool) -> Message + 'a,
{
    let thumb_col = if is_on {
        pal.accent_on_text
    } else {
        pal.subtle_text
    };
    let track_bg = if is_on { pal.accent } else { pal.track };
    let track_brd = if is_on { pal.accent_border } else { pal.border };

    let thumb = container(text(""))
        .width(16)
        .height(16)
        .style(move |_| container::Style {
            background: Some(Background::Color(thumb_col)),
            border: Border {
                radius: 8.0.into(),
                ..Default::default()
            },
            ..Default::default()
        });

    let inner: Element<'a, Message> = if is_on {
        row![horizontal_space(), thumb]
            .width(Length::Fill)
            .align_y(Alignment::Center)
            .into()
    } else {
        row![thumb, horizontal_space()]
            .width(Length::Fill)
            .align_y(Alignment::Center)
            .into()
    };

    button(
        container(inner)
            .width(44)
            .height(24)
            .padding(Padding {
                top: 3.0,
                right: 4.0,
                bottom: 3.0,
                left: 4.0,
            })
            .align_y(Alignment::Center),
    )
    .width(44)
    .height(24)
    .padding(0)
    .style(move |_, _| button::Style {
        background: Some(Background::Color(track_bg)),
        border: Border {
            color: track_brd,
            width: 1.0,
            radius: 12.0.into(),
        },
        ..Default::default()
    })
    .on_press(on_toggle(!is_on))
    .into()
}

fn color_hex_pill<'a>(
    pal: ThemePalette,
    hex: &str,
    field: ColorField,
    enabled: bool,
) -> Element<'a, Message> {
    let rgb = parse_hex_color(hex, pal.accent_rgb);
    let fg = if relative_luminance(rgb) > 0.50 {
        Color::from_rgb8(15, 23, 42)
    } else {
        Color::WHITE
    };
    let fill = rgb.to_color(if enabled { 255 } else { 110 });
    let brd = if enabled { pal.border } else { Color::TRANSPARENT };

    let btn = button(
        container(text(hex.to_uppercase()).size(13.5).color(fg))
            .width(114)
            .align_x(Alignment::Center),
    )
    .padding([8, 12])
    .style(move |_, status| {
        let hovered = enabled && matches!(status, button::Status::Hovered | button::Status::Pressed);
        button::Style {
            background: Some(Background::Color(fill)),
            text_color: fg,
            border: Border {
                color: if hovered { pal.accent } else { brd },
                width: if hovered { 1.8 } else { 1.0 },
                radius: 14.0.into(),
            },
            ..Default::default()
        }
    });

    if enabled {
        btn.on_press(Message::OpenColorPicker(field)).into()
    } else {
        btn.into()
    }
}

fn theme_aa_badge<'a>(
    pal: ThemePalette,
    bg_hex: &str,
    acc_hex: &str,
) -> Element<'a, Message> {
    let bg_col = parse_hex_color(
        bg_hex,
        crate::theme::Rgb8 {
            r: 15,
            g: 17,
            b: 23,
        },
    )
    .to_color(255);
    let acc_col = parse_hex_color(acc_hex, pal.accent_rgb).to_color(255);
    container(text("Aa").size(10.5).color(acc_col))
        .width(22)
        .height(22)
        .align_x(Alignment::Center)
        .align_y(Alignment::Center)
        .style(move |_| container::Style {
            background: Some(Background::Color(bg_col)),
            border: Border {
                color: acc_col,
                width: 1.5,
                radius: 11.0.into(),
            },
            ..Default::default()
        })
        .into()
}

fn appearance_row<'a>(
    pal: ThemePalette,
    label_text: &'a str,
    right_ctrl: Element<'a, Message>,
    divider: bool,
) -> Element<'a, Message> {
    let row_el = row![
        text(label_text).size(15.0).color(pal.text),
        horizontal_space(),
        right_ctrl,
    ]
    .spacing(14)
    .align_y(Alignment::Center);

    let row_box = container(row_el).width(Length::Fill).padding([14, 4]);
    if divider {
        let sep_col = Color {
            a: (pal.border.a * 0.7).clamp(0.05, 0.22),
            ..pal.border
        };
        let sep = container(vertical_space())
            .width(Length::Fill)
            .height(1)
            .style(move |_| container::Style {
                background: Some(Background::Color(sep_col)),
                ..Default::default()
            });
        column![row_box, sep].width(Length::Fill).into()
    } else {
        row_box.into()
    }
}

pub fn view_settings<'a>(props: SettingsViewProps<'a>) -> Element<'a, Message> {
    let pal = props.pal;
    let lang = props.lang;

    let gen_active = props.active_tab == SettingsTab::General;
    let app_active = props.active_tab == SettingsTab::Appearance;

    let nav_general = button(
        row![
            svg_icon(
                icons::SETTINGS,
                16.0,
                if gen_active { pal.text } else { pal.muted_text }
            ),
            text(t(lang, "SettingsTabGeneral")).size(15.5),
        ]
        .spacing(10)
        .align_y(Alignment::Center),
    )
    .width(Length::Fill)
    .padding([13, 16])
    .style(sidebar_nav_style(pal, gen_active))
    .on_press(Message::SwitchSettingsTab(SettingsTab::General));

    let nav_appearance = button(
        row![
            svg_icon(
                icons::PALETTE,
                16.0,
                if app_active { pal.text } else { pal.muted_text }
            ),
            text(t(lang, "SettingsTabAppearance")).size(15.5),
        ]
        .spacing(10)
        .align_y(Alignment::Center),
    )
    .width(Length::Fill)
    .padding([13, 16])
    .style(sidebar_nav_style(pal, app_active))
    .on_press(Message::SwitchSettingsTab(SettingsTab::Appearance));

    // Telegram & GitHub icons live at bottom of Settings Sidebar (matching _source/)
    let tg_btn = tooltip(
        button(
            container(image(telegram_icon_handle()).width(40).height(40))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(48)
        .height(48)
        .padding(0)
        .style(move |_, status| {
            let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
            button::Style {
                background: Some(Background::Color(if hovered {
                    pal.hover
                } else {
                    Color::TRANSPARENT
                })),
                border: Border {
                    color: if hovered { pal.accent_border } else { Color::TRANSPARENT },
                    width: if hovered { 1.2 } else { 0.0 },
                    radius: 14.0.into(),
                },
                ..Default::default()
            }
        })
        .on_press(Message::OpenUrl("https://t.me/clear_hub".to_string())),
        container(text(t(lang, "BtnTelegramTip")).size(12).color(pal.text))
            .padding([6, 10])
            .style(card_style(pal, 10.0)),
        tooltip::Position::Top,
    );

    let gh_btn = tooltip(
        button(
            container(image(github_icon_handle()).width(40).height(40))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(48)
        .height(48)
        .padding(0)
        .style(move |_, status| {
            let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
            button::Style {
                background: Some(Background::Color(if hovered {
                    pal.hover
                } else {
                    Color::TRANSPARENT
                })),
                border: Border {
                    color: if hovered { pal.accent_border } else { Color::TRANSPARENT },
                    width: if hovered { 1.2 } else { 0.0 },
                    radius: 14.0.into(),
                },
                ..Default::default()
            }
        })
        .on_press(Message::OpenUrl("https://github.com/CClearHub".to_string())),
        container(text(t(lang, "BtnGitHubTip")).size(12).color(pal.text))
            .padding([6, 10])
            .style(card_style(pal, 10.0)),
        tooltip::Position::Top,
    );

    let sidebar = container(
        column![
            text(t(lang, "SettingsTitle")).size(20).color(pal.text),
            nav_general,
            nav_appearance,
            vertical_space(),
            container(row![tg_btn, gh_btn].spacing(18).align_y(Alignment::Center))
                .width(Length::Fill)
                .center_x(Length::Fill),
        ]
        .spacing(12),
    )
    .width(228)
    .height(Length::Fill)
    .padding(Padding {
        top: 20.0,
        right: 16.0,
        bottom: 18.0,
        left: 16.0,
    })
    .style(sidebar_style(pal));

    let header_title = match props.active_tab {
        SettingsTab::General => t(lang, "SettingsTabGeneral"),
        SettingsTab::Appearance => t(lang, "SettingsTabAppearance"),
    };

    let right_header = row![
        text(header_title).size(22).color(pal.text),
        horizontal_space(),
        button(
            container(svg_icon(icons::CLOSE, 14.0, pal.muted_text))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(34)
        .height(34)
        .padding(0)
        .style(move |_, status| {
            let bg = match status {
                button::Status::Hovered | button::Status::Pressed => pal.hover,
                _ => Color::TRANSPARENT,
            };
            button::Style {
                background: Some(Background::Color(bg)),
                border: Border {
                    radius: 17.0.into(),
                    ..Default::default()
                },
                ..Default::default()
            }
        })
        .on_press(Message::CloseOverlay),
    ]
    .align_y(Alignment::Center);

    let scroll_body: Element<'_, Message> = match props.active_tab {
        SettingsTab::General => build_general_tab(&props),
        SettingsTab::Appearance => build_appearance_tab(&props),
    };

    let right_pane = column![
        right_header,
        scrollable(container(scroll_body).padding(Padding {
            top: 4.0,
            right: 16.0,
            bottom: 28.0,
            left: 2.0,
        }))
        .direction(scrollable::Direction::Vertical(
            scrollable::Scrollbar::new()
                .width(6)
                .scroller_width(6)
                .spacing(8),
        ))
        .style(scroll_style(pal))
        .width(Length::Fill)
        .height(Length::Fill),
    ]
    .spacing(16)
    .width(Length::Fill)
    .height(Length::Fill);

    let two_cols = props.win_width >= 1520.0;
    let modal_max_w = if two_cols { 1620.0 } else { 1040.0 };

    let modal_card = container(
        row![
            sidebar,
            container(right_pane).padding(Padding {
                top: 20.0,
                right: 20.0,
                bottom: 16.0,
                left: 22.0,
            }),
        ]
        .height(Length::Fill),
    )
    .max_width(modal_max_w)
    .width(Length::Fill)
    .height(Length::Fill)
    .style(modal_style(pal));

    let blocked = mouse_area(modal_card).on_press(Message::NoOp);
    let outer_pad = if two_cols {
        Padding {
            top: 38.0,
            right: 28.0,
            bottom: 24.0,
            left: 28.0,
        }
    } else {
        Padding {
            top: 38.0,
            right: 36.0,
            bottom: 24.0,
            left: 36.0,
        }
    };

    let centered = container(blocked)
        .width(Length::Fill)
        .height(Length::Fill)
        .padding(outer_pad)
        .center_x(Length::Fill)
        .center_y(Length::Fill);

    opaque(
        mouse_area(
            container(centered)
                .width(Length::Fill)
                .height(Length::Fill)
                .style(|_| container::Style {
                    background: Some(Background::Color(Color::from_rgba8(0, 0, 0, 0.56))),
                    ..Default::default()
                }),
        )
        .on_press(Message::CloseOverlay),
    )
}

fn build_general_tab<'a>(props: &SettingsViewProps<'a>) -> Element<'a, Message> {
    let pal = props.pal;
    let lang = props.lang;
    let cfg = props.cfg;

    // 1. Application Settings (Header above box)
    let lang_ru = t(lang, "LangNameRu").to_string();
    let lang_en = t(lang, "LangNameEn").to_string();
    let lang_sel = Some(if lang == Language::En {
        lang_en.clone()
    } else {
        lang_ru.clone()
    });
    let lang_opts = vec![lang_ru, lang_en.clone()];

    let sec1_box = container(
        row![
            text(t(lang, "LanguageLabel")).size(15.0).color(pal.text),
            horizontal_space(),
            pick_list(lang_opts, lang_sel, move |s| {
                Message::SetLanguage(if s == lang_en {
                    Language::En
                } else {
                    Language::Ru
                })
            })
            .width(250)
            .text_size(14.5)
            .padding([9, 14])
            .style(pick_style(pal))
            .menu_style(pick_menu_style(pal)),
        ]
        .spacing(14)
        .align_y(Alignment::Center),
    )
    .width(Length::Fill)
    .padding([18, 22])
    .style(card_style(pal, 16.0));

    let sec1 = column![
        section_header_above(pal, lang, "OtherTitle", "InfoSettingsTitle", "InfoSettingsDesc"),
        sec1_box,
    ]
    .spacing(8)
    .width(Length::Fill);

    // 2. Scanning Options (Header above box)
    let sec2_box = container(
        column![
            checkbox(t(lang, "OverrideMaxThreads"), cfg.override_max_threads)
                .on_toggle(Message::ToggleOverrideThreads)
                .style(chk_style(pal))
                .text_size(15.0),
            checkbox(t(lang, "ExcludeScreenshots"), cfg.exclude_store_screenshots)
                .on_toggle(Message::ToggleExcludeScreenshots)
                .style(chk_style(pal))
                .text_size(15.0),
            checkbox(t(lang, "ShowDeselected"), cfg.show_deselected_games)
                .on_toggle(Message::ToggleShowDeselected)
                .style(chk_style(pal))
                .text_size(15.0),
            checkbox(t(lang, "ShowUnchanged"), cfg.show_unchanged_games)
                .on_toggle(Message::ToggleShowUnchanged)
                .style(chk_style(pal))
                .text_size(15.0),
            checkbox(t(lang, "ShowUnscanned"), cfg.show_unscanned_games)
                .on_toggle(Message::ToggleShowUnscanned)
                .style(chk_style(pal))
                .text_size(15.0),
            container(text(t(lang, "ExcludeCloudHeader")).size(13).color(pal.subtle_text))
                .padding(Padding {
                    top: 6.0,
                    right: 0.0,
                    bottom: 0.0,
                    left: 0.0,
                }),
            row![
                checkbox("Epic", cfg.cloud_exclude_epic)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Epic, v))
                    .style(chk_style(pal))
                    .text_size(14.5),
                checkbox("GOG", cfg.cloud_exclude_gog)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Gog, v))
                    .style(chk_style(pal))
                    .text_size(14.5),
                checkbox("Origin / EA", cfg.cloud_exclude_origin)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Origin, v))
                    .style(chk_style(pal))
                    .text_size(14.5),
                checkbox("Steam", cfg.cloud_exclude_steam)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Steam, v))
                    .style(chk_style(pal))
                    .text_size(14.5),
                checkbox("Uplay", cfg.cloud_exclude_uplay)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Uplay, v))
                    .style(chk_style(pal))
                    .text_size(14.5),
            ]
            .spacing(16)
            .align_y(Alignment::Center),
        ]
        .spacing(8),
    )
    .width(Length::Fill)
    .padding([20, 22])
    .style(card_style(pal, 16.0));

    let sec2 = column![
        section_header_above(
            pal,
            lang,
            "SectionScanning",
            "InfoScanningTitle",
            "InfoScanningDesc"
        ),
        sec2_box,
    ]
    .spacing(8)
    .width(Length::Fill);

    // 3. Backup Parameters (Retention Full + Diff on ONE row, Check Updates on ONE row)
    let fmt_simple = t(lang, "FormatSimple").to_string();
    let fmt_zip = t(lang, "FormatZip").to_string();
    let fmt_both = t(lang, "FormatBoth").to_string();
    let fmt_sel = Some(match cfg.backup_format.as_str() {
        "simple" => fmt_simple.clone(),
        "zip" => fmt_zip.clone(),
        _ => fmt_both.clone(),
    });
    let fmt_opts = vec![fmt_simple.clone(), fmt_zip.clone(), fmt_both];

    let sec3_box = container(
        column![
            row![
                text(t(lang, "RetentionFull")).size(13).color(pal.subtle_text),
                button(text("-").size(13))
                    .padding([3, 10])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::AdjustFullLimit(-1)),
                text(cfg.max_zip_archives_to_keep.to_string())
                    .size(14)
                    .color(pal.text),
                button(text("+").size(13))
                    .padding([3, 10])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::AdjustFullLimit(1)),
                horizontal_space(),
                text(t(lang, "RetentionDiff")).size(13).color(pal.subtle_text),
                button(text("-").size(13))
                    .padding([3, 10])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::AdjustDiffLimit(-1)),
                text(cfg.differential_limit.to_string())
                    .size(14)
                    .color(pal.text),
                button(text("+").size(13))
                    .padding([3, 10])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::AdjustDiffLimit(1)),
            ]
            .spacing(8)
            .align_y(Alignment::Center),
            row![
                text(t(lang, "FormatLabel")).size(13.5).color(pal.subtle_text),
                pick_list(fmt_opts, fmt_sel, move |s| {
                    let val = if s == fmt_simple {
                        "simple"
                    } else if s == fmt_zip {
                        "zip"
                    } else {
                        "both"
                    };
                    Message::SetBackupFormat(val.to_string())
                })
                .width(210)
                .style(pick_style(pal))
                .menu_style(pick_menu_style(pal)),
            ]
            .spacing(12)
            .align_y(Alignment::Center),
            checkbox(t(lang, "AutoStartup"), cfg.auto_on_startup)
                .on_toggle(Message::ToggleAutoStartup)
                .style(chk_style(pal))
                .text_size(15.0),
            checkbox(t(lang, "AutoShutdown"), cfg.auto_on_shutdown)
                .on_toggle(Message::ToggleAutoShutdown)
                .style(chk_style(pal))
                .text_size(15.0),
            checkbox(t(lang, "OnlyConstructive"), cfg.only_constructive)
                .on_toggle(Message::ToggleOnlyConstructive)
                .style(chk_style(pal))
                .text_size(15.0),
            checkbox(t(lang, "LightModsMode"), cfg.light_mods_mode)
                .on_toggle(Message::ToggleLightMods)
                .style(chk_style(pal))
                .text_size(15.0),
            row![
                checkbox(t(lang, "AutoCheckUpdates"), cfg.auto_check_updates)
                    .on_toggle(Message::ToggleAutoUpdates)
                    .style(chk_style(pal))
                    .text_size(15.0),
                horizontal_space(),
                button(text(t(lang, "BtnCheckUpdates")).size(12.5))
                    .padding([6, 14])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::CheckUpdatesNow),
            ]
            .spacing(10)
            .align_y(Alignment::Center),
            row![
                text(t(lang, "StoragePathLabel"))
                    .size(13)
                    .color(pal.subtle_text),
                text_input("Storage", &cfg.backup_folder)
                    .on_input(Message::BackupFolderChanged)
                    .padding([7, 10])
                    .width(Length::Fill)
                    .style(input_style(pal)),
                button(text(t(lang, "BtnBrowse")).size(12.5))
                    .padding([7, 14])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::BrowseBackupFolder),
            ]
            .spacing(10)
            .align_y(Alignment::Center),
        ]
        .spacing(9),
    )
    .width(Length::Fill)
    .padding([20, 22])
    .style(card_style(pal, 16.0));

    let sec3 = column![
        section_header_above(pal, lang, "SectionBackup", "InfoBackupTitle", "InfoBackupDesc"),
        sec3_box,
    ]
    .spacing(8)
    .width(Length::Fill);

    // 4. Manifest Database (Header above box, calm dark update button)
    let sec4_box = container(
        column![
            row![
                text_input("", &cfg.manifest_url)
                    .on_input(Message::ManifestUrlChanged)
                    .padding([7, 10])
                    .width(Length::Fill)
                    .style(input_style(pal)),
                button(
                    row![
                        svg_icon(icons::REFRESH, 14.0, pal.text),
                        text(t(lang, "BtnUpdateManifest")).size(12.5),
                    ]
                    .spacing(6)
                    .align_y(Alignment::Center),
                )
                .padding([7, 14])
                .style(secondary_button_style(pal, 10.0))
                .on_press_maybe((!props.is_busy).then_some(Message::UpdateManifestNow)),
            ]
            .spacing(10)
            .align_y(Alignment::Center),
            text(format!(
                "{} {}   •   {} {}",
                t(lang, "ManifestChecked"),
                cfg.manifest_last_checked,
                t(lang, "ManifestUpdated"),
                cfg.manifest_last_updated
            ))
            .size(12)
            .color(pal.muted_text),
        ]
        .spacing(10),
    )
    .width(Length::Fill)
    .padding([20, 22])
    .style(card_style(pal, 16.0));

    let sec4 = column![
        section_header_above(
            pal,
            lang,
            "SectionManifest",
            "InfoManifestTitle",
            "InfoManifestDesc"
        ),
        sec4_box,
    ]
    .spacing(8)
    .width(Length::Fill);

    // 5. Cloud Storage (Rclone)
    let (rclone_icon, rclone_col, rclone_status_str) = if props.rclone_checking {
        let msg = if lang == Language::En {
            "Checking rclone status...".to_string()
        } else {
            "Проверка статуса Rclone...".to_string()
        };
        (icons::INFO_OUTLINE, pal.muted_text, msg)
    } else if let Some(fp) = props.rclone_found_path {
        let ver = props.rclone_version.unwrap_or("rclone");
        let msg = format!(
            "{} ({})",
            t(lang, "RcloneFound").replace("{0}", ver),
            truncate_middle(fp, 44)
        );
        (icons::CHECK_CIRCLE, pal.accent_light, msg)
    } else {
        (
            icons::WARNING,
            pal.muted_text,
            t(lang, "RcloneNotFound").to_string(),
        )
    };

    let unavailable_opt = t(lang, "RcloneDropdownUnavailable").to_string();
    let remote_opts: Vec<String> = if props.rclone_remotes.is_empty() {
        vec![unavailable_opt.clone()]
    } else {
        props.rclone_remotes.to_vec()
    };
    let remote_sel = if props.rclone_remotes.is_empty() {
        Some(unavailable_opt)
    } else if cfg.rclone_remote.trim().is_empty() {
        None
    } else {
        Some(cfg.rclone_remote.clone())
    };
    let remote_placeholder = if lang == Language::En {
        "Select remote..."
    } else {
        "Выберите диск..."
    };

    let sec5_box = container(
        column![
            row![
                text(t(lang, "RcloneLabel")).size(13).color(pal.subtle_text),
                text_input("rclone.exe", &cfg.rclone_path)
                    .on_input(Message::RclonePathChanged)
                    .padding([7, 10])
                    .width(Length::Fill)
                    .style(input_style(pal)),
                button(
                    row![
                        svg_icon(icons::FOLDER, 13.0, pal.text),
                        text(t(lang, "BtnBrowseRclone")).size(12.5),
                    ]
                    .spacing(6)
                    .align_y(Alignment::Center),
                )
                .padding([7, 12])
                .style(secondary_button_style(pal, 10.0))
                .on_press(Message::BrowseRcloneExe),
                button(text(t(lang, "BtnGetRclone")).size(12.5))
                    .padding([7, 12])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::DownloadRclone),
            ]
            .spacing(8)
            .align_y(Alignment::Center),
            container(
                row![
                    svg_icon(rclone_icon, 14.0, rclone_col),
                    text(rclone_status_str).size(12).color(rclone_col),
                ]
                .spacing(7)
                .align_y(Alignment::Center),
            )
            .width(Length::Fill)
            .padding([7, 10])
            .style(move |_| container::Style {
                background: Some(Background::Color(pal.control)),
                border: Border {
                    color: pal.border,
                    width: 1.0,
                    radius: 8.0.into(),
                },
                ..Default::default()
            }),
            row![
                text(t(lang, "CloudRemoteLabel"))
                    .size(13)
                    .color(pal.subtle_text),
                pick_list(remote_opts, remote_sel, Message::SetRcloneRemote)
                    .placeholder(remote_placeholder)
                    .width(190)
                    .style(pick_style(pal))
                    .menu_style(pick_menu_style(pal)),
                text(t(lang, "CloudArgsLabel"))
                    .size(13)
                    .color(pal.subtle_text),
                text_input("--fast-list --ignore-checksum", &cfg.rclone_args)
                    .on_input(Message::RcloneArgsChanged)
                    .padding([7, 10])
                    .width(Length::Fill)
                    .style(input_style(pal)),
            ]
            .spacing(10)
            .align_y(Alignment::Center),
            row![
                button(
                    row![
                        svg_icon(icons::BOLT, 14.0, pal.text),
                        text(t(lang, "BtnSyncCloudNow")).size(13),
                    ]
                    .spacing(6)
                    .align_y(Alignment::Center),
                )
                .padding([8, 16])
                .style(secondary_button_style(pal, 10.0))
                .on_press_maybe((!props.is_busy).then_some(Message::SyncCloudNow)),
                checkbox(t(lang, "ChkSyncCloudOnBackup"), cfg.sync_cloud_on_backup)
                    .on_toggle(Message::ToggleSyncCloudOnBackup)
                    .style(chk_style(pal))
                    .text_size(14.5),
            ]
            .spacing(14)
            .align_y(Alignment::Center),
        ]
        .spacing(10),
    )
    .width(Length::Fill)
    .padding([20, 22])
    .style(card_style(pal, 16.0));

    let sec5 = column![
        section_header_above(pal, lang, "SectionCloud", "InfoCloudTitle", "InfoCloudDesc"),
        sec5_box,
    ]
    .spacing(8)
    .width(Length::Fill);

    // 6. Roots
    let store_opts: Vec<String> = STORE_DISPLAY_OPTIONS.iter().map(|s| (*s).to_string()).collect();
    let mut roots_col = column![].spacing(8);

    for (idx, r) in cfg.roots.iter().enumerate() {
        let disp_store = display_store_name(&r.store).to_string();
        let path_disp = truncate_middle(&r.path, 52);
        let path_node = tooltip(
            text(path_disp).size(13).color(pal.text),
            container(text(&r.path).size(12).color(pal.text))
                .padding([5, 9])
                .style(card_style(pal, 10.0)),
            tooltip::Position::Top,
        );
        roots_col = roots_col.push(
            row![
                container(path_node).width(Length::Fill),
                pick_list(store_opts.clone(), Some(disp_store), move |st| {
                    Message::SetRootStore(idx, st)
                })
                .width(136)
                .style(pick_style(pal))
                .menu_style(pick_menu_style(pal)),
                neutral_remove_btn(pal, Message::RemoveRootFolder(idx)),
            ]
            .spacing(8)
            .align_y(Alignment::Center),
        );
    }
    roots_col = roots_col.push(plus_button(
        pal,
        t(lang, "BtnAddRoot"),
        12.5,
        [7, 14],
        Message::AddRootFolder,
    ));
    let sec6_box = container(roots_col)
        .width(Length::Fill)
        .padding([16, 18])
        .style(card_style(pal, 16.0));

    let sec6 = column![
        section_header_above(pal, lang, "SectionRoots", "InfoRootsTitle", "InfoRootsDesc"),
        sec6_box,
    ]
    .spacing(8)
    .width(Length::Fill);

    // 7. Exclusions
    let mut excl_col = column![text(t(lang, "ExclusionPaths")).size(13).color(pal.subtle_text)].spacing(8);

    if cfg.exclusion_paths.is_empty() {
        excl_col = excl_col.push(text(t(lang, "NoExclusions")).size(12).color(pal.muted_text));
    } else {
        for (idx, ex) in cfg.exclusion_paths.iter().enumerate() {
            excl_col = excl_col.push(
                row![
                    text(truncate_middle(ex, 56))
                        .size(12.5)
                        .color(pal.text)
                        .width(Length::Fill),
                    neutral_remove_btn(pal, Message::RemoveExclusionPath(idx)),
                ]
                .spacing(8)
                .align_y(Alignment::Center),
            );
        }
    }
    excl_col = excl_col.push(
        row![
            plus_button(
                pal,
                t(lang, "BtnAddExFolder"),
                12.0,
                [6, 12],
                Message::AddExclusionFolder
            ),
            plus_button(
                pal,
                t(lang, "BtnAddExFile"),
                12.0,
                [6, 12],
                Message::AddExclusionFile
            ),
            plus_button(
                pal,
                t(lang, "BtnAddExManual"),
                12.0,
                [6, 12],
                Message::OpenPrompt(PromptTarget::ExclusionPath)
            ),
        ]
        .spacing(8),
    );

    excl_col = excl_col.push(
        text(t(lang, "ExclusionRegistry"))
            .size(13)
            .color(pal.subtle_text),
    );
    if cfg.exclusion_registry.is_empty() {
        excl_col = excl_col.push(text(t(lang, "NoExclusions")).size(12).color(pal.muted_text));
    } else {
        for (idx, rk) in cfg.exclusion_registry.iter().enumerate() {
            excl_col = excl_col.push(
                row![
                    text(truncate_middle(rk, 56))
                        .size(12.5)
                        .color(pal.text)
                        .width(Length::Fill),
                    neutral_remove_btn(pal, Message::RemoveExclusionRegistry(idx)),
                ]
                .spacing(8)
                .align_y(Alignment::Center),
            );
        }
    }
    excl_col = excl_col.push(plus_button(
        pal,
        t(lang, "BtnAddExRegistry"),
        12.0,
        [6, 12],
        Message::OpenPrompt(PromptTarget::ExclusionRegistry),
    ));
    let sec7_box = container(excl_col)
        .width(Length::Fill)
        .padding([16, 18])
        .style(card_style(pal, 16.0));

    let sec7 = column![
        section_header_above(
            pal,
            lang,
            "SectionExclusions",
            "InfoExclusionsTitle",
            "InfoExclusionsDesc"
        ),
        sec7_box,
    ]
    .spacing(8)
    .width(Length::Fill);

    // 8. Redirects
    let mut redir_col = column![checkbox(
        t(lang, "ReverseRedirects"),
        cfg.reverse_redirects_on_restore
    )
    .on_toggle(Message::ToggleReverseRedirects)
    .style(chk_style(pal))
    .text_size(13)]
    .spacing(8);

    if cfg.redirects.is_empty() {
        redir_col = redir_col.push(text(t(lang, "NoRedirects")).size(12).color(pal.muted_text));
    } else {
        for (idx, rd) in cfg.redirects.iter().enumerate() {
            redir_col = redir_col.push(
                row![
                    text(format!("{} -> {}", rd.source, rd.target))
                        .size(12.5)
                        .color(pal.text)
                        .width(Length::Fill),
                    neutral_remove_btn(pal, Message::RemoveRedirect(idx)),
                ]
                .spacing(8)
                .align_y(Alignment::Center),
            );
        }
    }
    redir_col = redir_col.push(plus_button(
        pal,
        t(lang, "BtnAddRedirect"),
        12.5,
        [7, 14],
        Message::OpenAddRedirect,
    ));
    let sec8_box = container(redir_col)
        .width(Length::Fill)
        .padding([16, 18])
        .style(card_style(pal, 16.0));

    let sec8 = column![
        section_header_above(
            pal,
            lang,
            "SectionRedirects",
            "InfoRedirectsTitle",
            "InfoRedirectsDesc"
        ),
        sec8_box,
    ]
    .spacing(8)
    .width(Length::Fill);

    if props.win_width >= 1520.0 {
        let left_col = column![sec1, sec2, sec3, sec4]
            .spacing(16)
            .width(Length::FillPortion(1));
        let right_col = column![sec5, sec6, sec7, sec8]
            .spacing(16)
            .width(Length::FillPortion(1));
        row![left_col, right_col]
            .spacing(18)
            .width(Length::Fill)
            .into()
    } else {
        column![sec1, sec2, sec3, sec4, sec5, sec6, sec7, sec8]
            .spacing(16)
            .width(Length::Fill)
            .into()
    }
}

fn build_appearance_tab<'a>(props: &SettingsViewProps<'a>) -> Element<'a, Message> {
    let pal = props.pal;
    let lang = props.lang;
    let cfg = props.cfg;

    // 1. Visual Section Header ABOVE card
    let vis_header = text(t(lang, "AppearanceSectionVisual"))
        .size(17.5)
        .color(pal.text);

    // 1a. Mode Segmented Control (Sun / Moon / Monitor icons)
    let is_l = cfg.theme_mode == "light";
    let is_d = cfg.theme_mode == "dark";
    let is_s = cfg.theme_mode == "system";

    let mode_seg = container(
        row![
            button(
                row![
                    svg_icon(
                        icons::SUN,
                        13.0,
                        if is_l { pal.text } else { pal.subtle_text }
                    ),
                    text(t(lang, "ModeLight")).size(14.0),
                ]
                .spacing(6)
                .align_y(Alignment::Center),
            )
            .padding([8, 15])
            .style(segmented_btn_style(pal, is_l))
            .on_press(Message::SetThemeMode("light".to_string())),
            button(
                row![
                    svg_icon(
                        icons::MOON,
                        14.0,
                        if is_d { pal.text } else { pal.subtle_text }
                    ),
                    text(t(lang, "ModeDark")).size(14.0),
                ]
                .spacing(6)
                .align_y(Alignment::Center),
            )
            .padding([8, 15])
            .style(segmented_btn_style(pal, is_d))
            .on_press(Message::SetThemeMode("dark".to_string())),
            button(
                row![
                    svg_icon(
                        icons::MONITOR,
                        14.0,
                        if is_s { pal.text } else { pal.subtle_text }
                    ),
                    text(t(lang, "ModeSystem")).size(14.0),
                ]
                .spacing(6)
                .align_y(Alignment::Center),
            )
            .padding([8, 15])
            .style(segmented_btn_style(pal, is_s))
            .on_press(Message::SetThemeMode("system".to_string())),
        ]
        .spacing(4)
        .align_y(Alignment::Center),
    )
    .padding(3)
    .style(move |_| container::Style {
        background: Some(Background::Color(pal.control)),
        border: Border {
            color: pal.border,
            width: 1.0,
            radius: 12.0.into(),
        },
        ..Default::default()
    });

    // 1b. Theme Preset Dropdown with circular Aa badges
    let custom_lbl = t(lang, "ThemeCustom").to_string();
    let cur_preset_info = THEME_PRESETS.iter().find(|p| p.name == cfg.theme_preset);
    let (cur_name, cur_bg_hex, cur_acc_hex) = match cur_preset_info {
        Some(p) => (p.name.to_string(), p.background_hex, p.accent_hex),
        None => (
            custom_lbl.clone(),
            cfg.custom_background_color.as_str(),
            cfg.custom_accent_color.as_str(),
        ),
    };
    let dd_open = props.theme_dropdown_open;
    let theme_pick = button(
        row![
            theme_aa_badge(pal, cur_bg_hex, cur_acc_hex),
            text(cur_name).size(14.5).color(pal.text),
            horizontal_space(),
            svg_icon(
                if dd_open {
                    icons::CHEVRON_UP
                } else {
                    icons::CHEVRON_DOWN
                },
                11.0,
                pal.subtle_text
            ),
        ]
        .spacing(10)
        .align_y(Alignment::Center),
    )
    .width(245)
    .padding([9, 14])
    .style(move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        button::Style {
            background: Some(Background::Color(if hovered {
                pal.hover
            } else {
                pal.control
            })),
            text_color: pal.text,
            border: Border {
                color: if dd_open || hovered {
                    pal.accent
                } else {
                    pal.border
                },
                width: if dd_open || hovered { 1.6 } else { 1.0 },
                radius: 12.0.into(),
            },
            ..Default::default()
        }
    })
    .on_press(Message::ToggleThemeDropdown);

    // 1c. Accent, Background, Text color rows (Reset + HEX Pill opening Color Picker)
    let accent_ctrl = row![
        button(text(t(lang, "BtnResetColor")).size(12))
            .padding([5, 11])
            .style(move |_, status| {
                let bg = match status {
                    button::Status::Hovered | button::Status::Pressed => pal.hover,
                    _ => Color::TRANSPARENT,
                };
                button::Style {
                    background: Some(Background::Color(bg)),
                    text_color: pal.subtle_text,
                    border: Border {
                        radius: 8.0.into(),
                        ..Default::default()
                    },
                    ..Default::default()
                }
            })
            .on_press(Message::ResetColorField(ColorField::Accent)),
        color_hex_pill(pal, &cfg.accent_color, ColorField::Accent, true),
    ]
    .spacing(8)
    .align_y(Alignment::Center);

    let bg_ctrl = row![
        button(text(t(lang, "BtnResetColor")).size(12))
            .padding([5, 11])
            .style(move |_, status| {
                let bg = match status {
                    button::Status::Hovered | button::Status::Pressed => pal.hover,
                    _ => Color::TRANSPARENT,
                };
                button::Style {
                    background: Some(Background::Color(bg)),
                    text_color: pal.subtle_text,
                    border: Border {
                        radius: 8.0.into(),
                        ..Default::default()
                    },
                    ..Default::default()
                }
            })
            .on_press(Message::ResetColorField(ColorField::Background)),
        color_hex_pill(pal, &cfg.background_color, ColorField::Background, true),
    ]
    .spacing(8)
    .align_y(Alignment::Center);

    let txt_ctrl = row![
        button(text(t(lang, "BtnResetColor")).size(12))
            .padding([5, 11])
            .style(move |_, status| {
                let bg = match status {
                    button::Status::Hovered | button::Status::Pressed => pal.hover,
                    _ => Color::TRANSPARENT,
                };
                button::Style {
                    background: Some(Background::Color(bg)),
                    text_color: pal.subtle_text,
                    border: Border {
                        radius: 8.0.into(),
                        ..Default::default()
                    },
                    ..Default::default()
                }
            })
            .on_press(Message::ResetColorField(ColorField::Text)),
        color_hex_pill(pal, &cfg.text_color, ColorField::Text, true),
    ]
    .spacing(8)
    .align_y(Alignment::Center);

    // 1d. Contrast slider + numeric badge
    let contrast_ctrl = row![
        slider(0..=100, cfg.contrast.clamp(0, 100) as u8, Message::SetContrast)
            .style(sld_style(pal))
            .width(185),
        container(text(cfg.contrast.to_string()).size(14.0).color(pal.text))
            .width(50)
            .padding([6, 8])
            .align_x(Alignment::Center)
            .style(move |_| container::Style {
                background: Some(Background::Color(pal.control)),
                border: Border {
                    color: pal.border,
                    width: 1.0,
                    radius: 10.0.into(),
                },
                ..Default::default()
            }),
    ]
    .spacing(10)
    .align_y(Alignment::Center);

    // 1e. Glass dropdown
    let glass_off = t(lang, "GlassOff").to_string();
    let glass_tr = t(lang, "GlassTransparent").to_string();
    let glass_fr = t(lang, "GlassFrosted").to_string();
    let glass_bl = t(lang, "GlassBlurred").to_string();
    let glass_lq = t(lang, "GlassLiquid").to_string();
    let glass_l3 = t(lang, "GlassLiquid3D").to_string();

    let cur_glass = Some(match cfg.glass_style.as_str() {
        "transparent" => glass_tr.clone(),
        "frosted" => glass_fr.clone(),
        "blurred" => glass_bl.clone(),
        "liquid" => glass_lq.clone(),
        "liquid3d" => glass_l3.clone(),
        _ => glass_off.clone(),
    });
    let glass_labels = vec![glass_off, glass_tr, glass_fr, glass_bl, glass_lq, glass_l3];

    let glass_pick = pick_list(glass_labels, cur_glass, move |chosen| {
        let code = match chosen.as_str() {
            x if x == t(lang, "GlassTransparent") => "transparent",
            x if x == t(lang, "GlassFrosted") => "frosted",
            x if x == t(lang, "GlassBlurred") => "blurred",
            x if x == t(lang, "GlassLiquid") => "liquid",
            x if x == t(lang, "GlassLiquid3D") => "liquid3d",
            _ => "off",
        };
        Message::SetGlassStyle(code.to_string())
    })
    .width(245)
    .text_size(14.5)
    .padding([9, 14])
    .style(pick_style(pal))
    .menu_style(pick_menu_style(pal));

    // 1f. Animated BG: Color HEX pill + Toggle switch
    let anim_ctrl = row![
        color_hex_pill(
            pal,
            &cfg.constellation_color,
            ColorField::Constellation,
            cfg.enable_background_animation
        ),
        pill_toggle(pal, cfg.enable_background_animation, Message::ToggleBgAnim),
    ]
    .spacing(12)
    .align_y(Alignment::Center);

    let mut vis_rows = vec![
        appearance_row(pal, t(lang, "ModeLabel"), mode_seg.into(), true),
        appearance_row(pal, t(lang, "ThemePresetLabel"), theme_pick.into(), !dd_open),
    ];

    if dd_open {
        let mut dd_col = column![].spacing(2).width(Length::Fill);
        for p in THEME_PRESETS {
            let active = cfg.theme_preset == p.name;
            let row_btn = button(
                row![
                    theme_aa_badge(pal, p.background_hex, p.accent_hex),
                    text(p.name).size(14.0),
                    horizontal_space(),
                ]
                .spacing(10)
                .align_y(Alignment::Center),
            )
            .width(Length::Fill)
            .padding([8, 12])
            .style(move |_, status| {
                let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
                let (bg, fg) = if active {
                    (pal.accent, pal.accent_on_text)
                } else if hovered {
                    (pal.hover, pal.text)
                } else {
                    (Color::TRANSPARENT, pal.text)
                };
                button::Style {
                    background: Some(Background::Color(bg)),
                    text_color: fg,
                    border: Border {
                        radius: 10.0.into(),
                        ..Default::default()
                    },
                    ..Default::default()
                }
            })
            .on_press(Message::SetThemePreset(p.name.to_string()));
            dd_col = dd_col.push(row_btn);
        }

        let custom_active = !THEME_PRESETS.iter().any(|p| p.name == cfg.theme_preset);
        let custom_btn = button(
            row![
                theme_aa_badge(
                    pal,
                    &cfg.custom_background_color,
                    &cfg.custom_accent_color
                ),
                text(custom_lbl).size(14.0),
                horizontal_space(),
            ]
            .spacing(10)
            .align_y(Alignment::Center),
        )
        .width(Length::Fill)
        .padding([8, 12])
        .style(move |_, status| {
            let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
            let (bg, fg) = if custom_active {
                (pal.accent, pal.accent_on_text)
            } else if hovered {
                (pal.hover, pal.text)
            } else {
                (Color::TRANSPARENT, pal.text)
            };
            button::Style {
                background: Some(Background::Color(bg)),
                text_color: fg,
                border: Border {
                    radius: 10.0.into(),
                    ..Default::default()
                },
                ..Default::default()
            }
        })
        .on_press(Message::SetThemePreset(t(lang, "ThemeCustom").to_string()));
        dd_col = dd_col.push(custom_btn);

        let dd_box = container(
            scrollable(dd_col)
                .direction(scrollable::Direction::Vertical(
                    scrollable::Scrollbar::new()
                        .width(6)
                        .scroller_width(6)
                        .spacing(6),
                ))
                .style(scroll_style(pal))
                .height(Length::Shrink),
        )
        .max_height(280.0)
        .width(Length::Fill)
        .padding(6)
        .style(move |_| container::Style {
            background: Some(Background::Color(pal.modal)),
            border: Border {
                color: pal.border,
                width: 1.0,
                radius: 14.0.into(),
            },
            ..Default::default()
        });

        vis_rows.push(
            container(dd_box)
                .padding(Padding {
                    top: 0.0,
                    right: 0.0,
                    bottom: 8.0,
                    left: 0.0,
                })
                .into(),
        );
    }

    vis_rows.extend([
        appearance_row(pal, t(lang, "AccentLabel"), accent_ctrl.into(), true),
        appearance_row(pal, t(lang, "BackgroundLabel"), bg_ctrl.into(), true),
        appearance_row(pal, t(lang, "TextColorLabel"), txt_ctrl.into(), true),
        appearance_row(pal, t(lang, "ContrastLabel"), contrast_ctrl.into(), true),
        appearance_row(pal, t(lang, "GlassThemeLabel"), glass_pick.into(), true),
        appearance_row(pal, t(lang, "AnimatedBgLabel"), anim_ctrl.into(), false),
    ]);

    let vis_card = container(column(vis_rows).spacing(0))
    .width(Length::Fill)
    .padding([6, 22])
    .style(card_style(pal, 16.0));

    let vis_section = column![vis_header, vis_card].spacing(10).width(Length::Fill);

    // 2. Wallpaper Section Header ABOVE card (with Choose / Remove buttons on right)
    let wp_btn_lbl = if cfg.wallpaper_path.trim().is_empty() {
        t(lang, "BtnChooseWallpaper")
    } else {
        t(lang, "BtnReplaceWallpaper")
    };
    let mut wp_btns = row![button(text(wp_btn_lbl).size(14.0))
        .padding([8, 16])
        .style(secondary_button_style(pal, 12.0))
        .on_press(Message::ChooseWallpaper),]
    .spacing(8)
    .align_y(Alignment::Center);

    if !cfg.wallpaper_path.trim().is_empty() {
        wp_btns = wp_btns.push(
            button(text(t(lang, "BtnRemoveWallpaper")).size(14.0))
                .padding([8, 16])
                .style(secondary_button_style(pal, 12.0))
                .on_press(Message::RemoveWallpaper),
        );
    }

    let wp_header = row![
        text(t(lang, "WallpaperTitle")).size(17.5).color(pal.text),
        horizontal_space(),
        wp_btns,
    ]
    .align_y(Alignment::Center);

    // 2a. Two Side-by-Side Live Preview Windows
    let preview_fit = match cfg.wallpaper_scaling.as_str() {
        "fit" | "fit_width" | "fit_height" => ContentFit::Contain,
        "stretch" => ContentFit::Fill,
        "original" => ContentFit::None,
        _ => ContentFit::Cover,
    };

    let build_preview_box = |alpha_pct: i32, inner: Element<'a, Message>| -> Element<'a, Message> {
        let dim_a = 1.0 - (f32::from(alpha_pct.clamp(0, 100) as u8) / 100.0);
        let scrim = container(vertical_space())
            .width(Length::Fill)
            .height(Length::Fill)
            .style(move |_| container::Style {
                background: Some(Background::Color(Color {
                    a: dim_a,
                    ..pal.bg
                })),
                border: Border {
                    radius: 12.0.into(),
                    ..Default::default()
                },
                ..Default::default()
            });

        let mut layers: Vec<Element<'a, Message>> = Vec::new();
        if let Some(h) = props.wp_handle {
            layers.push(
                image(h.clone())
                    .width(Length::Fill)
                    .height(Length::Fill)
                    .content_fit(preview_fit)
                    .into(),
            );
            layers.push(scrim.into());
        } else {
            layers.push(
                container(vertical_space())
                    .width(Length::Fill)
                    .height(Length::Fill)
                    .style(move |_| container::Style {
                        background: Some(Background::Color(pal.bg)),
                        border: Border {
                            radius: 12.0.into(),
                            ..Default::default()
                        },
                        ..Default::default()
                    })
                    .into(),
            );
        }
        layers.push(inner);

        container(stack(layers).width(Length::Fill).height(Length::Fill))
            .width(Length::Fill)
            .height(172)
            .style(move |_| container::Style {
                border: Border {
                    color: pal.border,
                    width: 1.0,
                    radius: 12.0.into(),
                },
                ..Default::default()
            })
            .into()
    };

    let main_pill_inner = container(
        container(text(t(lang, "PreviewMainPlaceholder")).size(12).color(pal.text))
            .width(Length::Fill)
            .padding([7, 14])
            .center_x(Length::Fill)
            .style(card_style(pal, 12.0)),
    )
    .width(Length::Fill)
    .height(Length::Fill)
    .padding(Padding {
        top: 0.0,
        right: 16.0,
        bottom: 12.0,
        left: 16.0,
    })
    .align_y(Alignment::End);

    let settings_preview_inner = container(
        text(t(lang, "PreviewSettingsOverlayText"))
            .size(12)
            .color(pal.text),
    )
    .width(Length::Fill)
    .height(Length::Fill)
    .padding([0, 16])
    .center_x(Length::Fill)
    .center_y(Length::Fill);

    let previews_row = row![
        column![
            text(t(lang, "PreviewMainLabel"))
                .size(12)
                .color(pal.muted_text),
            build_preview_box(cfg.wallpaper_opacity, main_pill_inner.into()),
        ]
        .spacing(6)
        .width(Length::FillPortion(1)),
        column![
            text(t(lang, "PreviewSettingsLabel"))
                .size(12)
                .color(pal.muted_text),
            build_preview_box(
                if cfg.wallpaper_show_on == "main" {
                    0
                } else {
                    cfg.wallpaper_settings_opacity
                },
                settings_preview_inner.into(),
            ),
        ]
        .spacing(6)
        .width(Length::FillPortion(1)),
    ]
    .spacing(16)
    .width(Length::Fill);

    // 2b. Wallpaper dropdowns & sliders as horizontal rows
    let show_all = t(lang, "ShowOnAll").to_string();
    let show_main = t(lang, "ShowOnMain").to_string();
    let cur_show = Some(if cfg.wallpaper_show_on == "main" {
        show_main.clone()
    } else {
        show_all.clone()
    });
    let show_opts = vec![show_all, show_main.clone()];
    let show_pick = pick_list(show_opts, cur_show, move |s| {
        Message::SetWallpaperShowOn(if s == show_main {
            "main".to_string()
        } else {
            "all".to_string()
        })
    })
    .width(245)
    .text_size(14.5)
    .padding([9, 14])
    .style(pick_style(pal))
    .menu_style(pick_menu_style(pal));

    let eff_none = t(lang, "EffectNone").to_string();
    let eff_dith = t(lang, "EffectDithering").to_string();
    let eff_ascii = t(lang, "EffectAscii").to_string();
    let eff_half = t(lang, "EffectHalftone").to_string();
    let eff_scan = t(lang, "EffectScanlines").to_string();
    let cur_eff = Some(match cfg.wallpaper_effect.as_str() {
        "dithering" => eff_dith.clone(),
        "ascii" => eff_ascii.clone(),
        "halftone" => eff_half.clone(),
        "scanlines" => eff_scan.clone(),
        _ => eff_none.clone(),
    });
    let eff_opts = vec![eff_none, eff_dith, eff_ascii, eff_half, eff_scan];
    let eff_pick = pick_list(eff_opts, cur_eff, move |s| {
        let code = match s.as_str() {
            x if x == t(lang, "EffectDithering") => "dithering",
            x if x == t(lang, "EffectAscii") => "ascii",
            x if x == t(lang, "EffectHalftone") => "halftone",
            x if x == t(lang, "EffectScanlines") => "scanlines",
            _ => "none",
        };
        Message::SetWallpaperEffect(code.to_string())
    })
    .width(245)
    .text_size(14.5)
    .padding([9, 14])
    .style(pick_style(pal))
    .menu_style(pick_menu_style(pal));

    let sc_fill = t(lang, "ScaleFill").to_string();
    let sc_fit = t(lang, "ScaleFit").to_string();
    let sc_fw = t(lang, "ScaleFitWidth").to_string();
    let sc_fh = t(lang, "ScaleFitHeight").to_string();
    let sc_str = t(lang, "ScaleStretch").to_string();
    let sc_orig = t(lang, "ScaleOriginal").to_string();
    let cur_scale = Some(match cfg.wallpaper_scaling.as_str() {
        "fit" => sc_fit.clone(),
        "fit_width" => sc_fw.clone(),
        "fit_height" => sc_fh.clone(),
        "stretch" => sc_str.clone(),
        "original" => sc_orig.clone(),
        _ => sc_fill.clone(),
    });
    let scale_opts = vec![sc_fill, sc_fit, sc_fw, sc_fh, sc_str, sc_orig];
    let scale_pick = pick_list(scale_opts, cur_scale, move |s| {
        let code = match s.as_str() {
            x if x == t(lang, "ScaleFit") => "fit",
            x if x == t(lang, "ScaleFitWidth") => "fit_width",
            x if x == t(lang, "ScaleFitHeight") => "fit_height",
            x if x == t(lang, "ScaleStretch") => "stretch",
            x if x == t(lang, "ScaleOriginal") => "original",
            _ => "fill",
        };
        Message::SetWallpaperScaling(code.to_string())
    })
    .width(245)
    .text_size(14.5)
    .padding([9, 14])
    .style(pick_style(pal))
    .menu_style(pick_menu_style(pal));

    let wp_op_ctrl = row![
        slider(
            0..=100,
            cfg.wallpaper_opacity.clamp(0, 100) as u8,
            Message::SetWallpaperOpacity
        )
        .style(sld_style(pal))
        .width(185),
        text(format!("{}%", cfg.wallpaper_opacity))
            .size(13)
            .color(pal.muted_text)
            .width(42),
    ]
    .spacing(10)
    .align_y(Alignment::Center);

    let wp_set_op_ctrl = row![
        slider(
            0..=100,
            cfg.wallpaper_settings_opacity.clamp(0, 100) as u8,
            Message::SetWallpaperSettingsOpacity
        )
        .style(sld_style(pal))
        .width(185),
        text(format!("{}%", cfg.wallpaper_settings_opacity))
            .size(13)
            .color(pal.muted_text)
            .width(42),
    ]
    .spacing(10)
    .align_y(Alignment::Center);

    let wp_blur_ctrl = row![
        slider(
            0..=30,
            cfg.wallpaper_blur.clamp(0, 30) as u8,
            Message::SetWallpaperBlur
        )
        .style(sld_style(pal))
        .width(185),
        text(format!("{}px", cfg.wallpaper_blur))
            .size(13)
            .color(pal.muted_text)
            .width(42),
    ]
    .spacing(10)
    .align_y(Alignment::Center);

    let wp_fade_ctrl = pill_toggle(
        pal,
        cfg.wallpaper_smooth_fade,
        Message::ToggleWallpaperSmoothFade,
    );

    let wp_card = container(
        column![
            container(previews_row).padding(Padding {
                top: 12.0,
                right: 0.0,
                bottom: 10.0,
                left: 0.0,
            }),
            appearance_row(pal, t(lang, "WallpaperShowOnLabel"), show_pick.into(), true),
            appearance_row(pal, t(lang, "WallpaperEffectLabel"), eff_pick.into(), true),
            appearance_row(pal, t(lang, "WallpaperScalingLabel"), scale_pick.into(), true),
            appearance_row(
                pal,
                t(lang, "WallpaperVisibilityLabel"),
                wp_op_ctrl.into(),
                true
            ),
            appearance_row(
                pal,
                t(lang, "WallpaperSettingsVisibilityLabel"),
                wp_set_op_ctrl.into(),
                true
            ),
            appearance_row(pal, t(lang, "WallpaperBlurLabel"), wp_blur_ctrl.into(), true),
            appearance_row(
                pal,
                t(lang, "WallpaperSmoothFadeLabel"),
                wp_fade_ctrl,
                false
            ),
        ]
        .spacing(0),
    )
    .width(Length::Fill)
    .padding([8, 22])
    .style(card_style(pal, 16.0));

    let wp_section = column![wp_header, wp_card].spacing(10).width(Length::Fill);

    if props.win_width >= 1520.0 {
        row![vis_section, wp_section]
            .spacing(22)
            .width(Length::Fill)
            .into()
    } else {
        column![vis_section, wp_section]
            .spacing(22)
            .width(Length::Fill)
            .into()
    }
}
