use clearcore_core::i18n::{t, Language};
use clearcore_core::models::{compare_display_names, AppConfig, BackupItem};
use iced::widget::{
    button, checkbox, column, container, horizontal_space, mouse_area, opaque, pick_list,
    progress_bar, row, scrollable, text, text_input,
};
use iced::{Alignment, Background, Border, Color, Element, Length, Padding};

use crate::icons::{self, svg_icon};
use crate::state::{format_bytes, ColorField, Message, Overlay, ScannerSelectKind};
use crate::theme::{
    card_style, chk_style, input_style, modal_style, parse_hex_color, pick_menu_style, pick_style,
    primary_button_style, scroll_style, secondary_button_style, ThemePalette,
};

/// Wraps any modal body in a full-screen darkened opaque scrim that blocks background input and closes on outside click (`×` + `Esc` also supported).
pub fn modal_shell<'a>(
    pal: ThemePalette,
    title: impl Into<String>,
    subtitle: Option<String>,
    max_w: f32,
    body: Element<'a, Message>,
) -> Element<'a, Message> {
    let title_str = title.into();
    let mut title_col = column![text(title_str).size(21).color(pal.text)].spacing(3);
    if let Some(sub) = subtitle {
        if !sub.trim().is_empty() {
            title_col = title_col.push(text(sub).size(14).color(pal.muted_text));
        }
    }

    let close_btn = button(
        container(svg_icon(icons::CLOSE, 15.0, pal.text))
            .width(Length::Fill)
            .height(Length::Fill)
            .center_x(Length::Fill)
            .center_y(Length::Fill),
    )
    .width(34)
    .height(34)
    .padding(0)
    .style(secondary_button_style(pal, 10.0))
    .on_press(Message::CloseOverlay);

    let header = row![title_col, horizontal_space(), close_btn].align_y(Alignment::Center);

    let card = container(column![header, body].spacing(14))
        .max_width(max_w)
        .width(Length::Fill)
        .padding([20, 24])
        .style(modal_style(pal));

    let blocked_card = mouse_area(card).on_press(Message::NoOp);

    let centered = container(blocked_card)
        .width(Length::Fill)
        .height(Length::Fill)
        .padding(24)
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

