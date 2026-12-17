use std::collections::HashSet;

use clearcore_core::i18n::{t, Language};
use clearcore_core::models::{compare_display_names, AppConfig, BackupItem};
use iced::widget::{
    button, checkbox, column, container, horizontal_space, row, scrollable, text, tooltip,
};
use iced::{Alignment, Background, Border, Color, Element, Length, Padding};

use crate::icons::{self, svg_icon};
use crate::state::{format_bytes, FilterTab, Message, SettingsTab};
use crate::theme::{
    card_style, dark_fab_style, pill_button_style, scroll_style, secondary_button_style,
    vertical_scrollbar, ThemePalette,
};

pub struct MainViewProps<'a> {
    pub cfg: &'a AppConfig,
    pub lang: Language,
    pub pal: ThemePalette,
    pub filter_tab: FilterTab,
    pub expanded_cards: &'a HashSet<String>,
    pub unchanged_ids: &'a HashSet<String>,
    pub win_width: f32,
}

fn truncate_ellipsis(s: &str, max_chars: usize) -> String {
    let mut chars = s.chars();
    let collected: String = chars.by_ref().take(max_chars).collect();
    if chars.next().is_some() {
        format!("{collected}…")
    } else {
        collected
    }
}

fn should_show_item(item: &BackupItem, props: &MainViewProps<'_>) -> bool {
    match props.filter_tab {
        FilterTab::Games if !item.item_type.eq_ignore_ascii_case("Game") => return false,
        FilterTab::Apps if !item.item_type.eq_ignore_ascii_case("App") => return false,
        _ => {}
    }

    if !props.cfg.show_deselected_games && !item.enabled {
        return false;
    }
    let unscanned = (item.paths.is_empty() && item.registry_keys.is_empty())
        || item.last_backup.as_deref().unwrap_or("").trim().is_empty();
    if !props.cfg.show_unscanned_games && unscanned {
        return false;
    }
    if !props.cfg.show_unchanged_games && props.unchanged_ids.contains(&item.id) {
        return false;
    }
    true
}

fn dark_circle_fab<'a>(
    icon_bytes: &'static [u8],
    icon_size: f32,
    size: u16,
    tip: &'a str,
    msg: Message,
    pal: ThemePalette,
) -> Element<'a, Message> {
    let btn = button(
        container(svg_icon(icon_bytes, icon_size, pal.text))
            .width(Length::Fill)
            .height(Length::Fill)
            .center_x(Length::Fill)
            .center_y(Length::Fill),
    )
    .width(size)
    .height(size)
    .padding(0)
    .style(dark_fab_style(pal))
    .on_press(msg);

    tooltip(
        btn,
        container(text(tip).size(15.0).color(pal.text))
            .padding([8, 12])
            .style(card_style(pal, 10.0)),
        tooltip::Position::Top,
    )
    .into()
}

fn card_action_btn<'a>(
    icon_bytes: &'static [u8],
    tip: &'a str,
    msg: Message,
    pal: ThemePalette,
    is_accent: bool,
    is_danger: bool,
    compact_btn: bool,
) -> Element<'a, Message> {
    let icon_color = if is_danger {
        pal.subtle_text
    } else if is_accent {
        pal.accent_light
    } else {
        pal.text
    };
    let (bw, bh, icon_sz) = if compact_btn {
        (42, 40, 18.0)
    } else {
        (48, 46, 20.0)
    };

    let btn = button(
        container(svg_icon(icon_bytes, icon_sz, icon_color))
            .width(Length::Fill)
            .height(Length::Fill)
            .center_x(Length::Fill)
            .center_y(Length::Fill),
    )
    .width(bw)
    .height(bh)
    .padding(0);

    let styled = if is_danger {
        btn.style(secondary_button_style(pal, 12.0))
    } else if is_accent {
        btn.style(move |_, status| {
            let bg = match status {
                button::Status::Hovered | button::Status::Pressed => pal.hover,
                _ => pal.accent_soft,
            };
            button::Style {
                background: Some(Background::Color(bg)),
                text_color: pal.accent_light,
                border: Border {
                    color: pal.accent_border,
                    width: 1.0,
                    radius: 12.0.into(),
                },
                ..Default::default()
            }
        })
    } else {
        btn.style(secondary_button_style(pal, 12.0))
    };

    tooltip(
        styled.on_press(msg),
        container(text(tip).size(15.0).color(pal.text))
            .padding([8, 12])
            .style(card_style(pal, 10.0)),
        tooltip::Position::Top,
    )
    .into()
}

