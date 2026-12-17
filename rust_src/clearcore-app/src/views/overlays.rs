use std::collections::HashSet;

use clearcore_core::i18n::{t, Language};
use clearcore_core::models::{compare_display_names, AppConfig, BackupItem};
use iced::widget::canvas::{self, Canvas, Frame, Geometry, Path, Stroke};
use iced::widget::{
    button, checkbox, column, container, horizontal_space, mouse_area, opaque, pick_list, row,
    scrollable, text, text_input,
};
use iced::{
    mouse, Alignment, Background, Border, Color, Element, Length, Padding, Point, Rectangle, Size,
    Theme,
};

use crate::icons::{self, svg_icon};
use crate::state::{format_bytes, ColorField, Message, Overlay, ScannerSelectKind};
use crate::theme::{
    card_style, chk_style, hsv_to_rgb, input_style, modal_style, parse_hex_color,
    pick_menu_style, pick_style, primary_button_style, scroll_style, secondary_button_style,
    spinner_ring, vertical_scrollbar, ThemePalette,
};

/// Wraps any modal body in a full-screen darkened opaque scrim that blocks background input and closes on outside click (`×` + `Esc` also supported).
pub fn modal_shell<'a>(
    pal: ThemePalette,
    title: impl Into<String>,
    subtitle: Option<String>,
    max_w: f32,
    win_size: (f32, f32),
    body: Element<'a, Message>,
) -> Element<'a, Message> {
    let small = win_size.0 < 1000.0 || win_size.1 < 700.0;
    let title_str = title.into();
    let mut title_col =
        column![text(title_str).size(if small { 19 } else { 24 }).color(pal.text)].spacing(4);
    if let Some(sub) = subtitle {
        if !sub.trim().is_empty() {
            title_col = title_col.push(text(sub).size(16.5).color(pal.muted_text));
        }
    }

    let close_sz = if small { 32.0 } else { 38.0 };
    let close_btn = button(
        container(svg_icon(icons::CLOSE, 17.0, pal.text))
            .width(Length::Fill)
            .height(Length::Fill)
            .center_x(Length::Fill)
            .center_y(Length::Fill),
    )
    .width(Length::Fixed(close_sz))
    .height(Length::Fixed(close_sz))
    .padding(0)
    .style(secondary_button_style(pal, 12.0))
    .on_press(Message::CloseOverlay);

    let header = row![title_col.width(Length::Fill), close_btn]
        .spacing(12)
        .width(Length::Fill)
        .align_y(Alignment::Start);

    let clamped_w = max_w.min((win_size.0 - 40.0).max(320.0));
    let clamped_h = (win_size.1 - 62.0).max(360.0);

    let card = container(column![header, body].spacing(if small { 10 } else { 14 }))
        .max_width(clamped_w)
        .max_height(clamped_h)
        .width(Length::Fill)
        .padding(if small { [14, 16] } else { [18, 22] })
        .style(modal_style(pal));

    let blocked_card = mouse_area(card).on_press(Message::NoOp);

    let centered = container(blocked_card)
        .width(Length::Fill)
        .height(Length::Fill)
        .padding(Padding {
            top: 44.0,
            right: 20.0,
            bottom: 18.0,
            left: 20.0,
        })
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

pub fn expand_chevron<'a>(
    pal: ThemePalette,
    key: String,
    is_expanded: bool,
    compact: bool,
) -> Element<'a, Message> {
    let sz: u16 = if compact { 24 } else { 30 };
    let ico = if is_expanded {
        icons::CHEVRON_UP
    } else {
        icons::CHEVRON_DOWN
    };
    button(
        container(svg_icon(
            ico,
            if compact { 12.0 } else { 15.0 },
            if is_expanded { pal.accent_light } else { pal.muted_text },
        ))
        .width(Length::Fill)
        .height(Length::Fill)
        .center_x(Length::Fill)
        .center_y(Length::Fill),
    )
    .width(sz)
    .height(sz)
    .padding(0)
    .style(move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        button::Style {
            background: Some(Background::Color(if hovered {
                pal.hover
            } else if is_expanded {
                pal.accent_soft
            } else {
                Color::TRANSPARENT
            })),
            border: Border {
                color: if hovered || is_expanded {
                    pal.accent
                } else {
                    Color::TRANSPARENT
                },
                width: if hovered || is_expanded { 1.5 } else { 0.0 },
                radius: f32::from(sz / 2).into(),
            },
            ..Default::default()
        }
    })
    .on_press(Message::ToggleCardExpand(key))
    .into()
}

struct SvPaletteCanvas {
    hue: f32,
    sat: f32,
    val: f32,
    border: Color,
}

impl canvas::Program<Message> for SvPaletteCanvas {
    type State = bool;