pub fn view_overlay<'a>(
    overlay: &'a Overlay,
    cfg: &'a AppConfig,
    lang: Language,
    pal: ThemePalette,
    is_busy: bool,
) -> Option<Element<'a, Message>> {
    match overlay {
        Overlay::Settings => None, // Rendered via views::settings_view::view_settings
        Overlay::ColorPicker { field, hex_input } => {
            let swatches: &[&str] = &[
                "#818CF8", "#6366F1", "#38BDF8", "#60A5FA", "#34D399", "#2DD4BF", "#FACC15",
                "#F97316", "#FB7185", "#EF4444", "#A78BFA", "#FFFFFF", "#F1F5F9", "#0F1117",
            ];
            let preview_rgb = parse_hex_color(hex_input, pal.accent_rgb);
            let preview_box = container(iced::widget::vertical_space())
                .width(56)
                .height(38)
                .style(move |_| container::Style {
                    background: Some(Background::Color(preview_rgb.to_color(255))),
                    border: Border {
                        color: pal.border,
                        width: 1.0,
                        radius: 10.0.into(),
                    },
                    ..Default::default()
                });

            let mut row1 = row![].spacing(8);
            let mut row2 = row![].spacing(8);
            for (idx, sw) in swatches.iter().enumerate() {
                let s_str = (*sw).to_string();
                let rgb = parse_hex_color(sw, pal.accent_rgb);
                let btn = button(container(text(" ")).width(28).height(28))
                    .padding(0)
                    .style(move |_, _| button::Style {
                        background: Some(Background::Color(rgb.to_color(255))),
                        border: Border {
                            color: Color::from_rgba8(255, 255, 255, 0.45),
                            width: 1.0,
                            radius: 8.0.into(),
                        },
                        ..Default::default()
                    })
                    .on_press(Message::ColorPickerHexChanged(s_str));
                if idx < 7 {
                    row1 = row1.push(btn);
                } else {
                    row2 = row2.push(btn);
                }
            }

            let field_lbl = match (lang, field) {
                (Language::En, ColorField::Accent) => "Accent Color",
                (Language::En, ColorField::Background) => "Background Color",
                (Language::En, ColorField::Text) => "Text Color",
                (Language::En, ColorField::Constellation) => "Animated Background Color",
                (_, ColorField::Accent) => "Цвет акцента",
                (_, ColorField::Background) => "Цвет фона",
                (_, ColorField::Text) => "Цвет текста",
                (_, ColorField::Constellation) => "Цвет переливов фона",
            };

            let content = column![
                text(field_lbl).size(13).color(pal.subtle_text),
                row1,
                row2,
                row![
                    preview_box,
                    text_input("#818CF8", hex_input)
                        .on_input(Message::ColorPickerHexChanged)
                        .padding([8, 12])
                        .width(Length::Fill)
                        .style(input_style(pal)),
                ]
                .spacing(10)
                .align_y(Alignment::Center),
                row![
                    horizontal_space(),
                    button(text(t(lang, "BtnCancel")).size(13.5))
                        .padding([8, 18])
                        .style(secondary_button_style(pal, 10.0))
                        .on_press(Message::CloseOverlay),
                    button(text(t(lang, "BtnApplyColor")).size(13.5))
                        .padding([8, 22])
                        .style(primary_button_style(pal, 10.0))
                        .on_press(Message::ApplyColorPicker),
                ]
                .spacing(10),
            ]
            .spacing(12);

            Some(modal_shell(
                pal,
                t(lang, "ColorPickerTitle"),
                Some(t(lang, "ColorPickerSubtitle").to_string()),
                420.0,
                content.into(),
            ))
        }
        Overlay::Restore {
            selected_ids,
            uac_needed,
            running_browsers,
        } => {
            let is_en = lang == Language::En;
            let title = if is_en {
                "Restore Backups"
            } else {
                "Восстановление резервных копий"
            };
            let sub = if is_en {
                "Select games and programs — saved files and registry keys will return to their original locations."
            } else {
                "Выберите игры и программы — файлы сохранений и ветки реестра вернутся на исходные места."
            };

            let mut sorted_items: Vec<&BackupItem> = cfg.items.iter().collect();
            sorted_items.sort_by(|a, b| compare_display_names(&a.name, &b.name).then_with(|| a.id.cmp(&b.id)));

            let mut list_col = column![].spacing(8);
            if sorted_items.is_empty() {
                list_col = list_col.push(
                    text(if is_en {
                        "Backup list is empty"
                    } else {
                        "Список резервных копий пуст"
                    })
                    .size(14)
                    .color(pal.muted_text),
                );
            } else {
                for it in sorted_items {
                    let checked = selected_ids.contains(&it.id);
                    let id_clone = it.id.clone();
                    let kind_lbl = if it.item_type.eq_ignore_ascii_case("Game") {
                        if is_en { "Game" } else { "Игра" }
                    } else if is_en {
                        "App"
                    } else {
                        "Программа"
                    };
                    list_col = list_col.push(
                        checkbox(format!("{} ({kind_lbl})", it.name), checked)
                            .on_toggle(move |v| Message::ToggleRestoreItem(id_clone.clone(), v))
                            .style(chk_style(pal))
                            .size(16)
                            .text_size(14),
                    );
                }
            }

            let mut body_col = column![].spacing(12);

            let quick_row = row![
                button(text(if is_en { "Select All" } else { "Выбрать все" }).size(12))
                    .padding([6, 12])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::RestoreSelectAll(true)),
                button(text(if is_en { "Clear" } else { "Снять все" }).size(12))
                    .padding([6, 12])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::RestoreSelectAll(false)),
            ]
            .spacing(8);
            body_col = body_col.push(quick_row);

            if *uac_needed {
                let msg = if is_en {
                    "Some selected items write to HKLM / ProgramData / Program Files and may require Administrator privileges."
                } else {
                    "Некоторые выбранные элементы затрагивают HKLM / ProgramData / Program Files — могут потребоваться права администратора."
                };
                body_col = body_col.push(
                    container(text(msg).size(12.5).color(pal.accent_light))
                        .padding([8, 12])
                        .width(Length::Fill)
                        .style(card_style(pal, 10.0)),
                );
            }

            if !running_browsers.is_empty() {
                let msg = if is_en {
                    format!(
                        "Close running browser(s) before restoring profiles: {}",
                        running_browsers.join(", ")
                    )
                } else {
                    format!(
                        "Перед восстановлением профиля закройте запущенный браузер: {}",
                        running_browsers.join(", ")
                    )
                };
                body_col = body_col.push(
                    container(text(msg).size(12.5).color(pal.danger))
                        .padding([8, 12])
                        .width(Length::Fill)
                        .style(move |_| container::Style {
                            background: Some(Background::Color(pal.danger_soft)),
                            border: Border {
                                color: pal.danger_border,
                                width: 1.0,
                                radius: 10.0.into(),
                            },
                            ..Default::default()
                        }),
                );
            }

            body_col = body_col.push(
                scrollable(container(list_col).padding(Padding {
                    top: 6.0,
                    right: 8.0,
                    bottom: 20.0,
                    left: 4.0,
                }))
                .style(scroll_style(pal))
                .height(Length::Fixed(340.0))
                .width(Length::Fill),
            );

            let restore_lbl = if is_busy {
                if is_en { "Restoring..." } else { "Восстановление..." }
            } else if is_en {
                "Restore Selected"
            } else {
                "Восстановить выбранные"
            };
            let btn_restore = button(text(restore_lbl).size(14))
                .padding([10, 20])
                .style(primary_button_style(pal, 14.0));
            let btn_restore = if is_busy || selected_ids.is_empty() {
                btn_restore
            } else {
                btn_restore.on_press(Message::RunRestoreStart)
            };

            let footer = row![
                horizontal_space(),
                button(text(t(lang, "BtnCancel")).size(14))
                    .padding([10, 18])
                    .style(secondary_button_style(pal, 14.0))
                    .on_press(Message::CloseOverlay),
                btn_restore,
            ]
            .spacing(10);

            body_col = body_col.push(footer);
            Some(modal_shell(pal, title, Some(sub.to_string()), 740.0, body_col.into()))
        }

        Overlay::Scanner {
            scanning,
            search,
            results,
        } => {
            let is_en = lang == Language::En;
            let title = if is_en {
                "Game Save Scanner • 12,500+ Games"
            } else {
                "Сканер сохранений игр • База 12 500+ игр"
            };

            let top_bar = row![
                text_input(
                    if is_en { "Filter games..." } else { "Поиск игры..." },
                    search
                )
                .on_input(Message::ScannerSearchChanged)
                .width(260)
                .padding([7, 12])
                .size(13)
                .style(input_style(pal)),
                horizontal_space(),
                button(text(if is_en { "All" } else { "Все" }).size(12))
                    .padding([6, 12])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::ScannerSelectMode(ScannerSelectKind::All)),
                button(text(if is_en { "New" } else { "Только новые" }).size(12))
                    .padding([6, 12])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::ScannerSelectMode(ScannerSelectKind::NewOnly)),
                button(text(if is_en { "None" } else { "Снять" }).size(12))
                    .padding([6, 12])
                    .style(secondary_button_style(pal, 10.0))
                    .on_press(Message::ScannerSelectMode(ScannerSelectKind::None)),
            ]
            .spacing(8)
            .align_y(Alignment::Center);

            let content_area: Element<'_, Message> = if *scanning {
                container(
                    column![
                        text(if is_en {
                            "Scanning Steam, Epic, GOG, Microsoft Store & Known Folders..."
                        } else {
                            "Сканирование Steam, Epic, GOG, Microsoft Store и системных папок..."
                        })
                        .size(15)
                        .color(pal.text),
                        progress_bar(0.0..=100.0, 60.0),
                    ]
                    .spacing(12)
                    .align_x(Alignment::Center),
                )
                .height(Length::Fixed(380.0))
                .width(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill)
                .into()
            } else {
                let q = search.trim().to_lowercase();
                let mut list_col = column![].spacing(8);
                for g in results {
                    if !q.is_empty() && !g.name.to_lowercase().contains(&q) {
                        continue;
                    }
                    let gid = g.id.clone();
                    let status_tag = if g.already_added {
                        if is_en { " [added]" } else { " [добавлена]" }
                    } else {
                        ""
                    };
                    let info_line = format!(
                        "{} • {} {} • {}",
                        format_bytes(g.total_bytes),
                        g.file_count,
                        if is_en { "files" } else { "файлов" },
                        g.paths.join(" | ")
                    );
                    let card_row = row![
                        checkbox("", g.is_selected)
                            .on_toggle(move |v| Message::ToggleScannedGame(gid.clone(), v))
                            .style(chk_style(pal)),
                        column![
                            text(format!("{}{status_tag}", g.name))
                                .size(14)
                                .color(pal.text),
                            text(info_line).size(11.5).color(pal.muted_text),
                        ]
                        .spacing(2),
                    ]
                    .spacing(10)
                    .align_y(Alignment::Center);

                    list_col = list_col.push(
                        container(card_row)
                            .width(Length::Fill)
                            .padding([10, 14])
                            .style(card_style(pal, 12.0)),
                    );
                }
                scrollable(container(list_col).padding(Padding {
                    top: 4.0,
                    right: 8.0,
                    bottom: 20.0,
                    left: 4.0,
                }))
                .style(scroll_style(pal))
                .height(Length::Fixed(400.0))
                .width(Length::Fill)
                .into()
            };

            let selected_cnt = results.iter().filter(|g| g.is_selected).count();
            let add_lbl = if is_en {
                format!("Add Selected ({selected_cnt})")
            } else {
                format!("Добавить выбранные ({selected_cnt})")
            };

            let footer = row![
                text(if is_en {
                    format!("Found: {}", results.len())
                } else {
                    format!("Найдено игр: {}", results.len())
                })
                .size(13)
                .color(pal.muted_text),
                horizontal_space(),
                button(text(t(lang, "BtnCancel")).size(14))
                    .padding([9, 18])
                    .style(secondary_button_style(pal, 14.0))
                    .on_press(Message::CloseOverlay),
                button(text(add_lbl).size(14))
                    .padding([9, 20])
                    .style(primary_button_style(pal, 14.0))
                    .on_press(Message::AddSelectedScannedGames),
            ]
            .spacing(10)
            .align_y(Alignment::Center);

            Some(modal_shell(
                pal,
                title,
                None,
                960.0,
                column![top_bar, content_area, footer].spacing(12).into(),
            ))
        }

        Overlay::AddProgram {
            name,
            is_game,
            paths_raw,
            registry_raw,
            description,
            status_msg,
        } => {
            let is_en = lang == Language::En;
            let title = if is_en {
                "Add Item • Auto-Detect & Custom"
            } else {
                "Добавить элемент • Автопоиск и свой путь"
            };
            let drop_card = container(
                row![
                    column![
                        text(if is_en {
                            "Drop .lnk / .exe anywhere on the window or pick an executable to auto-detect saves & configs"
                        } else {
                            "Перетащите ярлык (.lnk) или .exe в окно, либо выберите файл для автопоиска конфигов и сейвов"
                        })
                        .size(13)
                        .color(pal.text),
                    ]
                    .width(Length::Fill),
                    button(text(if is_en { "Pick .exe / .lnk" } else { "Выбрать .exe / .lnk" }).size(13))
                        .padding([8, 14])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::AddProgPickFile),
                    button(text(if is_en { "+ Folder" } else { "+ Папка" }).size(13))
                        .padding([8, 14])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::AddProgPickFolder),
                ]
                .spacing(10)
                .align_y(Alignment::Center),
            )
            .width(Length::Fill)
            .padding([14, 16])
            .style(move |_| container::Style {
                background: Some(Background::Color(pal.accent_soft)),
                border: Border {
                    color: pal.accent_border,
                    width: 1.5,
                    radius: 12.0.into(),
                },
                ..Default::default()
            });

            let lbl_app = if is_en { "App".to_string() } else { "Программа".to_string() };
            let lbl_game = if is_en { "Game".to_string() } else { "Игра".to_string() };
            let selected_type = Some(if *is_game {
                lbl_game.clone()
            } else {
                lbl_app.clone()
            });
            let type_opts = vec![lbl_app, lbl_game];
            let type_pick = pick_list(type_opts, selected_type, move |v| {
                Message::AddProgTypeChanged(v == "Game" || v == "Игра")
            })
            .width(160)
            .style(pick_style(pal))
            .menu_style(pick_menu_style(pal));

            let form = column![
                drop_card,
                row![
                    column![
                        text(if is_en { "Name:" } else { "Название:" }).size(12.5).color(pal.subtle_text),
                        text_input("OBS Studio / Elden Ring", name)
                            .on_input(Message::AddProgNameChanged)
                            .padding([8, 12])
                            .style(input_style(pal)),
                    ]
                    .spacing(4)
                    .width(Length::Fill),
                    column![
                        text(if is_en { "Category:" } else { "Тип:" }).size(12.5).color(pal.subtle_text),
                        type_pick,
                    ]
                    .spacing(4),
                ]
                .spacing(12),
                column![
                    text(if is_en { "Paths (separated by ;):" } else { "Пути к папкам и файлам (через ;):" })
                        .size(12.5)
                        .color(pal.subtle_text),
                    text_input(r"%APPDATA%\AppName; %DOCUMENTS%\MySave", paths_raw)
                        .on_input(Message::AddProgPathsChanged)
                        .padding([8, 12])
                        .style(input_style(pal)),
                ]
                .spacing(4),
                column![
                    text(if is_en { "Registry keys (separated by ;):" } else { "Ветки реестра (через ;):" })
                        .size(12.5)
                        .color(pal.subtle_text),
                    text_input(r"HKEY_CURRENT_USER\Software\AppName", registry_raw)
                        .on_input(Message::AddProgRegistryChanged)
                        .padding([8, 12])
                        .style(input_style(pal)),
                ]
                .spacing(4),
                column![
                    text(if is_en { "Description:" } else { "Описание:" })
                        .size(12.5)
                        .color(pal.subtle_text),
                    text_input("", description)
                        .on_input(Message::AddProgDescChanged)
                        .padding([8, 12])
                        .style(input_style(pal)),
                ]
                .spacing(4),
            ]
            .spacing(12);

            let mut col = column![form].spacing(12);
            if !status_msg.is_empty() {
                col = col.push(
                    container(text(status_msg).size(12.5).color(pal.text))
                        .width(Length::Fill)
                        .padding([10, 12])
                        .style(card_style(pal, 10.0)),
                );
            }

            let footer = row![
                horizontal_space(),
                button(text(t(lang, "BtnCancel")).size(14))
                    .padding([9, 18])
                    .style(secondary_button_style(pal, 14.0))
                    .on_press(Message::CloseOverlay),
                button(text(if is_en { "Save" } else { "Сохранить" }).size(14))
                    .padding([9, 22])
                    .style(primary_button_style(pal, 14.0))
                    .on_press(Message::AddProgSave),
            ]
            .spacing(10);

            col = col.push(footer);
            Some(modal_shell(pal, title, None, 720.0, col.into()))
        }

        Overlay::Info { title, body } => {
            let content = column![
                container(
                    scrollable(
                        container(
                            text(body)
                                .size(15.5)
                                .line_height(1.5)
                                .color(pal.text),
                        )
                        .padding(Padding {
                            top: 4.0,
                            right: 8.0,
                            bottom: 12.0,
                            left: 4.0,
                        }),
                    )
                    .style(scroll_style(pal))
                    .height(Length::Shrink)
                )
                .max_height(400.0)
                .width(Length::Fill)
                .padding([16, 18])
                .style(card_style(pal, 16.0)),
                row![
                    horizontal_space(),
                    button(text(if lang == Language::En { "Got it" } else { "Понятно" }).size(13.5))
                        .padding([8, 22])
                        .style(primary_button_style(pal, 14.0))
                        .on_press(Message::CloseOverlay),
                ],
            ]
            .spacing(14);
            Some(modal_shell(pal, title, None, 540.0, content.into()))
        }

        Overlay::Alert {
            title,
            body,
            is_error,
        } => {
            let txt_col = if *is_error { pal.danger } else { pal.text };
            let content = column![
                container(text(body).size(14).color(txt_col))
                    .width(Length::Fill)
                    .padding([14, 16])
                    .style(card_style(pal, 12.0)),
                row![
                    horizontal_space(),
                    button(text(if lang == Language::En { "OK" } else { "Понятно" }).size(13.5))
                        .padding([8, 22])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                ],
            ]
            .spacing(14);
            Some(modal_shell(pal, title, None, 480.0, content.into()))
        }

        Overlay::Confirm {
            title,
            body,
            action,
        } => {
            let is_en = lang == Language::En;
            let content = column![
                container(text(body).size(14).color(pal.text))
                    .width(Length::Fill)
                    .padding([14, 16])
                    .style(card_style(pal, 12.0)),
                row![
                    horizontal_space(),
                    button(text(t(lang, "BtnCancel")).size(13.5))
                        .padding([8, 18])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                    button(text(if is_en { "Yes" } else { "Да" }).size(13.5))
                        .padding([8, 22])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::ConfirmActionProceed(action.clone())),
                ]
                .spacing(10),
            ]
            .spacing(14);
            Some(modal_shell(pal, title, None, 490.0, content.into()))
        }

        Overlay::Prompt {
            title,
            label,
            value,
            ..
        } => {
            let content = column![
                text(label).size(13).color(pal.subtle_text),
                text_input("", value)
                    .on_input(Message::PromptValueChanged)
                    .padding([9, 12])
                    .style(input_style(pal)),
                row![
                    horizontal_space(),
                    button(text(t(lang, "BtnCancel")).size(13.5))
                        .padding([8, 18])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                    button(text("OK").size(13.5))
                        .padding([8, 22])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::PromptSubmit),
                ]
                .spacing(10),
            ]
            .spacing(12);
            Some(modal_shell(pal, title, None, 520.0, content.into()))
        }

        Overlay::AddRedirect { source, target } => {
            let is_en = lang == Language::En;
            let content = column![
                text(t(lang, "RedirectSource")).size(13).color(pal.subtle_text),
                row![
                    text_input(r"D:\Games\Saves", source)
                        .on_input(Message::RedirectSourceChanged)
                        .padding([8, 12])
                        .width(Length::Fill)
                        .style(input_style(pal)),
                    button(text(t(lang, "BtnBrowse")).size(12.5))
                        .padding([8, 14])
                        .style(secondary_button_style(pal, 10.0))
                        .on_press(Message::BrowseRedirectSource),
                ]
                .spacing(8),
                text(t(lang, "RedirectTarget")).size(13).color(pal.subtle_text),
                row![
                    text_input(r"E:\MovedSaves", target)
                        .on_input(Message::RedirectTargetChanged)
                        .padding([8, 12])
                        .width(Length::Fill)
                        .style(input_style(pal)),
                    button(text(t(lang, "BtnBrowse")).size(12.5))
                        .padding([8, 14])
                        .style(secondary_button_style(pal, 10.0))
                        .on_press(Message::BrowseRedirectTarget),
                ]
                .spacing(8),
                row![
                    horizontal_space(),
                    button(text(t(lang, "BtnCancel")).size(13.5))
                        .padding([8, 18])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                    button(text(if is_en { "Add" } else { "Добавить" }).size(13.5))
                        .padding([8, 22])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::SubmitRedirect),
                ]
                .spacing(10),
            ]
            .spacing(10);
            Some(modal_shell(
                pal,
                t(lang, "BtnAddRedirect"),
                None,
                560.0,
                content.into(),
            ))
        }
    }
}