fn pill_color(pal: ThemePalette, active: bool) -> Color {
    if active {
        pal.accent_on_text
    } else {
        pal.subtle_text
    }
}

pub fn view_main<'a>(props: MainViewProps<'a>) -> Element<'a, Message> {
    let pal = props.pal;
    let lang = props.lang;
    let compact = props.win_width < 1060.0;
    let pill_h: u16 = if compact { 60 } else { 70 };
    let pill_pad: [u16; 2] = if compact { [0, 20] } else { [0, 32] };
    let pill_txt: f32 = if compact { 16.5 } else { 18.5 };
    let pill_ico: f32 = if compact { 19.0 } else { 22.0 };
    let fab_sz: u16 = if compact { 62 } else { 72 };
    let fab_ico: f32 = if compact { 27.0 } else { 32.0 };

    // 1. Center Column Action Bar matching _source/MainWindow.cs exact proportions
    let all_active = props.filter_tab == FilterTab::All;
    let games_active = props.filter_tab == FilterTab::Games;
    let apps_active = props.filter_tab == FilterTab::Apps;

    let filter_pills = row![
        button(
            container(text(t(lang, "FilterAll")).size(pill_txt))
                .height(Length::Fill)
                .center_y(Length::Fill),
        )
        .height(pill_h)
        .padding(pill_pad)
        .style(pill_button_style(pal, all_active))
        .on_press(Message::SetFilterTab(FilterTab::All)),
        button(
            container(
                row![
                    svg_icon(icons::GAMEPAD, pill_ico, pill_color(pal, games_active)),
                    text(t(lang, "FilterGames")).size(pill_txt),
                ]
                .spacing(if compact { 8 } else { 10 })
                .align_y(Alignment::Center),
            )
            .height(Length::Fill)
            .center_y(Length::Fill),
        )
        .height(pill_h)
        .padding(pill_pad)
        .style(pill_button_style(pal, games_active))
        .on_press(Message::SetFilterTab(FilterTab::Games)),
        button(
            container(
                row![
                    svg_icon(icons::MONITOR, pill_ico, pill_color(pal, apps_active)),
                    text(t(lang, "FilterApps")).size(pill_txt),
                ]
                .spacing(if compact { 8 } else { 10 })
                .align_y(Alignment::Center),
            )
            .height(Length::Fill)
            .center_y(Length::Fill),
        )
        .height(pill_h)
        .padding(pill_pad)
        .style(pill_button_style(pal, apps_active))
        .on_press(Message::SetFilterTab(FilterTab::Apps)),
    ]
    .spacing(if compact { 8 } else { 12 })
    .align_y(Alignment::Center);

    let right_top_actions = row![
        dark_circle_fab(
            icons::PLUS,
            fab_ico,
            fab_sz,
            t(lang, "TabAddProgramTip"),
            Message::OpenAddProgram,
            pal
        ),
        dark_circle_fab(
            icons::SEARCH,
            fab_ico,
            fab_sz,
            t(lang, "TabScannerTip"),
            Message::OpenScanner,
            pal
        ),
    ]
    .spacing(if compact { 10 } else { 14 })
    .align_y(Alignment::Center);

    let action_bar = row![filter_pills, horizontal_space(), right_top_actions]
        .width(Length::Fill)
        .align_y(Alignment::Center);

    // 2. Center Scrollable Cards List (alphabetically sorted matching C# CurrentCultureIgnoreCase)
    let mut visible_items: Vec<&BackupItem> = props
        .cfg
        .items
        .iter()
        .filter(|it| should_show_item(it, &props))
        .collect();
    visible_items
        .sort_by(|a, b| compare_display_names(&a.name, &b.name).then_with(|| a.id.cmp(&b.id)));

    let two_cols = props.win_width >= 1340.0;

    let cards_body: Element<'_, Message> = if props.cfg.items.is_empty() {
        container(
            column![
                text(t(lang, "EmptyTitle")).size(24).color(pal.text),
                text(t(lang, "EmptySubtitle"))
                    .size(18.0)
                    .color(pal.muted_text),
            ]
            .spacing(14)
            .align_x(Alignment::Center),
        )
        .width(Length::Fill)
        .padding([60, 40])
        .center_x(Length::Fill)
        .style(card_style(pal, 18.0))
        .into()
    } else if visible_items.is_empty() {
        container(
            column![
                text(t(lang, "FilteredEmptyTitle")).size(24).color(pal.text),
                text(t(lang, "FilteredEmptySubtitle"))
                    .size(18.0)
                    .color(pal.muted_text),
            ]
            .spacing(14)
            .align_x(Alignment::Center),
        )
        .width(Length::Fill)
        .padding([60, 40])
        .center_x(Length::Fill)
        .style(card_style(pal, 18.0))
        .into()
    } else if two_cols && visible_items.len() > 1 {
        let half = visible_items.len().div_ceil(2);
        let mut left_col = column![].spacing(14).width(Length::FillPortion(1));
        let mut right_col = column![].spacing(14).width(Length::FillPortion(1));
        for (idx, item) in visible_items.into_iter().enumerate() {
            let card = build_item_card(item, &props, true);
            if idx < half {
                left_col = left_col.push(card);
            } else {
                right_col = right_col.push(card);
            }
        }
        row![left_col, right_col]
            .spacing(14)
            .width(Length::Fill)
            .into()
    } else {
        let mut cards_col = column![].spacing(14).width(Length::Fill);
        for item in visible_items {
            cards_col = cards_col.push(build_item_card(item, &props, false));
        }
        cards_col.into()
    };

    // Centered column width: widened for 2-column grid on wide screens, leaving comfortable side margins
    let max_center = if two_cols { 1420.0 } else { 1020.0 };
    let side_reserve = if compact {
        188.0
    } else if two_cols {
        260.0
    } else {
        220.0
    };
    let center_w = (props.win_width - side_reserve).clamp(480.0, max_center);

    let center_col = column![
        action_bar,
        scrollable(container(cards_body).padding(Padding {
            top: 0.0,
            right: 12.0,
            bottom: 24.0,
            left: 0.0,
        }))
        .direction(vertical_scrollbar())
        .style(scroll_style(pal))
        .height(Length::Fill)
        .width(Length::Fill),
    ]
    .spacing(14)
    .width(Length::Fixed(center_w))
    .height(Length::Fill);

    // 3. Side Floating Circle Buttons anchored directly to Left & Right edges of the Centered Column
    let left_fab_col = container(dark_circle_fab(
        icons::RESTORE,
        fab_ico,
        fab_sz,
        t(lang, "TabRestoreTip"),
        Message::OpenRestore,
        pal,
    ))
    .height(Length::Fill)
    .align_y(Alignment::End)
    .padding(Padding {
        top: 0.0,
        right: 0.0,
        bottom: 22.0,
        left: 0.0,
    });

    let right_fab_col = container(
        column![
            dark_circle_fab(
                icons::BOLT,
                fab_ico,
                fab_sz,
                t(lang, "BtnBackupNowTip"),
                Message::RequestBackupNow,
                pal,
            ),
            dark_circle_fab(
                icons::FOLDER,
                fab_ico,
                fab_sz,
                t(lang, "BtnOpenStorageTip"),
                Message::OpenStorageRoot,
                pal,
            ),
            dark_circle_fab(
                icons::SETTINGS,
                fab_ico,
                fab_sz,
                t(lang, "TabOtherTip"),
                Message::OpenSettings(SettingsTab::General),
                pal,
            ),
        ]
        .spacing(16)
        .align_x(Alignment::End),
    )
    .height(Length::Fill)
    .align_y(Alignment::End)
    .padding(Padding {
        top: 0.0,
        right: 0.0,
        bottom: 22.0,
        left: 0.0,
    });

    // Shrink-width row centered horizontally so left/right FABs always sit beside the 820px column
    let centered_cluster = row![left_fab_col, center_col, right_fab_col]
        .spacing(16)
        .height(Length::Fill);

    container(centered_cluster)
        .width(Length::Fill)
        .height(Length::Fill)
        .center_x(Length::Fill)
        .padding(Padding {
            top: 8.0,
            right: 16.0,
            bottom: 0.0,
            left: 16.0,
        })
        .into()
}

