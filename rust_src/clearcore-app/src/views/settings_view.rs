use std::sync::OnceLock;

use clearcore_core::i18n::{t, Language};
use clearcore_core::models::{display_store_name, AppConfig, STORE_DISPLAY_OPTIONS};
use iced::widget::canvas::{self, Canvas, Frame, Geometry, Path};
use iced::widget::image::Handle;
use iced::widget::{
    button, checkbox, column, container, horizontal_space, image, mouse_area, opaque, pick_list,
    row, scrollable, slider, stack, text, text_input, tooltip, vertical_space,
};
use iced::{mouse, Alignment, Background, Border, Color, ContentFit, Element, Length, Padding, Point, Rectangle, Size, Theme};

use crate::icons::{self, svg_icon};
use crate::state::{CloudStoreKind, ColorField, Message, PromptTarget, SettingsTab};
use crate::theme::{
    card_style, chk_style, input_style, modal_style, parse_hex_color,
    pick_menu_style, pick_style, relative_luminance, scroll_style, secondary_button_style,
    segmented_btn_style, sidebar_nav_style, sidebar_style, sld_style, vertical_scrollbar,
    ThemePalette, THEME_PRESETS,
};

const TELEGRAM_ICON_BYTES: &[u8] = include_bytes!("../../assets/telegram.png");
const GITHUB_ICON_BYTES: &[u8] = include_bytes!("../../assets/github.png");

#[derive(Clone)]
struct SocialIconAsset {
    handle: Handle,
    mask_32: Vec<u8>,
}

fn decode_png_asset(bytes: &[u8]) -> SocialIconAsset {
    let Ok(dyn_img) = ::image::load_from_memory(bytes) else {
        return SocialIconAsset {
            handle: Handle::from_rgba(1, 1, vec![0, 0, 0, 0]),
            mask_32: vec![0; 32 * 32],
        };
    };
    let rgba = dyn_img.to_rgba8();
    let (w, h) = rgba.dimensions();
    if w == 0 || h == 0 {
        return SocialIconAsset {
            handle: Handle::from_rgba(1, 1, vec![0, 0, 0, 0]),
            mask_32: vec![0; 32 * 32],
        };
    }

    let (mut min_x, mut min_y, mut max_x, mut max_y) = (w, h, 0u32, 0u32);
    for (x, y, px) in rgba.enumerate_pixels() {
        if px[3] > 8 {
            min_x = min_x.min(x);
            min_y = min_y.min(y);
            max_x = max_x.max(x);
            max_y = max_y.max(y);
        }
    }

    let cropped = if max_x >= min_x && max_y >= min_y {
        let bw = max_x - min_x + 1;
        let bh = max_y - min_y + 1;
        let side = bw.max(bh);
        let pad = ((side as f32) * 0.04).round() as u32;
        let target_side = (side + pad * 2).min(w.max(h));
        let cx = min_x + bw / 2;
        let cy = min_y + bh / 2;
        let mut square = ::image::RgbaImage::new(target_side, target_side);
        let half = target_side / 2;
        let ox = cx.saturating_sub(half);
        let oy = cy.saturating_sub(half);
        for sy in 0..target_side {
            for sx in 0..target_side {
                let ix = ox + sx;
                let iy = oy + sy;
                if ix < w && iy < h {
                    square.put_pixel(sx, sy, *rgba.get_pixel(ix, iy));
                }
            }
        }
        square
    } else {
        rgba
    };

    // Premultiply alpha before Lanczos3 downscale to keep edges smooth without dark/white fringes
    let mut premul = cropped;
    for px in premul.pixels_mut() {
        let a = u16::from(px[3]);
        if a == 0 {
            px[0] = 0;
            px[1] = 0;
            px[2] = 0;
        } else {
            px[0] = ((u16::from(px[0]) * a + 127) / 255) as u8;
            px[1] = ((u16::from(px[1]) * a + 127) / 255) as u8;
            px[2] = ((u16::from(px[2]) * a + 127) / 255) as u8;
        }
    }

    let mut resized = ::image::imageops::resize(
        &premul,
        96,
        96,
        ::image::imageops::FilterType::Lanczos3,
    );
    for px in resized.pixels_mut() {
        let a = u16::from(px[3]);
        for ch in &mut px.0[..3] {
            *ch = (u16::from(*ch) * 255 + a / 2)
                .checked_div(a)
                .map_or(0, |v| v.min(255) as u8);
        }
    }

    let mut mask_32 = vec![0u8; 32 * 32];
    for gy in 0..32u32 {
        for gx in 0..32u32 {
            let mut sum = 0u32;
            for dy in 0..3u32 {
                for dx in 0..3u32 {
                    sum += u32::from(resized.get_pixel(gx * 3 + dx, gy * 3 + dy)[3]);
                }
            }
            mask_32[(gy * 32 + gx) as usize] = (sum / 9) as u8;
        }
    }

    SocialIconAsset {
        handle: Handle::from_rgba(96, 96, resized.into_raw()),
        mask_32,
    }
}

fn telegram_icon_asset() -> &'static SocialIconAsset {
    static ASSET: OnceLock<SocialIconAsset> = OnceLock::new();
    ASSET.get_or_init(|| decode_png_asset(TELEGRAM_ICON_BYTES))
}

fn github_icon_asset() -> &'static SocialIconAsset {
    static ASSET: OnceLock<SocialIconAsset> = OnceLock::new();
    ASSET.get_or_init(|| decode_png_asset(GITHUB_ICON_BYTES))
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
    pub social_shimmer_t: f32,
}

struct SocialShimmerProgram {
    t: f32,
    tip: (f32, f32),
    ico_sz: f32,
    mask_32: &'static [u8],
}

impl canvas::Program<Message> for SocialShimmerProgram {
    type State = ();