    fn update(
        &self,
        dragging: &mut Self::State,
        event: canvas::Event,
        bounds: Rectangle,
        cursor: mouse::Cursor,
    ) -> (canvas::event::Status, Option<Message>) {
        let pick_at = |pos: Point| -> Message {
            let s = ((pos.x - bounds.x) / bounds.width.max(1.0)).clamp(0.0, 1.0);
            let v = (1.0 - (pos.y - bounds.y) / bounds.height.max(1.0)).clamp(0.0, 1.0);
            Message::ColorPickerHsvChanged(self.hue, s, v)
        };

        match event {
            canvas::Event::Mouse(mouse::Event::ButtonPressed(mouse::Button::Left)) => {
                if let Some(pos) = cursor.position_over(bounds) {
                    *dragging = true;
                    return (canvas::event::Status::Captured, Some(pick_at(pos)));
                }
            }
            canvas::Event::Mouse(mouse::Event::CursorMoved { .. }) if *dragging => {
                if let Some(pos) = cursor.position() {
                    return (canvas::event::Status::Captured, Some(pick_at(pos)));
                }
            }
            canvas::Event::Mouse(mouse::Event::ButtonReleased(mouse::Button::Left)) => {
                *dragging = false;
            }
            _ => {}
        }
        (canvas::event::Status::Ignored, None)
    }

    fn draw(
        &self,
        _state: &Self::State,
        renderer: &iced::Renderer,
        _theme: &Theme,
        bounds: Rectangle,
        _cursor: mouse::Cursor,
    ) -> Vec<Geometry> {
        let mut frame = Frame::new(renderer, bounds.size());
        let w = bounds.width;
        let h = bounds.height;

        let pure_hue = hsv_to_rgb(self.hue, 1.0, 1.0).to_color(255);
        let sat_grad = canvas::gradient::Linear::new(Point::ORIGIN, Point::new(w, 0.0))
            .add_stop(0.0, Color::WHITE)
            .add_stop(1.0, pure_hue);
        frame.fill_rectangle(Point::ORIGIN, bounds.size(), sat_grad);

        let val_grad = canvas::gradient::Linear::new(Point::ORIGIN, Point::new(0.0, h))
            .add_stop(0.0, Color::TRANSPARENT)
            .add_stop(1.0, Color::BLACK);
        frame.fill_rectangle(Point::ORIGIN, bounds.size(), val_grad);

        frame.stroke(
            &Path::rectangle(Point::new(0.5, 0.5), Size::new((w - 1.0).max(1.0), (h - 1.0).max(1.0))),
            Stroke::default().with_color(self.border).with_width(1.0),
        );

        let cx = self.sat.clamp(0.0, 1.0) * w;
        let cy = (1.0 - self.val.clamp(0.0, 1.0)) * h;
        let cur_col = hsv_to_rgb(self.hue, self.sat, self.val).to_color(255);
        frame.fill(&Path::circle(Point::new(cx, cy), 7.0), cur_col);
        frame.stroke(
            &Path::circle(Point::new(cx, cy), 7.0),
            Stroke::default().with_color(Color::WHITE).with_width(2.0),
        );
        frame.stroke(
            &Path::circle(Point::new(cx, cy), 8.5),
            Stroke::default()
                .with_color(Color::from_rgba8(0, 0, 0, 0.65))
                .with_width(1.5),
        );

        vec![frame.into_geometry()]
    }

    fn mouse_interaction(
        &self,
        dragging: &Self::State,
        bounds: Rectangle,
        cursor: mouse::Cursor,
    ) -> mouse::Interaction {
        if *dragging || cursor.is_over(bounds) {
            mouse::Interaction::Crosshair
        } else {
            mouse::Interaction::default()
        }
    }
}

struct HueBarCanvas {
    hue: f32,
    sat: f32,
    val: f32,
    border: Color,
}

impl canvas::Program<Message> for HueBarCanvas {
    type State = bool;

    fn update(
        &self,
        dragging: &mut Self::State,
        event: canvas::Event,
        bounds: Rectangle,
        cursor: mouse::Cursor,
    ) -> (canvas::event::Status, Option<Message>) {
        let pick_at = |pos: Point| -> Message {
            let h = ((pos.x - bounds.x) / bounds.width.max(1.0)).clamp(0.0, 1.0) * 360.0;
            Message::ColorPickerHsvChanged(h, self.sat, self.val)
        };

        match event {
            canvas::Event::Mouse(mouse::Event::ButtonPressed(mouse::Button::Left)) => {
                if let Some(pos) = cursor.position_over(bounds) {
                    *dragging = true;
                    return (canvas::event::Status::Captured, Some(pick_at(pos)));
                }
            }
            canvas::Event::Mouse(mouse::Event::CursorMoved { .. }) if *dragging => {
                if let Some(pos) = cursor.position() {
                    return (canvas::event::Status::Captured, Some(pick_at(pos)));
                }
            }
            canvas::Event::Mouse(mouse::Event::ButtonReleased(mouse::Button::Left)) => {
                *dragging = false;
            }
            _ => {}
        }
        (canvas::event::Status::Ignored, None)
    }