fn build_item_card<'a>(
    item: &'a BackupItem,
    props: &MainViewProps<'a>,
    two_cols: bool,
) -> Element<'a, Message> {
    let pal = props.pal;
    let lang = props.lang;
    let is_expanded = props.expanded_cards.contains(&item.id);
    let id_chk = item.id.clone();
    let id_exp = item.id.clone();

    let is_game = item.item_type.eq_ignore_ascii_case("Game");
    let badge_text = if is_game {
        t(lang, "CardGameBadge")
    } else {
        t(lang, "CardAppBadge")
    };
    let badge_icon = if is_game { icons::GAMEPAD } else { icons::MONITOR };
    let badge_fg = if is_game {
        pal.accent_light
    } else {
        pal.subtle_text
    };
    let badge = container(
        row![
            svg_icon(badge_icon, 16.0, badge_fg),
            text(badge_text).size(14.5).color(badge_fg),
        ]
        .spacing(7)
        .align_y(Alignment::Center),
    )
    .padding(if two_cols { [6, 10] } else { [8, 14] })
    .style(move |_| container::Style {
        background: Some(Background::Color(if is_game {
            pal.accent_soft
        } else {
            pal.control
        })),
        border: Border {
            color: if is_game {
                pal.accent_border
            } else {
                pal.border
            },
            width: 1.0,
            radius: 10.0.into(),
        },
        ..Default::default()
    });

    let has_details = item.last_size > 0
        || item
            .description
            .as_deref()
            .is_some_and(|d| !d.trim().is_empty())
        || !item.paths.is_empty()
        || !item.registry_keys.is_empty();

    let max_chars = if two_cols {
        24
    } else if props.win_width < 1060.0 {
        26
    } else {
        48
    };
    let display_name = truncate_ellipsis(&item.name, max_chars);

    let mut title_row = row![text(display_name)
        .size(if two_cols { 18.5 } else { 21.0 })
        .color(pal.text)]
        .spacing(10)
        .align_y(Alignment::Center);

    if has_details {
        let chevron_svg = if is_expanded {
            icons::CHEVRON_UP
        } else {
            icons::CHEVRON_DOWN
        };
        let tip = if lang == Language::En {
            "Show details"
        } else {
            "Показать подробности"
        };
        let expand_btn = tooltip(
            button(
                container(svg_icon(chevron_svg, 14.0, pal.muted_text))
                    .width(Length::Fill)
                    .height(Length::Fill)
                    .center_x(Length::Fill)
                    .center_y(Length::Fill),
            )
            .width(32)
            .height(32)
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
                        color: if hovered { pal.accent } else { Color::TRANSPARENT },
                        width: if hovered { 1.5 } else { 0.0 },
                        radius: 16.0.into(),
                    },
                    ..Default::default()
                }
            })
            .on_press(Message::ToggleCardExpand(id_exp)),
            container(text(tip).size(14.5).color(pal.text))
                .padding([7, 12])
                .style(card_style(pal, 10.0)),
            tooltip::Position::Top,
        );
        title_row = title_row.push(expand_btn);
    }

    let info_col = container(title_row).width(Length::Fill);

    let actions = row![
        card_action_btn(
            icons::PACKAGE_BOX,
            t(lang, "CardOpenBackupTip"),
            Message::OpenBackupDir(item.id.clone()),
            pal,
            true,
            false,
            two_cols
        ),
        card_action_btn(
            icons::FOLDER_OPEN,
            t(lang, "CardOpenLiveTip"),
            Message::OpenLiveDir(item.id.clone()),
            pal,
            false,
            false,
            two_cols
        ),
        card_action_btn(
            icons::TRASH,
            t(lang, "CardDeleteTip"),
            Message::DeleteItemRequested(item.id.clone()),
            pal,
            false,
            true,
            two_cols
        ),
    ]
    .spacing(if two_cols { 8 } else { 10 })
    .align_y(Alignment::Center);

    let header_row = row![
        checkbox("", item.enabled)
            .on_toggle(move |v| Message::ToggleItemEnabled(id_chk.clone(), v))
            .size(22)
            .style(crate::theme::chk_style(pal)),
        badge,
        info_col,
        actions,
    ]
    .spacing(if two_cols { 10 } else { 16 })
    .align_y(Alignment::Center);

    let mut card_col = column![header_row].spacing(12);

    if is_expanded {
        let mut details_col = column![].spacing(6).width(Length::Fill);
        let path_sz = if two_cols { 13.0 } else { 14.0 };
        let details_left_pad = if two_cols { 6.0 } else { 18.0 };
        let last_info = match (&item.last_backup, item.last_size) {
            (Some(ts), sz) if sz > 0 => format!("{} • {ts}", format_bytes(sz)),
            (Some(ts), _) => ts.clone(),
            _ => t(lang, "NeverBackedUp").to_string(),
        };
        details_col = details_col.push(text(last_info).size(if two_cols { 13.5 } else { 15.0 }).color(pal.muted_text));

        if let Some(ref desc) = item.description {
            if !desc.trim().is_empty() {
                details_col = details_col.push(
                    text(desc)
                        .size(if two_cols { 14.5 } else { 16.0 })
                        .color(pal.subtle_text),
                );
            }
        }

        if item.paths.is_empty() && !item.registry_keys.is_empty() {
            details_col = details_col.push(
                text(t(lang, "CardOnlyRegistryNote"))
                    .size(path_sz)
                    .color(pal.muted_text),
            );
        } else {
            for p in &item.paths {
                details_col = details_col.push(
                    row![
                        container(svg_icon(icons::FOLDER, 14.0, pal.accent_light)).padding(Padding {
                            top: 2.0,
                            right: 0.0,
                            bottom: 0.0,
                            left: 0.0,
                        }),
                        text(p.as_str())
                            .size(path_sz)
                            .color(pal.accent_light)
                            .wrapping(iced::widget::text::Wrapping::WordOrGlyph)
                            .width(Length::Fill),
                    ]
                    .spacing(7)
                    .width(Length::Fill)
                    .align_y(Alignment::Start),
                );
            }
        }

        for reg in &item.registry_keys {
            details_col = details_col.push(
                row![
                    container(svg_icon(icons::KEY, 14.0, pal.muted_text)).padding(Padding {
                        top: 2.0,
                        right: 0.0,
                        bottom: 0.0,
                        left: 0.0,
                    }),
                    text(reg.as_str())
                        .size(path_sz)
                        .color(pal.muted_text)
                        .wrapping(iced::widget::text::Wrapping::WordOrGlyph)
                        .width(Length::Fill),
                ]
                .spacing(7)
                .width(Length::Fill)
                .align_y(Alignment::Start),
            );
        }

        card_col = card_col.push(
            container(details_col)
                .width(Length::Fill)
                .padding(Padding {
                    top: 4.0,
                    right: 0.0,
                    bottom: 0.0,
                    left: details_left_pad,
                }),
        );
    }

    container(card_col)
        .width(Length::Fill)
        .padding(if two_cols { [16, 18] } else { [22, 26] })
        .style(card_style(pal, 18.0))
        .into()
}