    fn draw(
        &self,
        _state: &Self::State,
        renderer: &iced::Renderer,
        _theme: &Theme,
        bounds: Rectangle,
        _cursor: mouse::Cursor,
    ) -> Vec<Geometry> {
        if self.t < 0.0 || self.t > 1.30 {
            return Vec::new();
        }
        let mut frame = Frame::new(renderer, bounds.size());
        let margin = (bounds.width - self.ico_sz) * 0.5;
        let cell = self.ico_sz / 32.0;

        // Phase 1: Pure-white parallel diagonal wave masked strictly to the icon silhouette (0.0 .. 0.78s)
        if self.t <= 0.78 {
            let u = (self.t / 0.78).clamp(0.0, 1.0);
            let e = u * u * (3.0 - 2.0 * u);
            let band_pos = -0.28 + e * 1.56;
            let half_w = 0.20_f32;

            for gy in 0..32usize {
                for gx in 0..32usize {
                    let a = self.mask_32[gy * 32 + gx];
                    if a < 10 {
                        continue;
                    }
                    let ux = (gx as f32 + 0.5) / 32.0;
                    let uy = (gy as f32 + 0.5) / 32.0;
                    let d = 0.65 * ux + 0.35 * (1.0 - uy);
                    let dist = (d - band_pos).abs();
                    if dist < half_w {
                        let w_bell = 0.5 * (1.0 + (std::f32::consts::PI * dist / half_w).cos());
                        let alpha = 0.58 * w_bell * w_bell * (f32::from(a) / 255.0);
                        frame.fill(
                            &Path::rectangle(
                                Point::new(margin + (gx as f32) * cell, margin + (gy as f32) * cell),
                                Size::new(cell + 0.5, cell + 0.5),
                            ),
                            Color::from_rgba(1.0, 1.0, 1.0, alpha),
                        );
                    }
                }
            }
        }

        // Phase 2: Crisp pure-white 4-point sparkle at the exact tip (0.58 .. 1.28s)
        if self.t >= 0.58 && self.t <= 1.28 {
            let s = ((self.t - 0.58) / 0.70).clamp(0.0, 1.0);
            let env = (std::f32::consts::PI * s).sin().powf(0.85);
            let tx = margin + self.tip.0 * self.ico_sz;
            let ty = margin + self.tip.1 * self.ico_sz;

            frame.fill(
                &Path::circle(Point::new(tx, ty), 6.5 * env),
                Color::from_rgba(1.0, 1.0, 1.0, 0.22 * env),
            );

            let rot = 0.20 * s;
            let outer = 9.5 * env;
            let inner = 1.4 * env;
            let star = Path::new(|b| {
                for k in 0..8 {
                    let ang = rot + (k as f32) * std::f32::consts::FRAC_PI_4;
                    let r = if k % 2 == 0 { outer } else { inner };
                    let pt = Point::new(tx + ang.cos() * r, ty + ang.sin() * r);
                    if k == 0 {
                        b.move_to(pt);
                    } else {
                        b.line_to(pt);
                    }
                }
                b.close();
            });
            frame.fill(&star, Color::from_rgba(1.0, 1.0, 1.0, 0.96 * env));

            frame.fill(
                &Path::circle(Point::new(tx, ty), 1.8 * env),
                Color::from_rgba(1.0, 1.0, 1.0, env),
            );
        }

        vec![frame.into_geometry()]
    }
}

fn social_icon_with_shimmer<'a>(
    asset: &'static SocialIconAsset,
    btn_sz: u16,
    ico_sz: u16,
    t: f32,
    tip: (f32, f32),
) -> Element<'a, Message> {
    let img = container(
        image(asset.handle.clone())
            .width(ico_sz)
            .height(ico_sz)
            .content_fit(ContentFit::Contain),
    )
    .width(Length::Fill)
    .height(Length::Fill)
    .center_x(Length::Fill)
    .center_y(Length::Fill);

    let shimmer = Canvas::new(SocialShimmerProgram {
        t,
        tip,
        ico_sz: f32::from(ico_sz),
        mask_32: &asset.mask_32,
    })
    .width(Length::Fixed(f32::from(btn_sz)))
    .height(Length::Fixed(f32::from(btn_sz)));

    stack![img, shimmer]
        .width(Length::Fixed(f32::from(btn_sz)))
        .height(Length::Fixed(f32::from(btn_sz)))
        .into()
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
        text(t(lang, title_key)).size(22.0).color(pal.text),
        button(
            container(svg_icon(icons::INFO_OUTLINE, 22.0, pal.muted_text))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(32)
        .height(32)
        .padding(0)
        .style(move |_, status| {
            let bg = match status {
                button::Status::Hovered | button::Status::Pressed => pal.hover,
                _ => Color::TRANSPARENT,
            };
            button::Style {
                background: Some(Background::Color(bg)),
                border: Border {
                    radius: 16.0.into(),
                    ..Default::default()
                },
                ..Default::default()
            }
        })
        .on_press(Message::ShowInfo(info_title, info_desc)),
    ]
    .spacing(10)
    .align_y(Alignment::Center)
    .into()
}