    fn draw(
        &self,
        _state: &Self::State,
        renderer: &iced::Renderer,
        _theme: &Theme,
        bounds: Rectangle,
        _cursor: mouse::Cursor,
    ) -> Vec<Geometry> {
        let mut frame = Frame::new(renderer, bounds.size());
        let w = bounds.width;
        let h = bounds.height;

        let hue_grad = canvas::gradient::Linear::new(Point::ORIGIN, Point::new(w, 0.0))
            .add_stop(0.0, Color::from_rgb8(255, 0, 0))
            .add_stop(1.0 / 6.0, Color::from_rgb8(255, 255, 0))
            .add_stop(2.0 / 6.0, Color::from_rgb8(0, 255, 0))
            .add_stop(3.0 / 6.0, Color::from_rgb8(0, 255, 255))
            .add_stop(4.0 / 6.0, Color::from_rgb8(0, 0, 255))
            .add_stop(5.0 / 6.0, Color::from_rgb8(255, 0, 255))
            .add_stop(1.0, Color::from_rgb8(255, 0, 0));
        frame.fill_rectangle(Point::ORIGIN, bounds.size(), hue_grad);

        frame.stroke(
            &Path::rectangle(Point::new(0.5, 0.5), Size::new((w - 1.0).max(1.0), (h - 1.0).max(1.0))),
            Stroke::default().with_color(self.border).with_width(1.0),
        );

        let tx = ((self.hue.rem_euclid(360.0)) / 360.0 * w).clamp(4.0, (w - 4.0).max(4.0));
        let thumb_col = hsv_to_rgb(self.hue, 1.0, 1.0).to_color(255);
        let r = (h * 0.42).max(6.0);
        frame.fill(&Path::circle(Point::new(tx, h * 0.5), r), thumb_col);
        frame.stroke(
            &Path::circle(Point::new(tx, h * 0.5), r),
            Stroke::default().with_color(Color::WHITE).with_width(2.0),
        );
        frame.stroke(
            &Path::circle(Point::new(tx, h * 0.5), r + 1.5),
            Stroke::default()
                .with_color(Color::from_rgba8(0, 0, 0, 0.65))
                .with_width(1.5),
        );

        vec![frame.into_geometry()]
    }

    fn mouse_interaction(
        &self,
        dragging: &Self::State,
        bounds: Rectangle,
        cursor: mouse::Cursor,
    ) -> mouse::Interaction {
        if *dragging || cursor.is_over(bounds) {
            mouse::Interaction::Pointer
        } else {
            mouse::Interaction::default()
        }
    }
}