#[cfg(test)]
mod tests {
    use super::*;

    fn make_item(id: &str, item_type: &str, enabled: bool, backed_up: bool) -> BackupItem {
        BackupItem {
            id: id.to_string(),
            name: id.to_string(),
            item_type: item_type.to_string(),
            enabled,
            paths: vec![r"C:\Saves\Demo".to_string()],
            last_backup: backed_up.then(|| "2026-01-01 12:00:00".to_string()),
            ..Default::default()
        }
    }

    #[test]
    fn should_show_item_respects_tabs_and_visibility_toggles() {
        let mut cfg = AppConfig::default();
        let pal = ThemePalette::build(&cfg);
        let expanded = HashSet::new();
        let mut unchanged = HashSet::new();
        unchanged.insert("game_unchanged".to_string());

        let g_active = make_item("game_active", "Game", true, true);
        let g_disabled = make_item("game_disabled", "Game", false, true);
        let g_unscanned = make_item("game_unscanned", "Game", true, false);
        let g_unchanged = make_item("game_unchanged", "Game", true, true);
        let app_active = make_item("app_active", "App", true, true);

        fn make_props<'a>(
            cfg_ref: &'a AppConfig,
            pal: ThemePalette,
            expanded: &'a HashSet<String>,
            unchanged: &'a HashSet<String>,
            tab: FilterTab,
        ) -> MainViewProps<'a> {
            MainViewProps {
                cfg: cfg_ref,
                lang: Language::Ru,
                pal,
                filter_tab: tab,
                expanded_cards: expanded,
                unchanged_ids: unchanged,
                win_width: 1240.0,
            }
        }

        // FilterTab::Games / Apps
        assert!(should_show_item(&g_active, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::All)));
        assert!(should_show_item(&app_active, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::All)));
        assert!(should_show_item(&g_active, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::Games)));
        assert!(!should_show_item(&app_active, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::Games)));
        assert!(!should_show_item(&g_active, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::Apps)));
        assert!(should_show_item(&app_active, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::Apps)));

        // show_deselected_games
        cfg.show_deselected_games = false;
        assert!(!should_show_item(&g_disabled, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::All)));
        cfg.show_deselected_games = true;
        assert!(should_show_item(&g_disabled, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::All)));

        // show_unscanned_games
        cfg.show_unscanned_games = false;
        assert!(!should_show_item(&g_unscanned, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::All)));
        cfg.show_unscanned_games = true;
        assert!(should_show_item(&g_unscanned, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::All)));

        // show_unchanged_games
        cfg.show_unchanged_games = false;
        assert!(!should_show_item(&g_unchanged, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::All)));
        cfg.show_unchanged_games = true;
        assert!(should_show_item(&g_unchanged, &make_props(&cfg, pal, &expanded, &unchanged, FilterTab::All)));
    }
}