fn neutral_remove_btn<'a>(pal: ThemePalette, msg: Message) -> Element<'a, Message> {
    button(
        container(svg_icon(icons::CLOSE, 15.0, pal.subtle_text))
            .width(Length::Fill)
            .height(Length::Fill)
            .center_x(Length::Fill)
            .center_y(Length::Fill),
    )
    .width(36)
    .height(36)
    .padding(0)
    .style(secondary_button_style(pal, 18.0))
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
            svg_icon(icons::PLUS, 16.0, pal.text),
            text(label).size(size),
        ]
        .spacing(8)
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
        .width(20)
        .height(20)
        .style(move |_| container::Style {
            background: Some(Background::Color(thumb_col)),
            border: Border {
                radius: 10.0.into(),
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
            .width(52)
            .height(28)
            .padding(Padding {
                top: 4.0,
                right: 4.0,
                bottom: 4.0,
                left: 4.0,
            })
            .align_y(Alignment::Center),
    )
    .width(52)
    .height(28)
    .padding(0)
    .style(move |_, _| button::Style {
        background: Some(Background::Color(track_bg)),
        border: Border {
            color: track_brd,
            width: 1.0,
            radius: 14.0.into(),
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
        container(text(hex.to_uppercase()).size(16.5).color(fg))
            .width(136)
            .align_x(Alignment::Center),
    )
    .padding([10, 14])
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
    container(text("Aa").size(12.5).color(acc_col))
        .width(26)
        .height(26)
        .align_x(Alignment::Center)
        .align_y(Alignment::Center)
        .style(move |_| container::Style {
            background: Some(Background::Color(bg_col)),
            border: Border {
                color: acc_col,
                width: 1.5,
                radius: 13.0.into(),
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
    compact: bool,
) -> Element<'a, Message> {
    let row_el = row![
        text(label_text)
            .size(if compact { 16.5 } else { 18.5 })
            .color(pal.text)
            .width(Length::Fill),
        right_ctrl,
    ]
    .spacing(if compact { 10 } else { 16 })
    .width(Length::Fill)
    .align_y(Alignment::Center);

    let row_box = container(row_el).width(Length::Fill).padding([16, 4]);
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
    let narrow = props.win_width < 1120.0;

    let gen_active = props.active_tab == SettingsTab::General;
    let app_active = props.active_tab == SettingsTab::Appearance;

    let nav_general = button(
        row![
            svg_icon(
                icons::SETTINGS,
                if narrow { 18.0 } else { 20.0 },
                if gen_active { pal.text } else { pal.muted_text }
            ),
            text(t(lang, "SettingsTabGeneral")).size(if narrow { 16.5 } else { 18.5 }),
        ]
        .spacing(12)
        .align_y(Alignment::Center),
    )
    .width(Length::Fill)
    .padding(if narrow { [13, 14] } else { [15, 18] })
    .style(sidebar_nav_style(pal, gen_active))
    .on_press(Message::SwitchSettingsTab(SettingsTab::General));

    let nav_appearance = button(
        row![
            svg_icon(
                icons::PALETTE,
                if narrow { 18.0 } else { 20.0 },
                if app_active { pal.text } else { pal.muted_text }
            ),
            text(t(lang, "SettingsTabAppearance")).size(if narrow { 16.5 } else { 18.5 }),
        ]
        .spacing(12)
        .align_y(Alignment::Center),
    )
    .width(Length::Fill)
    .padding(if narrow { [13, 14] } else { [15, 18] })
    .style(sidebar_nav_style(pal, app_active))
    .on_press(Message::SwitchSettingsTab(SettingsTab::Appearance));

    // Telegram & GitHub icons live at bottom of Settings Sidebar (matching main menu FAB size, no circle border)
    let social_btn_sz: u16 = if narrow { 62 } else { 72 };
    let social_ico_sz: u16 = if narrow { 52 } else { 60 };
    let tg_t = props.social_shimmer_t;
    let gh_t = (props.social_shimmer_t + 7.0 - 0.28) % 7.0;

    let tg_btn = tooltip(
        button(social_icon_with_shimmer(
            telegram_icon_asset(),
            social_btn_sz,
            social_ico_sz,
            tg_t,
            (0.949, 0.154),
        ))
        .width(social_btn_sz)
        .height(social_btn_sz)
        .padding(0)
        .style(|_, _| button::Style {
            background: None,
            border: Border::default(),
            ..Default::default()
        })
        .on_press(Message::OpenUrl("https://t.me/clear_hub".to_string())),
        container(text(t(lang, "BtnTelegramTip")).size(14.5).color(pal.text))
            .padding([8, 12])
            .style(card_style(pal, 10.0)),
        tooltip::Position::Top,
    );

    let gh_btn = tooltip(
        button(social_icon_with_shimmer(
            github_icon_asset(),
            social_btn_sz,
            social_ico_sz,
            gh_t,
            (0.819, 0.040),
        ))
        .width(social_btn_sz)
        .height(social_btn_sz)
        .padding(0)
        .style(|_, _| button::Style {
            background: None,
            border: Border::default(),
            ..Default::default()
        })
        .on_press(Message::OpenUrl("https://github.com/CClearHub".to_string())),
        container(text(t(lang, "BtnGitHubTip")).size(14.5).color(pal.text))
            .padding([8, 12])
            .style(card_style(pal, 10.0)),
        tooltip::Position::Top,
    );

    let sidebar = container(
        column![
            text(t(lang, "SettingsTitle"))
                .size(if narrow { 21 } else { 24 })
                .color(pal.text),
            nav_general,
            nav_appearance,
            vertical_space(),
            container(
                row![tg_btn, gh_btn]
                    .spacing(if narrow { 14 } else { 20 })
                    .align_y(Alignment::Center),
            )
            .width(Length::Fill)
            .center_x(Length::Fill),
        ]
        .spacing(12),
    )
    .width(if narrow { 205 } else { 256 })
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
        text(header_title)
            .size(26)
            .color(pal.text)
            .width(Length::Fill),
        button(
            container(svg_icon(icons::CLOSE, 16.0, pal.muted_text))
                .width(Length::Fill)
                .height(Length::Fill)
                .center_x(Length::Fill)
                .center_y(Length::Fill),
        )
        .width(Length::Fixed(38.0))
        .height(Length::Fixed(38.0))
        .padding(0)
        .style(move |_, status| {
            let bg = match status {
                button::Status::Hovered | button::Status::Pressed => pal.hover,
                _ => Color::TRANSPARENT,
            };
            button::Style {
                background: Some(Background::Color(bg)),
                border: Border {
                    radius: 19.0.into(),
                    ..Default::default()
                },
                ..Default::default()
            }
        })
        .on_press(Message::CloseOverlay),
    ]
    .spacing(12)
    .width(Length::Fill)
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
        .direction(vertical_scrollbar())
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
            container(right_pane).padding(if narrow {
                Padding {
                    top: 16.0,
                    right: 16.0,
                    bottom: 14.0,
                    left: 16.0,
                }
            } else {
                Padding {
                    top: 20.0,
                    right: 20.0,
                    bottom: 16.0,
                    left: 22.0,
                }
            }),
        ]
        .height(Length::Fill),
    )
    .max_width(modal_max_w)
    .width(Length::Fill)
    .height(Length::Fill)
    .style(modal_style(pal));

    let blocked = mouse_area(modal_card).on_press(Message::NoOp);
    let outer_pad = if narrow {
        Padding {
            top: 42.0,
            right: 14.0,
            bottom: 16.0,
            left: 14.0,
        }
    } else if two_cols {
        Padding {
            top: 42.0,
            right: 28.0,
            bottom: 20.0,
            left: 28.0,
        }
    } else {
        Padding {
            top: 42.0,
            right: 32.0,
            bottom: 20.0,
            left: 32.0,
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
    let narrow = props.win_width < 1120.0;
    let pick_w: u16 = if narrow { 240 } else { 290 };
    let pick_fmt_w: u16 = if narrow { 240 } else { 280 };
    let store_w: u16 = if narrow { 150 } else { 168 };
    let path_chars: usize = if narrow { 32 } else { 42 };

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
            text(t(lang, "LanguageLabel")).size(18.5).color(pal.text),
            horizontal_space(),
            pick_list(lang_opts, lang_sel, move |s| {
                Message::SetLanguage(if s == lang_en {
                    Language::En
                } else {
                    Language::Ru
                })
            })
            .width(pick_w)
            .text_size(17.5)
            .padding([11, 16])
            .style(pick_style(pal))
            .menu_style(pick_menu_style(pal)),
        ]
        .spacing(16)
        .align_y(Alignment::Center),
    )
    .width(Length::Fill)
    .padding([24, 26])
    .style(card_style(pal, 18.0));

    let sec1 = column![
        section_header_above(pal, lang, "OtherTitle", "InfoSettingsTitle", "InfoSettingsDesc"),
        sec1_box,
    ]
    .spacing(10)
    .width(Length::Fill);

    // 2. Scanning Options (Header above box)
    let sec2_box = container(
        column![
            checkbox(t(lang, "OverrideMaxThreads"), cfg.override_max_threads)
                .on_toggle(Message::ToggleOverrideThreads)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            checkbox(t(lang, "ExcludeScreenshots"), cfg.exclude_store_screenshots)
                .on_toggle(Message::ToggleExcludeScreenshots)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            checkbox(t(lang, "ShowDeselected"), cfg.show_deselected_games)
                .on_toggle(Message::ToggleShowDeselected)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            checkbox(t(lang, "ShowUnchanged"), cfg.show_unchanged_games)
                .on_toggle(Message::ToggleShowUnchanged)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            checkbox(t(lang, "ShowUnscanned"), cfg.show_unscanned_games)
                .on_toggle(Message::ToggleShowUnscanned)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            container(text(t(lang, "ExcludeCloudHeader")).size(16.5).color(pal.subtle_text))
                .padding(Padding {
                    top: 8.0,
                    right: 0.0,
                    bottom: 0.0,
                    left: 0.0,
                }),
            row![
                checkbox("Epic", cfg.cloud_exclude_epic)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Epic, v))
                    .style(chk_style(pal))
                    .size(20)
                    .text_size(17.0),
                checkbox("GOG", cfg.cloud_exclude_gog)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Gog, v))
                    .style(chk_style(pal))
                    .size(20)
                    .text_size(17.0),
                checkbox("Origin / EA", cfg.cloud_exclude_origin)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Origin, v))
                    .style(chk_style(pal))
                    .size(20)
                    .text_size(17.0),
            ]
            .spacing(20)
            .align_y(Alignment::Center),
            row![
                checkbox("Steam", cfg.cloud_exclude_steam)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Steam, v))
                    .style(chk_style(pal))
                    .size(20)
                    .text_size(17.0),
                checkbox("Uplay", cfg.cloud_exclude_uplay)
                    .on_toggle(|v| Message::ToggleCloudExclude(CloudStoreKind::Uplay, v))
                    .style(chk_style(pal))
                    .size(20)
                    .text_size(17.0),
            ]
            .spacing(20)
            .align_y(Alignment::Center),
        ]
        .spacing(13),
    )
    .width(Length::Fill)
    .padding([24, 26])
    .style(card_style(pal, 18.0));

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
    .spacing(10)
    .width(Length::Fill);

    // 3. Backup Parameters (Split cramped rows vertically for large readable layout)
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
                text(t(lang, "RetentionFull")).size(18.0).color(pal.subtle_text),
                horizontal_space(),
                button(text("-").size(18.0))
                    .padding([6, 16])
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::AdjustFullLimit(-1)),
                text(cfg.max_zip_archives_to_keep.to_string())
                    .size(19.0)
                    .color(pal.text),
                button(text("+").size(18.0))
                    .padding([6, 16])
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::AdjustFullLimit(1)),
            ]
            .spacing(12)
            .align_y(Alignment::Center),
            row![
                text(t(lang, "RetentionDiff")).size(18.0).color(pal.subtle_text),
                horizontal_space(),
                button(text("-").size(18.0))
                    .padding([6, 16])
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::AdjustDiffLimit(-1)),
                text(cfg.differential_limit.to_string())
                    .size(19.0)
                    .color(pal.text),
                button(text("+").size(18.0))
                    .padding([6, 16])
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::AdjustDiffLimit(1)),
            ]
            .spacing(12)
            .align_y(Alignment::Center),
            row![
                text(t(lang, "FormatLabel")).size(18.0).color(pal.subtle_text),
                horizontal_space(),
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
                .width(pick_fmt_w)
                .text_size(17.5)
                .padding([11, 16])
                .style(pick_style(pal))
                .menu_style(pick_menu_style(pal)),
            ]
            .spacing(14)
            .align_y(Alignment::Center),
            checkbox(t(lang, "AutoStartup"), cfg.auto_on_startup)
                .on_toggle(Message::ToggleAutoStartup)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            checkbox(t(lang, "AutoShutdown"), cfg.auto_on_shutdown)
                .on_toggle(Message::ToggleAutoShutdown)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            checkbox(t(lang, "OnlyConstructive"), cfg.only_constructive)
                .on_toggle(Message::ToggleOnlyConstructive)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            checkbox(t(lang, "LightModsMode"), cfg.light_mods_mode)
                .on_toggle(Message::ToggleLightMods)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            checkbox(t(lang, "AutoCheckUpdates"), cfg.auto_check_updates)
                .on_toggle(Message::ToggleAutoUpdates)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.5),
            row![
                button(text(t(lang, "BtnCheckUpdates")).size(16.5))
                    .padding([10, 20])
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::CheckUpdatesNow),
            ],
            column![
                text(t(lang, "StoragePathLabel"))
                    .size(17.5)
                    .color(pal.subtle_text),
                row![
                    text_input("Storage", &cfg.backup_folder)
                        .on_input(Message::BackupFolderChanged)
                        .size(17.5)
                        .padding([11, 14])
                        .width(Length::Fill)
                        .style(input_style(pal)),
                    button(text(t(lang, "BtnBrowse")).size(16.5))
                        .padding([11, 20])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::BrowseBackupFolder),
                ]
                .spacing(12)
                .align_y(Alignment::Center),
            ]
            .spacing(8),
        ]
        .spacing(14),
    )
    .width(Length::Fill)
    .padding([24, 26])
    .style(card_style(pal, 18.0));

    let sec3 = column![
        section_header_above(pal, lang, "SectionBackup", "InfoBackupTitle", "InfoBackupDesc"),
        sec3_box,
    ]
    .spacing(10)
    .width(Length::Fill);

    // 4. Manifest Database (Header above box)
    let sec4_box = container(
        column![
            text_input("", &cfg.manifest_url)
                .on_input(Message::ManifestUrlChanged)
                .size(17.0)
                .padding([11, 14])
                .width(Length::Fill)
                .style(input_style(pal)),
            row![
                button(
                    row![
                        svg_icon(icons::REFRESH, 17.0, pal.text),
                        text(t(lang, "BtnUpdateManifest")).size(16.5),
                    ]
                    .spacing(8)
                    .align_y(Alignment::Center),
                )
                .padding([10, 18])
                .style(secondary_button_style(pal, 12.0))
                .on_press_maybe((!props.is_busy).then_some(Message::UpdateManifestNow)),
            ],
            text(format!(
                "{} {}   •   {} {}",
                t(lang, "ManifestChecked"),
                cfg.manifest_last_checked,
                t(lang, "ManifestUpdated"),
                cfg.manifest_last_updated
            ))
            .size(15.5)
            .color(pal.muted_text),
        ]
        .spacing(13),
    )
    .width(Length::Fill)
    .padding([24, 26])
    .style(card_style(pal, 18.0));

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
    .spacing(10)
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
            column![
                text(t(lang, "RcloneLabel")).size(17.5).color(pal.subtle_text),
                row![
                    text_input("rclone.exe", &cfg.rclone_path)
                        .on_input(Message::RclonePathChanged)
                        .size(17.5)
                        .padding([11, 14])
                        .width(Length::Fill)
                        .style(input_style(pal)),
                    button(
                        row![
                            svg_icon(icons::FOLDER, 16.0, pal.text),
                            text(t(lang, "BtnBrowseRclone")).size(16.0),
                        ]
                        .spacing(8)
                        .align_y(Alignment::Center),
                    )
                    .padding([11, 16])
                    .style(secondary_button_style(pal, 12.0))
                    .on_press(Message::BrowseRcloneExe),
                    button(text(t(lang, "BtnGetRclone")).size(16.0))
                        .padding([11, 16])
                        .style(secondary_button_style(pal, 12.0))
                        .on_press(Message::DownloadRclone),
                ]
                .spacing(10)
                .align_y(Alignment::Center),
            ]
            .spacing(8),
            container(
                row![
                    svg_icon(rclone_icon, 18.0, rclone_col),
                    text(rclone_status_str).size(15.5).color(rclone_col),
                ]
                .spacing(10)
                .align_y(Alignment::Center),
            )
            .width(Length::Fill)
            .padding([11, 14])
            .style(move |_| container::Style {
                background: Some(Background::Color(pal.control)),
                border: Border {
                    color: pal.border,
                    width: 1.0,
                    radius: 10.0.into(),
                },
                ..Default::default()
            }),
            row![
                text(t(lang, "CloudRemoteLabel"))
                    .size(17.5)
                    .color(pal.subtle_text),
                horizontal_space(),
                pick_list(remote_opts, remote_sel, Message::SetRcloneRemote)
                    .placeholder(remote_placeholder)
                    .width(pick_fmt_w)
                    .text_size(17.0)
                    .padding([11, 14])
                    .style(pick_style(pal))
                    .menu_style(pick_menu_style(pal)),
            ]
            .spacing(12)
            .align_y(Alignment::Center),
            column![
                text(t(lang, "CloudArgsLabel"))
                    .size(17.5)
                    .color(pal.subtle_text),
                text_input("--fast-list --ignore-checksum", &cfg.rclone_args)
                    .on_input(Message::RcloneArgsChanged)
                    .size(17.0)
                    .padding([11, 14])
                    .width(Length::Fill)
                    .style(input_style(pal)),
            ]
            .spacing(8),
            checkbox(t(lang, "ChkSyncCloudOnBackup"), cfg.sync_cloud_on_backup)
                .on_toggle(Message::ToggleSyncCloudOnBackup)
                .style(chk_style(pal))
                .size(22)
                .text_size(18.0),
            row![
                button(
                    row![
                        svg_icon(icons::BOLT, 18.0, pal.text),
                        text(t(lang, "BtnSyncCloudNow")).size(17.0),
                    ]
                    .spacing(8)
                    .align_y(Alignment::Center),
                )
                .padding([11, 22])
                .style(secondary_button_style(pal, 12.0))
                .on_press_maybe((!props.is_busy).then_some(Message::SyncCloudNow)),
            ],
        ]
        .spacing(14),
    )
    .width(Length::Fill)
    .padding([24, 26])
    .style(card_style(pal, 18.0));

    let sec5 = column![
        section_header_above(pal, lang, "SectionCloud", "InfoCloudTitle", "InfoCloudDesc"),
        sec5_box,
    ]
    .spacing(10)
    .width(Length::Fill);

    // 6. Roots
    let store_opts: Vec<String> = STORE_DISPLAY_OPTIONS.iter().map(|s| (*s).to_string()).collect();
    let mut roots_col = column![].spacing(12);

    for (idx, r) in cfg.roots.iter().enumerate() {
        let disp_store = display_store_name(&r.store).to_string();
        let path_disp = truncate_middle(&r.path, path_chars);
        let path_node = tooltip(
            text(path_disp).size(17.0).color(pal.text),
            container(text(&r.path).size(15.0).color(pal.text))
                .padding([8, 12])
                .style(card_style(pal, 10.0)),
            tooltip::Position::Top,
        );
        roots_col = roots_col.push(
            row![
                container(path_node).width(Length::Fill),
                pick_list(store_opts.clone(), Some(disp_store), move |st| {
                    Message::SetRootStore(idx, st)
                })
                .width(store_w)
                .text_size(16.5)
                .padding([10, 14])
                .style(pick_style(pal))
                .menu_style(pick_menu_style(pal)),
                neutral_remove_btn(pal, Message::RemoveRootFolder(idx)),
            ]
            .spacing(10)
            .align_y(Alignment::Center),
        );
    }
    roots_col = roots_col.push(plus_button(
        pal,
        t(lang, "BtnAddRoot"),
        16.5,
        [11, 18],
        Message::AddRootFolder,
    ));
    let sec6_box = container(roots_col)
        .width(Length::Fill)
        .padding([24, 26])
        .style(card_style(pal, 18.0));

    let sec6 = column![
        section_header_above(pal, lang, "SectionRoots", "InfoRootsTitle", "InfoRootsDesc"),
        sec6_box,
    ]
    .spacing(10)
    .width(Length::Fill);

    // 7. Exclusions
    let mut excl_col = column![text(t(lang, "ExclusionPaths")).size(17.5).color(pal.subtle_text)].spacing(12);

    if cfg.exclusion_paths.is_empty() {
        excl_col = excl_col.push(text(t(lang, "NoExclusions")).size(16.0).color(pal.muted_text));
    } else {
        for (idx, ex) in cfg.exclusion_paths.iter().enumerate() {
            excl_col = excl_col.push(
                row![
                    text(truncate_middle(ex, 44))
                        .size(16.5)
                        .color(pal.text)
                        .width(Length::Fill),
                    neutral_remove_btn(pal, Message::RemoveExclusionPath(idx)),
                ]
                .spacing(10)
                .align_y(Alignment::Center),
            );
        }
    }
    excl_col = excl_col.push(
        row![
            plus_button(
                pal,
                t(lang, "BtnAddExFolder"),
                16.0,
                [10, 16],
                Message::AddExclusionFolder
            ),
            plus_button(
                pal,
                t(lang, "BtnAddExFile"),
                16.0,
                [10, 16],
                Message::AddExclusionFile
            ),
            plus_button(
                pal,
                t(lang, "BtnAddExManual"),
                16.0,
                [10, 16],
                Message::OpenPrompt(PromptTarget::ExclusionPath)
            ),
        ]
        .spacing(10),
    );

    excl_col = excl_col.push(
        text(t(lang, "ExclusionRegistry"))
            .size(17.5)
            .color(pal.subtle_text),
    );
    if cfg.exclusion_registry.is_empty() {
        excl_col = excl_col.push(text(t(lang, "NoExclusions")).size(16.0).color(pal.muted_text));
    } else {
        for (idx, rk) in cfg.exclusion_registry.iter().enumerate() {
            excl_col = excl_col.push(
                row![
                    text(truncate_middle(rk, 44))
                        .size(16.5)
                        .color(pal.text)
                        .width(Length::Fill),
                    neutral_remove_btn(pal, Message::RemoveExclusionRegistry(idx)),
                ]
                .spacing(10)
                .align_y(Alignment::Center),
            );
        }
    }
    excl_col = excl_col.push(plus_button(
        pal,
        t(lang, "BtnAddExRegistry"),
        16.0,
        [10, 16],
        Message::OpenPrompt(PromptTarget::ExclusionRegistry),
    ));
    let sec7_box = container(excl_col)
        .width(Length::Fill)
        .padding([24, 26])
        .style(card_style(pal, 18.0));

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
    .spacing(10)
    .width(Length::Fill);

    // 8. Redirects
    let mut redir_col = column![checkbox(
        t(lang, "ReverseRedirects"),
        cfg.reverse_redirects_on_restore
    )
    .on_toggle(Message::ToggleReverseRedirects)
    .style(chk_style(pal))
    .size(22)
    .text_size(18.0)]
    .spacing(12);

    if cfg.redirects.is_empty() {
        redir_col = redir_col.push(text(t(lang, "NoRedirects")).size(16.0).color(pal.muted_text));
    } else {
        for (idx, rd) in cfg.redirects.iter().enumerate() {
            redir_col = redir_col.push(
                row![
                    text(format!("{} -> {}", rd.source, rd.target))
                        .size(16.5)
                        .color(pal.text)
                        .width(Length::Fill),
                    neutral_remove_btn(pal, Message::RemoveRedirect(idx)),
                ]
                .spacing(10)
                .align_y(Alignment::Center),
            );
        }
    }
    redir_col = redir_col.push(plus_button(
        pal,
        t(lang, "BtnAddRedirect"),
        16.5,
        [11, 18],
        Message::OpenAddRedirect,
    ));
    let sec8_box = container(redir_col)
        .width(Length::Fill)
        .padding([24, 26])
        .style(card_style(pal, 18.0));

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
    .spacing(10)
    .width(Length::Fill);

    if props.win_width >= 1520.0 {
        let left_col = column![sec1, sec2, sec3, sec4]
            .spacing(22)
            .width(Length::FillPortion(1));
        let right_col = column![sec5, sec6, sec7, sec8]
            .spacing(22)
            .width(Length::FillPortion(1));
        row![left_col, right_col]
            .spacing(22)
            .width(Length::Fill)
            .into()
    } else {
        column![sec1, sec2, sec3, sec4, sec5, sec6, sec7, sec8]
            .spacing(22)
            .width(Length::Fill)
            .into()
    }
}