#[allow(clippy::too_many_arguments)]
pub fn view_overlay<'a>(
    overlay: &'a Overlay,
    cfg: &'a AppConfig,
    lang: Language,
    pal: ThemePalette,
    is_busy: bool,
    spinner_phase: f32,
    win_size: (f32, f32),
    expanded: &'a HashSet<String>,
) -> Option<Element<'a, Message>> {
    match overlay {
        Overlay::Settings => None, // Rendered via views::settings_view::view_settings
        Overlay::ColorPicker {
            field,
            hex_input,
            hue,
            sat,
            val,
        } => {
            let small = win_size.0 < 1000.0 || win_size.1 < 700.0;
            let swatches: &[&str] = &[
                "#818CF8", "#6366F1", "#38BDF8", "#60A5FA", "#34D399", "#2DD4BF", "#FACC15",
                "#F97316", "#FB7185", "#EF4444", "#A78BFA", "#FFFFFF", "#F1F5F9", "#0F1117",
            ];
            let preview_rgb = hsv_to_rgb(*hue, *sat, *val);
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

            let sv_palette = Canvas::new(SvPaletteCanvas {
                hue: *hue,
                sat: *sat,
                val: *val,
                border: pal.border,
            })
            .width(Length::Fill)
            .height(if small { 130 } else { 170 });

            let hue_bar = Canvas::new(HueBarCanvas {
                hue: *hue,
                sat: *sat,
                val: *val,
                border: pal.border,
            })
            .width(Length::Fill)
            .height(22);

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
                text(field_lbl).size(16.0).color(pal.subtle_text),
                sv_palette,
                hue_bar,
                row1,
                row2,
                row![
                    preview_box,
                    text_input("#818CF8", hex_input)
                        .on_input(Message::ColorPickerHexChanged)
                        .size(16.5)
                        .padding([10, 14])
                        .width(Length::Fill)
                        .style(input_style(pal)),
                ]
                .spacing(12)
                .align_y(Alignment::Center),
                row![
                    horizontal_space(),
                    button(text(t(lang, "BtnCancel")).size(16.0))
                        .padding([10, 20])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                    button(text(t(lang, "BtnApplyColor")).size(16.0))
                        .padding([10, 24])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::ApplyColorPicker),
                ]
                .spacing(12),
            ]
            .spacing(12);

            Some(modal_shell(
                pal,
                t(lang, "ColorPickerTitle"),
                Some(t(lang, "ColorPickerSubtitle").to_string()),
                440.0,
                win_size,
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

            let wide = win_size.0 >= 1500.0;
            let compact = win_size.0 < 1000.0 || win_size.1 < 700.0;
            let (chk_sz, chk_txt, bt_sz, bt_pad, ban_sz): (u16, f32, f32, [u16; 2], f32) = if compact {
                (16, 13.5, 13.5, [6, 12], 12.5)
            } else if wide {
                (24, 19.0, 17.5, [10, 20], 17.0)
            } else {
                (20, 17.0, 15.5, [8, 16], 15.5)
            };

            let mut sorted_items: Vec<&BackupItem> = cfg.items.iter().collect();
            sorted_items.sort_by(|a, b| compare_display_names(&a.name, &b.name).then_with(|| a.id.cmp(&b.id)));

            let make_chk = |it: &'a BackupItem| -> Element<'a, Message> {
                let checked = selected_ids.contains(&it.id);
                let id_clone = it.id.clone();
                let kind_lbl = if it.item_type.eq_ignore_ascii_case("Game") {
                    if is_en { "Game" } else { "Игра" }
                } else if is_en {
                    "App"
                } else {
                    "Программа"
                };
                let key = format!("rst:{}", it.id);
                let is_exp = expanded.contains(&key);
                let head = row![
                    checkbox(format!("{} ({kind_lbl})", it.name), checked)
                        .on_toggle(move |v| Message::ToggleRestoreItem(id_clone.clone(), v))
                        .style(chk_style(pal))
                        .size(chk_sz)
                        .text_size(chk_txt),
                    expand_chevron(pal, key, is_exp, compact),
                ]
                .spacing(8)
                .align_y(Alignment::Center);
                let mut col = column![head].spacing(3);
                if is_exp {
                    let mut det = String::new();
                    if it.last_size > 0 {
                        det.push_str(&format_bytes(it.last_size));
                    }
                    if let Some(ts) = &it.last_backup {
                        if !det.is_empty() {
                            det.push_str(" • ");
                        }
                        det.push_str(ts);
                    }
                    let mut locs: Vec<String> = it.paths.clone();
                    locs.extend(it.registry_keys.iter().cloned());
                    if !locs.is_empty() {
                        if !det.is_empty() {
                            det.push_str(" • ");
                        }
                        det.push_str(&locs.join(" | "));
                    }
                    if det.is_empty() {
                        det = t(lang, "NeverBackedUp").to_string();
                    }
                    col = col.push(
                        container(text(det).size(if compact { 12.0 } else { 14.5 }).color(pal.muted_text))
                            .padding(Padding {
                                top: 0.0,
                                right: 0.0,
                                bottom: 4.0,
                                left: if compact { 24.0 } else { 34.0 },
                            }),
                    );
                }
                col.into()
            };

            let gap: u16 = if compact { 6 } else if wide { 12 } else { 8 };
            let list_col: Element<'a, Message> = if sorted_items.is_empty() {
                text(if is_en {
                    "Backup list is empty"
                } else {
                    "Список резервных копий пуст"
                })
                .size(if compact { 13.0 } else { 15.0 })
                .color(pal.muted_text)
                .into()
            } else if wide {
                let half = sorted_items.len().div_ceil(2);
                let mut left = column![].spacing(gap).width(Length::FillPortion(1));
                let mut right = column![].spacing(gap).width(Length::FillPortion(1));
                for (i, it) in sorted_items.iter().enumerate() {
                    if i < half {
                        left = left.push(make_chk(it));
                    } else {
                        right = right.push(make_chk(it));
                    }
                }
                row![left, right].spacing(16).width(Length::Fill).into()
            } else {
                let mut col = column![].spacing(gap);
                for it in sorted_items.iter() {
                    col = col.push(make_chk(it));
                }
                col.into()
            };

            let mut body_col = column![].spacing(if compact { 8 } else { 14 });

            let quick_row = row![
                button(text(if is_en { "Select All" } else { "Выбрать все" }).size(bt_sz))
                    .padding(bt_pad)
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::RestoreSelectAll(true)),
                button(text(if is_en { "Clear" } else { "Снять все" }).size(bt_sz))
                    .padding(bt_pad)
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::RestoreSelectAll(false)),
            ]
            .spacing(if compact { 6 } else { 10 });
            body_col = body_col.push(quick_row);

            if *uac_needed {
                let msg = if is_en {
                    "Some selected items write to HKLM / ProgramData / Program Files and may require Administrator privileges."
                } else {
                    "Некоторые выбранные элементы затрагивают HKLM / ProgramData / Program Files — могут потребоваться права администратора."
                };
                body_col = body_col.push(
                    container(text(msg).size(ban_sz).color(pal.accent_light))
                        .padding(if compact { [6, 10] } else { [10, 14] })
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
                    container(text(msg).size(ban_sz).color(pal.danger))
                        .padding(if compact { [6, 10] } else { [10, 14] })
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

            let banner_h = if compact { 46.0 } else { 58.0 };
            let extra_h = if *uac_needed { banner_h } else { 0.0 }
                + if !running_browsers.is_empty() { banner_h } else { 0.0 };
            let restore_list_h = if compact {
                (win_size.1 - 240.0 - extra_h).clamp(90.0, 420.0)
            } else if wide {
                (win_size.1 - 330.0 - extra_h).clamp(220.0, 780.0)
            } else {
                (win_size.1 - 325.0 - extra_h).clamp(130.0, 420.0)
            };

            body_col = body_col.push(
                scrollable(container(list_col).padding(Padding {
                    top: 6.0,
                    right: 12.0,
                    bottom: 16.0,
                    left: 4.0,
                }))
                .direction(vertical_scrollbar())
                .style(scroll_style(pal))
                .height(Length::Fixed(restore_list_h))
                .width(Length::Fill),
            );

            let restore_lbl = if is_busy {
                if is_en { "Restoring..." } else { "Восстановление..." }
            } else if is_en {
                "Restore Selected"
            } else {
                "Восстановить выбранные"
            };
            let foot_pad: [u16; 2] = if compact { [7, 14] } else if wide { [12, 26] } else { [11, 22] };
            let btn_restore = button(text(restore_lbl).size(bt_sz))
                .padding(foot_pad)
                .style(primary_button_style(pal, 14.0));
            let btn_restore = if is_busy || selected_ids.is_empty() {
                btn_restore
            } else {
                btn_restore.on_press(Message::RunRestoreStart)
            };

            let footer = row![
                horizontal_space(),
                button(text(t(lang, "BtnCancel")).size(bt_sz))
                    .padding(foot_pad)
                    .style(secondary_button_style(pal, 14.0))
                    .on_press(Message::CloseOverlay),
                btn_restore,
            ]
            .spacing(if compact { 8 } else { 12 });

            body_col = body_col.push(footer);
            Some(modal_shell(
                pal,
                title,
                if compact { None } else { Some(sub.to_string()) },
                if wide { 1560.0 } else { 740.0 },
                win_size,
                body_col.into(),
            ))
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

            let wide = win_size.0 >= 1500.0;
            let compact = win_size.0 < 1000.0 || win_size.1 < 700.0;
            let search_w: u16 = if compact { 190 } else if wide { 380 } else { 300 };
            let scanner_list_h = if compact {
                (win_size.1 - 262.0).clamp(110.0, 520.0)
            } else if wide {
                (win_size.1 - 285.0).clamp(240.0, 820.0)
            } else {
                (win_size.1 - 285.0).clamp(160.0, 520.0)
            };
            let (in_sz, in_pad, bt_sz, bt_pad): (f32, [u16; 2], f32, [u16; 2]) = if compact {
                (14.0, [7, 11], 13.5, [6, 11])
            } else if wide {
                (18.0, [11, 16], 17.5, [10, 18])
            } else {
                (16.5, [10, 14], 15.5, [8, 16])
            };

            let top_bar = row![
                text_input(
                    if is_en { "Filter games..." } else { "Поиск игры..." },
                    search
                )
                .on_input(Message::ScannerSearchChanged)
                .width(search_w)
                .padding(in_pad)
                .size(in_sz)
                .style(input_style(pal)),
                horizontal_space(),
                button(text(if is_en { "All" } else { "Все" }).size(bt_sz))
                    .padding(bt_pad)
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::ScannerSelectMode(ScannerSelectKind::All)),
                button(text(if is_en { "New" } else { "Только новые" }).size(bt_sz))
                    .padding(bt_pad)
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::ScannerSelectMode(ScannerSelectKind::NewOnly)),
                button(text(if is_en { "None" } else { "Снять" }).size(bt_sz))
                    .padding(bt_pad)
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::ScannerSelectMode(ScannerSelectKind::None)),
            ]
            .spacing(if compact { 6 } else { 10 })
            .align_y(Alignment::Center);

            let content_area: Element<'_, Message> = if *scanning {
                container(
                    column![
                        text(if is_en {
                            "Scanning Steam, Epic, GOG, Microsoft Store & Known Folders..."
                        } else {
                            "Сканирование Steam, Epic, GOG, Microsoft Store и системных папок..."
                        })
                        .size(18)
                        .color(pal.text),
                        spinner_ring(spinner_phase, pal, 40.0, 4.0),
                    ]
                    .spacing(14)
                    .align_x(Alignment::Center),
                )
                .height(Length::Fixed(scanner_list_h))
                .width(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill)
                .into()
            } else {
                let q = search.trim().to_lowercase();
                let mut shown: Vec<&'a clearcore_core::models::DetectedGame> = results
                    .iter()
                    .filter(|g| q.is_empty() || g.name.to_lowercase().contains(&q))
                    .collect();
                shown.sort_by(|a, b| compare_display_names(&a.name, &b.name));

                let (name_sz, info_sz, chk_sz, card_pad): (f32, f32, u16, [u16; 2]) =
                    if compact {
                        (14.5, 12.0, 17, [8, 12])
                    } else if wide {
                        (20.0, 15.5, 24, [15, 20])
                    } else {
                        (17.5, 14.5, 20, [13, 18])
                    };

                let make_card = |g: &'a clearcore_core::models::DetectedGame| -> Element<'a, Message> {
                    let gid = g.id.clone();
                    let status_tag = if g.already_added {
                        if is_en { " [added]" } else { " [добавлена]" }
                    } else {
                        ""
                    };
                    let summary_line = format!(
                        "{} • {} {}",
                        format_bytes(g.total_bytes),
                        g.file_count,
                        if is_en { "files" } else { "файлов" },
                    );
                    let key = format!("scan:{}", g.id);
                    let is_exp = expanded.contains(&key);
                    let name_row = row![
                        text(format!("{}{status_tag}", g.name))
                            .size(name_sz)
                            .color(pal.text),
                        expand_chevron(pal, key, is_exp, compact),
                    ]
                    .spacing(8)
                    .align_y(Alignment::Center);
                    let mut info_col = column![name_row].spacing(if compact { 2 } else { 4 });
                    if is_exp {
                        info_col = info_col.push(text(summary_line).size(info_sz).color(pal.muted_text));
                        for p in &g.paths {
                            info_col = info_col.push(
                                text(p.as_str())
                                    .size((info_sz - 1.0).max(11.5))
                                    .color(pal.accent_light)
                                    .wrapping(iced::widget::text::Wrapping::WordOrGlyph)
                                    .width(Length::Fill),
                            );
                        }
                    }
                    let card_row = row![
                        checkbox("", g.is_selected)
                            .on_toggle(move |v| Message::ToggleScannedGame(gid.clone(), v))
                            .size(chk_sz)
                            .style(chk_style(pal)),
                        info_col.width(Length::Fill),
                    ]
                    .spacing(if compact { 8 } else { 12 })
                    .align_y(Alignment::Center);

                    container(card_row)
                        .width(Length::Fill)
                        .padding(card_pad)
                        .style(card_style(pal, if compact { 10.0 } else { 14.0 }))
                        .into()
                };

                let gap: u16 = if compact { 5 } else { 8 };
                let list_col: Element<'a, Message> = if wide {
                    let half = shown.len().div_ceil(2);
                    let mut left = column![].spacing(gap).width(Length::FillPortion(1));
                    let mut right = column![].spacing(gap).width(Length::FillPortion(1));
                    for (i, g) in shown.iter().enumerate() {
                        if i < half {
                            left = left.push(make_card(g));
                        } else {
                            right = right.push(make_card(g));
                        }
                    }
                    row![left, right].spacing(12).width(Length::Fill).into()
                } else {
                    let mut col = column![].spacing(gap);
                    for g in shown.iter() {
                        col = col.push(make_card(g));
                    }
                    col.into()
                };
                scrollable(container(list_col).padding(Padding {
                    top: 4.0,
                    right: 12.0,
                    bottom: 20.0,
                    left: 4.0,
                }))
                .direction(vertical_scrollbar())
                .style(scroll_style(pal))
                .height(Length::Fixed(scanner_list_h))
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
                .size(if compact { 13.0 } else if wide { 18.0 } else { 16.0 })
                .color(pal.muted_text),
                horizontal_space(),
                button(text(t(lang, "BtnCancel")).size(bt_sz))
                    .padding(if compact { [7, 14] } else if wide { [12, 24] } else { [11, 20] })
                    .style(secondary_button_style(pal, 14.0))
                    .on_press(Message::CloseOverlay),
                button(text(add_lbl).size(bt_sz))
                    .padding(if compact { [7, 14] } else if wide { [12, 26] } else { [11, 22] })
                    .style(primary_button_style(pal, 14.0))
                    .on_press(Message::AddSelectedScannedGames),
            ]
            .spacing(if compact { 8 } else { 12 })
            .align_y(Alignment::Center);

            Some(modal_shell(
                pal,
                title,
                None,
                if wide { 1560.0 } else { 960.0 },
                win_size,
                column![top_bar, content_area, footer]
                    .spacing(if compact { 8 } else { 12 })
                    .into(),
            ))
        }

        Overlay::AddProgram {
            name,
            is_game,
            paths,
            registry_keys,
            description,
            status_msg,
        } => {
            let is_en = lang == Language::En;
            let title = if is_en {
                "Add Item • Auto-Detect & Custom"
            } else {
                "Добавить элемент • Автопоиск и свой путь"
            };
            let compact = win_size.0 < 1000.0 || win_size.1 < 700.0;
            let wide = win_size.0 >= 1500.0;
            let (lbl_sz, inp_sz, inp_pad, bt_sz, bt_pad, sp): (f32, f32, [u16; 2], f32, [u16; 2], u16) =
                if compact {
                    (13.0, 14.0, [7, 11], 13.5, [6, 12], 8)
                } else if wide {
                    (18.0, 18.5, [12, 16], 18.0, [12, 20], 16)
                } else {
                    (16.0, 16.5, [10, 14], 16.0, [10, 16], 14)
                };
            let row_btn_sz = if compact { 32.0 } else { 38.0 };
            let add_btn_sz = if compact { 28.0 } else { 32.0 };
            let drop_card = container(
                column![
                    text(if is_en {
                        "Drop .lnk / .exe anywhere on the window or pick an executable to auto-detect saves & configs"
                    } else {
                        "Перетащите ярлык (.lnk) или .exe в окно, либо выберите файл для автопоиска конфигов и сейвов"
                    })
                    .size(lbl_sz)
                    .color(pal.text),
                    row![
                        button(text(if is_en { "Pick .exe / .lnk" } else { "Выбрать .exe / .lnk" }).size(bt_sz))
                            .padding(bt_pad)
                            .style(primary_button_style(pal, 12.0))
                            .on_press(Message::AddProgPickFile),
                        button(text(if is_en { "+ Folder" } else { "+ Папка" }).size(bt_sz))
                            .padding(bt_pad)
                            .style(secondary_button_style(pal, 12.0))
                            .on_press(Message::AddProgPickFolder),
                    ]
                    .spacing(if compact { 6 } else { 10 })
                    .align_y(Alignment::Center),
                ]
                .spacing(if compact { 6 } else { 10 }),
            )
            .width(Length::Fill)
            .padding(if compact { [9, 12] } else { [14, 16] })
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
            .width(if compact { 140 } else { 180 })
            .text_size(inp_sz)
            .padding(inp_pad)
            .style(pick_style(pal))
            .menu_style(pick_menu_style(pal));

            let mut paths_list_col = column![].spacing(if compact { 6 } else { 8 });
            for (idx, p_val) in paths.iter().enumerate() {
                let rm_btn = button(
                    container(svg_icon(icons::CLOSE, 14.0, pal.subtle_text))
                        .width(Length::Fill)
                        .height(Length::Fill)
                        .center_x(Length::Fill)
                        .center_y(Length::Fill),
                )
                .width(Length::Fixed(row_btn_sz))
                .height(Length::Fixed(row_btn_sz))
                .padding(0)
                .style(secondary_button_style(pal, 10.0))
                .on_press(Message::AddProgRemovePathRow(idx));

                paths_list_col = paths_list_col.push(
                    row![
                        text_input(r"%APPDATA%\AppName", p_val)
                            .on_input(move |v| Message::AddProgPathChanged(idx, v))
                            .size(inp_sz)
                            .padding(inp_pad)
                            .width(Length::Fill)
                            .style(input_style(pal)),
                        rm_btn,
                    ]
                    .spacing(8)
                    .align_y(Alignment::Center),
                );
            }

            let add_path_btn = button(
                container(svg_icon(icons::PLUS, 15.0, pal.text))
                    .width(Length::Fill)
                    .height(Length::Fill)
                    .center_x(Length::Fill)
                    .center_y(Length::Fill),
            )
            .width(Length::Fixed(add_btn_sz))
            .height(Length::Fixed(add_btn_sz))
            .padding(0)
            .style(secondary_button_style(pal, 10.0))
            .on_press(Message::AddProgAddPathRow);

            let mut reg_list_col = column![].spacing(if compact { 6 } else { 8 });
            for (idx, r_val) in registry_keys.iter().enumerate() {
                let rm_btn = button(
                    container(svg_icon(icons::CLOSE, 14.0, pal.subtle_text))
                        .width(Length::Fill)
                        .height(Length::Fill)
                        .center_x(Length::Fill)
                        .center_y(Length::Fill),
                )
                .width(Length::Fixed(row_btn_sz))
                .height(Length::Fixed(row_btn_sz))
                .padding(0)
                .style(secondary_button_style(pal, 10.0))
                .on_press(Message::AddProgRemoveRegistryRow(idx));

                reg_list_col = reg_list_col.push(
                    row![
                        text_input(r"HKEY_CURRENT_USER\Software\AppName", r_val)
                            .on_input(move |v| Message::AddProgRegistryChanged(idx, v))
                            .size(inp_sz)
                            .padding(inp_pad)
                            .width(Length::Fill)
                            .style(input_style(pal)),
                        rm_btn,
                    ]
                    .spacing(8)
                    .align_y(Alignment::Center),
                );
            }

            let add_reg_btn = button(
                container(svg_icon(icons::PLUS, 15.0, pal.text))
                    .width(Length::Fill)
                    .height(Length::Fill)
                    .center_x(Length::Fill)
                    .center_y(Length::Fill),
            )
            .width(Length::Fixed(add_btn_sz))
            .height(Length::Fixed(add_btn_sz))
            .padding(0)
            .style(secondary_button_style(pal, 10.0))
            .on_press(Message::AddProgAddRegistryRow);

            let form = column![
                drop_card,
                row![
                    column![
                        text(if is_en { "Name:" } else { "Название:" }).size(lbl_sz).color(pal.subtle_text),
                        text_input("OBS Studio / Elden Ring", name)
                            .on_input(Message::AddProgNameChanged)
                            .size(inp_sz)
                            .padding(inp_pad)
                            .style(input_style(pal)),
                    ]
                    .spacing(if compact { 4 } else { 6 })
                    .width(Length::Fill),
                    column![
                        text(if is_en { "Category:" } else { "Тип:" }).size(lbl_sz).color(pal.subtle_text),
                        type_pick,
                    ]
                    .spacing(if compact { 4 } else { 6 }),
                ]
                .spacing(if compact { 8 } else { 12 }),
                column![
                    row![
                        text(if is_en { "Paths (folders & files):" } else { "Пути к папкам и файлам:" })
                            .size(lbl_sz)
                            .color(pal.subtle_text)
                            .width(Length::Fill),
                        add_path_btn,
                    ]
                    .spacing(8)
                    .width(Length::Fill)
                    .align_y(Alignment::Center),
                    paths_list_col,
                ]
                .spacing(if compact { 4 } else { 6 }),
                column![
                    row![
                        text(if is_en { "Registry keys:" } else { "Ветки реестра:" })
                            .size(lbl_sz)
                            .color(pal.subtle_text)
                            .width(Length::Fill),
                        add_reg_btn,
                    ]
                    .spacing(8)
                    .width(Length::Fill)
                    .align_y(Alignment::Center),
                    reg_list_col,
                ]
                .spacing(if compact { 4 } else { 6 }),
                column![
                    text(if is_en { "Description:" } else { "Описание:" })
                        .size(lbl_sz)
                        .color(pal.subtle_text),
                    text_input("", description)
                        .on_input(Message::AddProgDescChanged)
                        .size(inp_sz)
                        .padding(inp_pad)
                        .style(input_style(pal)),
                ]
                .spacing(if compact { 4 } else { 6 }),
            ]
            .spacing(sp);

            let mut form_inner = column![form].spacing(sp);
            if !status_msg.is_empty() {
                form_inner = form_inner.push(
                    container(text(status_msg).size(lbl_sz).color(pal.subtle_text))
                        .width(Length::Fill)
                        .padding([4, 2]),
                );
            }

            let add_scroll_h = if compact {
                (win_size.1 - 195.0).clamp(220.0, 640.0)
            } else {
                (win_size.1 - 220.0).clamp(280.0, 780.0)
            };
            let form_scroll = scrollable(container(form_inner).padding(Padding {
                top: 2.0,
                right: 12.0,
                bottom: 8.0,
                left: 2.0,
            }))
            .direction(vertical_scrollbar())
            .style(scroll_style(pal))
            .height(Length::Fixed(add_scroll_h))
            .width(Length::Fill);

            let footer = row![
                horizontal_space(),
                button(text(t(lang, "BtnCancel")).size(bt_sz))
                    .padding(if compact { [7, 14] } else { [11, 20] })
                    .style(secondary_button_style(pal, 14.0))
                    .on_press(Message::CloseOverlay),
                button(text(if is_en { "Save" } else { "Сохранить" }).size(bt_sz))
                    .padding(if compact { [7, 16] } else { [11, 24] })
                    .style(primary_button_style(pal, 14.0))
                    .on_press(Message::AddProgSave),
            ]
            .spacing(12);

            let col = column![form_scroll, footer].spacing(14);
            Some(modal_shell(pal, title, None, if wide { 1160.0 } else { 920.0 }, win_size, col.into()))
        }

        Overlay::Info { title, body } => {
            let content = column![
                container(
                    scrollable(
                        container(
                            text(body)
                                .size(17.5)
                                .line_height(1.5)
                                .color(pal.text),
                        )
                        .padding(Padding {
                            top: 4.0,
                            right: 12.0,
                            bottom: 12.0,
                            left: 4.0,
                        }),
                    )
                    .direction(vertical_scrollbar())
                    .style(scroll_style(pal))
                    .height(Length::Shrink)
                )
                .max_height((win_size.1 - 245.0).clamp(160.0, 460.0))
                .width(Length::Fill)
                .padding([18, 22])
                .style(card_style(pal, 16.0)),
                row![
                    horizontal_space(),
                    button(text(if lang == Language::En { "Got it" } else { "Понятно" }).size(16.5))
                        .padding([10, 24])
                        .style(primary_button_style(pal, 14.0))
                        .on_press(Message::CloseOverlay),
                ],
            ]
            .spacing(16);
            Some(modal_shell(pal, title, None, 580.0, win_size, content.into()))
        }

        Overlay::Alert {
            title,
            body,
            is_error,
        } => {
            let txt_col = if *is_error { pal.danger } else { pal.text };
            let content = column![
                container(text(body).size(16.5).color(txt_col))
                    .width(Length::Fill)
                    .padding([18, 20])
                    .style(card_style(pal, 14.0)),
                row![
                    horizontal_space(),
                    button(text(if lang == Language::En { "OK" } else { "Понятно" }).size(16.5))
                        .padding([10, 24])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                ],
            ]
            .spacing(16);
            Some(modal_shell(pal, title, None, 540.0, win_size, content.into()))
        }

        Overlay::Confirm {
            title,
            body,
            action,
        } => {
            let is_en = lang == Language::En;
            let content = column![
                container(text(body).size(16.5).color(pal.text))
                    .width(Length::Fill)
                    .padding([18, 20])
                    .style(card_style(pal, 14.0)),
                row![
                    horizontal_space(),
                    button(text(t(lang, "BtnCancel")).size(16.5))
                        .padding([10, 20])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                    button(text(if is_en { "Yes" } else { "Да" }).size(16.5))
                        .padding([10, 24])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::ConfirmActionProceed(action.clone())),
                ]
                .spacing(12),
            ]
            .spacing(16);
            Some(modal_shell(pal, title, None, 540.0, win_size, content.into()))
        }

        Overlay::Prompt {
            title,
            label,
            value,
            ..
        } => {
            let content = column![
                text(label).size(16.0).color(pal.subtle_text),
                text_input("", value)
                    .on_input(Message::PromptValueChanged)
                    .size(16.5)
                    .padding([11, 14])
                    .style(input_style(pal)),
                row![
                    horizontal_space(),
                    button(text(t(lang, "BtnCancel")).size(16.5))
                        .padding([10, 20])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                    button(text("OK").size(16.5))
                        .padding([10, 24])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::PromptSubmit),
                ]
                .spacing(12),
            ]
            .spacing(14);
            Some(modal_shell(pal, title, None, 560.0, win_size, content.into()))
        }

        Overlay::AddRedirect { source, target } => {
            let is_en = lang == Language::En;
            let content = column![
                text(t(lang, "RedirectSource")).size(16.0).color(pal.subtle_text),
                row![
                    text_input(r"D:\Games\Saves", source)
                        .on_input(Message::RedirectSourceChanged)
                        .size(16.5)
                        .padding([10, 14])
                        .width(Length::Fill)
                        .style(input_style(pal)),
                    button(text(t(lang, "BtnBrowse")).size(16.0))
                        .padding([10, 16])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::BrowseRedirectSource),
                ]
                .spacing(10),
                text(t(lang, "RedirectTarget")).size(16.0).color(pal.subtle_text),
                row![
                    text_input(r"E:\MovedSaves", target)
                        .on_input(Message::RedirectTargetChanged)
                        .size(16.5)
                        .padding([10, 14])
                        .width(Length::Fill)
                        .style(input_style(pal)),
                    button(text(t(lang, "BtnBrowse")).size(16.0))
                        .padding([10, 16])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::BrowseRedirectTarget),
                ]
                .spacing(10),
                row![
                    horizontal_space(),
                    button(text(t(lang, "BtnCancel")).size(16.5))
                        .padding([10, 20])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::CloseOverlay),
                    button(text(if is_en { "Add" } else { "Добавить" }).size(16.5))
                        .padding([10, 24])
                        .style(primary_button_style(pal, 12.0))
                        .on_press(Message::SubmitRedirect),
                ]
                .spacing(12),
            ]
            .spacing(12);
            Some(modal_shell(
                pal,
                t(lang, "BtnAddRedirect"),
                None,
                600.0,
                win_size,
                content.into(),
            ))
        }
    }
}