fn build_appearance_tab<'a>(props: &SettingsViewProps<'a>) -> Element<'a, Message> {
    let pal = props.pal;
    let lang = props.lang;
    let cfg = props.cfg;
    let compact_col =
        props.win_width < 1120.0 || (props.win_width >= 1520.0 && props.win_width < 1760.0);
    let ctrl_w: u16 = if compact_col { 230 } else { 280 };
    let pick_txt: f32 = if compact_col { 15.5 } else { 17.5 };
    let pick_pad: [u16; 2] = if compact_col { [9, 12] } else { [11, 16] };
    let slider_w: u16 = if compact_col { 165 } else { 205 };
    let seg_txt: f32 = if compact_col { 14.5 } else { 16.5 };
    let seg_ico: f32 = if compact_col { 15.0 } else { 17.0 };
    let seg_pad: [u16; 2] = if compact_col { [8, 11] } else { [10, 16] };

    // 1. Visual Section Header ABOVE card
    let vis_header = text(t(lang, "AppearanceSectionVisual"))
        .size(22.0)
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
                        seg_ico,
                        if is_l { pal.text } else { pal.subtle_text }
                    ),
                    text(t(lang, "ModeLight")).size(seg_txt),
                ]
                .spacing(6)
                .align_y(Alignment::Center),
            )
            .padding(seg_pad)
            .style(segmented_btn_style(pal, is_l))
            .on_press(Message::SetThemeMode("light".to_string())),
            button(
                row![
                    svg_icon(
                        icons::MOON,
                        seg_ico,
                        if is_d { pal.text } else { pal.subtle_text }
                    ),
                    text(t(lang, "ModeDark")).size(seg_txt),
                ]
                .spacing(6)
                .align_y(Alignment::Center),
            )
            .padding(seg_pad)
            .style(segmented_btn_style(pal, is_d))
            .on_press(Message::SetThemeMode("dark".to_string())),
            button(
                row![
                    svg_icon(
                        icons::MONITOR,
                        seg_ico,
                        if is_s { pal.text } else { pal.subtle_text }
                    ),
                    text(t(lang, "ModeSystem")).size(seg_txt),
                ]
                .spacing(6)
                .align_y(Alignment::Center),
            )
            .padding(seg_pad)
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
            text(cur_name).size(pick_txt).color(pal.text),
            horizontal_space(),
            svg_icon(
                if dd_open {
                    icons::CHEVRON_UP
                } else {
                    icons::CHEVRON_DOWN
                },
                13.0,
                pal.subtle_text
            ),
        ]
        .spacing(10)
        .align_y(Alignment::Center),
    )
    .width(ctrl_w)
    .padding(pick_pad)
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
        button(text(t(lang, "BtnResetColor")).size(15.5))
            .padding([8, 14])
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
    .spacing(10)
    .align_y(Alignment::Center);

    let bg_ctrl = row![
        button(text(t(lang, "BtnResetColor")).size(15.5))
            .padding([8, 14])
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
    .spacing(10)
    .align_y(Alignment::Center);

    let txt_ctrl = row![
        button(text(t(lang, "BtnResetColor")).size(15.5))
            .padding([8, 14])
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
    .spacing(10)
    .align_y(Alignment::Center);

    // 1d. Contrast slider + numeric badge
    let contrast_ctrl = row![
        slider(0..=100, cfg.contrast.clamp(0, 100) as u8, Message::SetContrast)
            .style(sld_style(pal))
            .width(slider_w),
        container(text(cfg.contrast.to_string()).size(17.0).color(pal.text))
            .width(60)
            .padding([8, 10])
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
    .spacing(12)
    .align_y(Alignment::Center);

    // 1e. Animated BG: Color HEX pill + Toggle switch
    let anim_ctrl = row![
        color_hex_pill(
            pal,
            &cfg.constellation_color,
            ColorField::Constellation,
            cfg.enable_background_animation
        ),
        pill_toggle(pal, cfg.enable_background_animation, Message::ToggleBgAnim),
    ]
    .spacing(14)
    .align_y(Alignment::Center);

    let mut vis_rows = vec![
        appearance_row(pal, t(lang, "ModeLabel"), mode_seg.into(), true, compact_col),
        appearance_row(
            pal,
            t(lang, "ThemePresetLabel"),
            theme_pick.into(),
            !dd_open,
            compact_col,
        ),
    ];

    if dd_open {
        let mut dd_col = column![].spacing(3).width(Length::Fill);
        for p in THEME_PRESETS {
            let active = cfg.theme_preset == p.name;
            let row_btn = button(
                row![
                    theme_aa_badge(pal, p.background_hex, p.accent_hex),
                    text(p.name).size(16.5),
                    horizontal_space(),
                ]
                .spacing(12)
                .align_y(Alignment::Center),
            )
            .width(Length::Fill)
            .padding([10, 14])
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
                text(custom_lbl).size(16.5),
                horizontal_space(),
            ]
            .spacing(12)
            .align_y(Alignment::Center),
        )
        .width(Length::Fill)
        .padding([10, 14])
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
                .direction(vertical_scrollbar())
                .style(scroll_style(pal))
                .height(Length::Shrink),
        )
        .max_height(320.0)
        .width(Length::Fill)
        .padding(8)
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
        appearance_row(pal, t(lang, "AccentLabel"), accent_ctrl.into(), true, compact_col),
        appearance_row(pal, t(lang, "BackgroundLabel"), bg_ctrl.into(), true, compact_col),
        appearance_row(pal, t(lang, "TextColorLabel"), txt_ctrl.into(), true, compact_col),
        appearance_row(pal, t(lang, "ContrastLabel"), contrast_ctrl.into(), true, compact_col),
        appearance_row(pal, t(lang, "AnimatedBgLabel"), anim_ctrl.into(), false, compact_col),
    ]);

    let vis_card = container(column(vis_rows).spacing(0))
    .width(Length::Fill)
    .padding([8, 26])
    .style(card_style(pal, 18.0));

    let vis_section = column![vis_header, vis_card].spacing(10).width(Length::Fill);

    // 2. Wallpaper Section Header ABOVE card (with Choose / Remove buttons on right)
    let wp_btn_lbl = if cfg.wallpaper_path.trim().is_empty() {
        t(lang, "BtnChooseWallpaper")
    } else {
        t(lang, "BtnReplaceWallpaper")
    };
    let mut wp_btns = row![button(text(wp_btn_lbl).size(16.5))
        .padding([10, 18])
        .style(secondary_button_style(pal, 12.0))
        .on_press(Message::ChooseWallpaper),]
    .spacing(10)
    .align_y(Alignment::Center);

    if !cfg.wallpaper_path.trim().is_empty() {
        wp_btns = wp_btns.push(
            button(text(t(lang, "BtnRemoveWallpaper")).size(16.5))
                .padding([10, 18])
                .style(secondary_button_style(pal, 12.0))
                .on_press(Message::RemoveWallpaper),
        );
    }

    let wp_header = row![
        text(t(lang, "WallpaperTitle")).size(22.0).color(pal.text),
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
            .height(if compact_col { 164 } else { 196 })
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
        container(text(t(lang, "PreviewMainPlaceholder")).size(14.5).color(pal.text))
            .width(Length::Fill)
            .padding([8, 16])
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
        container(
            text(t(lang, "PreviewSettingsOverlayText"))
                .size(14.5)
                .color(pal.text),
        )
        .padding([10, 14])
        .style(card_style(pal, 12.0)),
    )
    .width(Length::Fill)
    .height(Length::Fill)
    .padding([0, 16])
    .center_x(Length::Fill)
    .center_y(Length::Fill);

    let previews_row = row![
        column![
            text(t(lang, "PreviewMainLabel"))
                .size(14.5)
                .color(pal.muted_text),
            build_preview_box(cfg.wallpaper_opacity, main_pill_inner.into()),
        ]
        .spacing(8)
        .width(Length::FillPortion(1)),
        column![
            text(t(lang, "PreviewSettingsLabel"))
                .size(14.5)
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
        .spacing(8)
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
    .width(ctrl_w)
    .text_size(pick_txt)
    .padding(pick_pad)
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
    .width(ctrl_w)
    .text_size(pick_txt)
    .padding(pick_pad)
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
    .width(ctrl_w)
    .text_size(pick_txt)
    .padding(pick_pad)
    .style(pick_style(pal))
    .menu_style(pick_menu_style(pal));

    let wp_op_ctrl = row![
        slider(
            0..=100,
            cfg.wallpaper_opacity.clamp(0, 100) as u8,
            Message::SetWallpaperOpacity
        )
        .style(sld_style(pal))
        .width(slider_w),
        text(format!("{}%", cfg.wallpaper_opacity))
            .size(16.0)
            .color(pal.muted_text)
            .width(54),
    ]
    .spacing(12)
    .align_y(Alignment::Center);

    let wp_set_op_ctrl = row![
        slider(
            0..=100,
            cfg.wallpaper_settings_opacity.clamp(0, 100) as u8,
            Message::SetWallpaperSettingsOpacity
        )
        .style(sld_style(pal))
        .width(slider_w),
        text(format!("{}%", cfg.wallpaper_settings_opacity))
            .size(16.0)
            .color(pal.muted_text)
            .width(54),
    ]
    .spacing(12)
    .align_y(Alignment::Center);

    let wp_blur_ctrl = row![
        slider(
            0..=30,
            cfg.wallpaper_blur.clamp(0, 30) as u8,
            Message::SetWallpaperBlur
        )
        .style(sld_style(pal))
        .width(slider_w),
        text(format!("{}px", cfg.wallpaper_blur))
            .size(16.0)
            .color(pal.muted_text)
            .width(54),
    ]
    .spacing(12)
    .align_y(Alignment::Center);

    let wp_fade_ctrl = pill_toggle(
        pal,
        cfg.wallpaper_smooth_fade,
        Message::ToggleWallpaperSmoothFade,
    );

    let wp_card = container(
        column![
            container(previews_row).padding(Padding {
                top: 14.0,
                right: 0.0,
                bottom: 12.0,
                left: 0.0,
            }),
            appearance_row(pal, t(lang, "WallpaperShowOnLabel"), show_pick.into(), true, compact_col),
            appearance_row(pal, t(lang, "WallpaperEffectLabel"), eff_pick.into(), true, compact_col),
            appearance_row(pal, t(lang, "WallpaperScalingLabel"), scale_pick.into(), true, compact_col),
            appearance_row(
                pal,
                t(lang, "WallpaperVisibilityLabel"),
                wp_op_ctrl.into(),
                true,
                compact_col,
            ),
            appearance_row(
                pal,
                t(lang, "WallpaperSettingsVisibilityLabel"),
                wp_set_op_ctrl.into(),
                true,
                compact_col,
            ),
            appearance_row(pal, t(lang, "WallpaperBlurLabel"), wp_blur_ctrl.into(), true, compact_col),
            appearance_row(
                pal,
                t(lang, "WallpaperSmoothFadeLabel"),
                wp_fade_ctrl,
                false,
                compact_col,
            ),
        ]
        .spacing(0),
    )
    .width(Length::Fill)
    .padding([10, 26])
    .style(card_style(pal, 18.0));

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
