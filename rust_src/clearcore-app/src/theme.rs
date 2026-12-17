use clearcore_core::models::{AppConfig, ThemePresetInfo};
use clearcore_win::known_folders::is_system_light_theme;
use iced::border::Radius;
use iced::overlay::menu;
use iced::widget::canvas::{self, Canvas, Frame, Geometry, LineCap, Path, Stroke};
use iced::widget::{button, checkbox, container, pick_list, scrollable, slider, text_input};
use iced::{mouse, Background, Border, Color, Element, Length, Point, Radians, Rectangle, Shadow, Theme, Vector};

pub const THEME_PRESETS: &[ThemePresetInfo] = &[
    ThemePresetInfo { name: "ClearCore Midnight", accent_hex: "#818CF8", background_hex: "#0F1117", text_hex: "#F1F5F9", is_light: false },
    ThemePresetInfo { name: "Ube Chiffon", accent_hex: "#B69CF0", background_hex: "#17141F", text_hex: "#F6F0F2", is_light: false },
    ThemePresetInfo { name: "Cyber Cyan", accent_hex: "#38BDF8", background_hex: "#0B1220", text_hex: "#F0F9FF", is_light: false },
    ThemePresetInfo { name: "Emerald Dark", accent_hex: "#34D399", background_hex: "#0C1514", text_hex: "#ECFDF5", is_light: false },
    ThemePresetInfo { name: "Rose Dusk", accent_hex: "#FB7185", background_hex: "#191217", text_hex: "#FFF1F2", is_light: false },
    ThemePresetInfo { name: "Clean Daylight", accent_hex: "#4F46E5", background_hex: "#F1F5F9", text_hex: "#0F172A", is_light: true },
    ThemePresetInfo { name: "Matcha", accent_hex: "#78B159", background_hex: "#0E140F", text_hex: "#ECFDF5", is_light: false },
    ThemePresetInfo { name: "Espresso Amore", accent_hex: "#C68B59", background_hex: "#140F0C", text_hex: "#FDF8F3", is_light: false },
    ThemePresetInfo { name: "Butterfly Pea", accent_hex: "#60A5FA", background_hex: "#0D1220", text_hex: "#EFF6FF", is_light: false },
    ThemePresetInfo { name: "Cherry", accent_hex: "#F43F5E", background_hex: "#180D11", text_hex: "#FFF1F2", is_light: false },
    ThemePresetInfo { name: "Earl Grey", accent_hex: "#94A3B8", background_hex: "#121417", text_hex: "#F1F5F9", is_light: false },
    ThemePresetInfo { name: "Neon Cyberpunk", accent_hex: "#FACC15", background_hex: "#111018", text_hex: "#FEFCE8", is_light: false },
    ThemePresetInfo { name: "Macaron", accent_hex: "#F472B6", background_hex: "#171016", text_hex: "#FDF2F8", is_light: false },
    ThemePresetInfo { name: "Trick or Treat", accent_hex: "#FB923C", background_hex: "#16100B", text_hex: "#FFF7ED", is_light: false },
    ThemePresetInfo { name: "Mint", accent_hex: "#2DD4BF", background_hex: "#0C1616", text_hex: "#F0FDFA", is_light: false },
    ThemePresetInfo { name: "Licorice", accent_hex: "#EF4444", background_hex: "#0B0B0D", text_hex: "#F8FAFC", is_light: false },
    ThemePresetInfo { name: "Blueberry", accent_hex: "#6366F1", background_hex: "#0D1021", text_hex: "#EEF2FF", is_light: false },
    ThemePresetInfo { name: "Tangerine Dreams", accent_hex: "#F97316", background_hex: "#18110B", text_hex: "#FFF7ED", is_light: false },
    ThemePresetInfo { name: "Honey", accent_hex: "#EAB308", background_hex: "#16130A", text_hex: "#FEFCE8", is_light: false },
    ThemePresetInfo { name: "Plum Praline", accent_hex: "#A855F7", background_hex: "#140E1A", text_hex: "#FAF5FF", is_light: false },
    ThemePresetInfo { name: "Lime", accent_hex: "#84CC16", background_hex: "#0F150A", text_hex: "#F7FEE7", is_light: false },
    ThemePresetInfo { name: "Oat", accent_hex: "#D6BFA6", background_hex: "#151310", text_hex: "#FAF7F2", is_light: false },
    ThemePresetInfo { name: "Cinnamon", accent_hex: "#D97706", background_hex: "#16100B", text_hex: "#FFFBEB", is_light: false },
    ThemePresetInfo { name: "Dragon Fruit", accent_hex: "#EC4899", background_hex: "#180D14", text_hex: "#FDF2F8", is_light: false },
    ThemePresetInfo { name: "Peach", accent_hex: "#FDA4AF", background_hex: "#181112", text_hex: "#FFF1F2", is_light: false },
    ThemePresetInfo { name: "Yuzu", accent_hex: "#FDE047", background_hex: "#15140A", text_hex: "#FEFCE8", is_light: false },
    ThemePresetInfo { name: "Cotton Candy", accent_hex: "#F9A8D4", background_hex: "#161119", text_hex: "#FDF2F8", is_light: false },
    ThemePresetInfo { name: "Piña Paraíso", accent_hex: "#FBBF24", background_hex: "#15130B", text_hex: "#FFFBEB", is_light: false },
];

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Rgb8 {
    pub r: u8,
    pub g: u8,
    pub b: u8,
}

impl Rgb8 {
    pub const fn new(r: u8, g: u8, b: u8) -> Self {
        Self { r, g, b }
    }

    pub fn to_color(self, alpha: u8) -> Color {
        Color::from_rgba8(self.r, self.g, self.b, f32::from(alpha) / 255.0)
    }
}

pub fn try_parse_hex_color(hex: &str) -> Option<Rgb8> {
    let h = hex.trim().trim_start_matches('#');
    if h.len() == 6 {
        if let (Ok(r), Ok(g), Ok(b)) = (
            u8::from_str_radix(&h[0..2], 16),
            u8::from_str_radix(&h[2..4], 16),
            u8::from_str_radix(&h[4..6], 16),
        ) {
            return Some(Rgb8::new(r, g, b));
        }
    }
    None
}

pub fn hsv_to_rgb(h: f32, s: f32, v: f32) -> Rgb8 {
    let hue = h.rem_euclid(360.0);
    let sat = s.clamp(0.0, 1.0);
    let val = v.clamp(0.0, 1.0);

    let c = val * sat;
    let x = c * (1.0 - ((hue / 60.0) % 2.0 - 1.0).abs());
    let m = val - c;

    let (r1, g1, b1) = if hue < 60.0 {
        (c, x, 0.0)
    } else if hue < 120.0 {
        (x, c, 0.0)
    } else if hue < 180.0 {
        (0.0, c, x)
    } else if hue < 240.0 {
        (0.0, x, c)
    } else if hue < 300.0 {
        (x, 0.0, c)
    } else {
        (c, 0.0, x)
    };

    Rgb8::new(
        ((r1 + m) * 255.0).round().clamp(0.0, 255.0) as u8,
        ((g1 + m) * 255.0).round().clamp(0.0, 255.0) as u8,
        ((b1 + m) * 255.0).round().clamp(0.0, 255.0) as u8,
    )
}

pub fn rgb_to_hsv(rgb: Rgb8) -> (f32, f32, f32) {
    let r = f32::from(rgb.r) / 255.0;
    let g = f32::from(rgb.g) / 255.0;
    let b = f32::from(rgb.b) / 255.0;

    let max = r.max(g).max(b);
    let min = r.min(g).min(b);
    let d = max - min;

    let h = if d < 1e-5 {
        0.0
    } else if (max - r).abs() < 1e-5 {
        60.0 * (((g - b) / d).rem_euclid(6.0))
    } else if (max - g).abs() < 1e-5 {
        60.0 * ((b - r) / d + 2.0)
    } else {
        60.0 * ((r - g) / d + 4.0)
    };

    let s = if max < 1e-5 { 0.0 } else { d / max };
    (h.rem_euclid(360.0), s, max)
}

pub fn parse_hex_color(hex: &str, fallback: Rgb8) -> Rgb8 {
    let h = hex.trim().trim_start_matches('#');
    if h.len() == 6 {
        if let (Ok(r), Ok(g), Ok(b)) = (
            u8::from_str_radix(&h[0..2], 16),
            u8::from_str_radix(&h[2..4], 16),
            u8::from_str_radix(&h[4..6], 16),
        ) {
            return Rgb8::new(r, g, b);
        }
    } else if h.len() == 8 {
        if let (Ok(r), Ok(g), Ok(b)) = (
            u8::from_str_radix(&h[2..4], 16),
            u8::from_str_radix(&h[4..6], 16),
            u8::from_str_radix(&h[6..8], 16),
        ) {
            return Rgb8::new(r, g, b);
        }
    }
    fallback
}

pub fn adjust_rgb(c: Rgb8, delta: i32) -> Rgb8 {
    let r = (i32::from(c.r) + delta).clamp(0, 255) as u8;
    let g = (i32::from(c.g) + delta).clamp(0, 255) as u8;
    let b = (i32::from(c.b) + delta).clamp(0, 255) as u8;
    Rgb8::new(r, g, b)
}

fn srgb_channel(v: u8) -> f64 {
    let s = f64::from(v) / 255.0;
    if s <= 0.03928 {
        s / 12.92
    } else {
        ((s + 0.055) / 1.055).powf(2.4)
    }
}

pub fn relative_luminance(c: Rgb8) -> f64 {
    0.2126 * srgb_channel(c.r) + 0.7152 * srgb_channel(c.g) + 0.0722 * srgb_channel(c.b)
}

pub fn contrast_ratio(a: Rgb8, b: Rgb8) -> f64 {
    let l1 = relative_luminance(a);
    let l2 = relative_luminance(b);
    let (hi, lo) = if l1 >= l2 { (l1, l2) } else { (l2, l1) };
    (hi + 0.05) / (lo + 0.05)
}

pub fn resolve_is_light(cfg: &AppConfig) -> bool {
    let mode = if cfg.theme_mode.is_empty() {
        cfg.theme.as_str()
    } else {
        cfg.theme_mode.as_str()
    };
    if mode.eq_ignore_ascii_case("light") {
        true
    } else if mode.eq_ignore_ascii_case("system") {
        is_system_light_theme()
    } else {
        false
    }
}

#[derive(Debug, Clone, Copy)]
pub struct ThemePalette {
    pub is_light: bool,

    pub bg: Color,
    pub surface: Color,
    pub modal: Color,
    pub sidebar: Color,
    pub control: Color,
    pub hover: Color,
    pub track: Color,
    pub border: Color,

    pub accent_rgb: Rgb8,
    pub accent: Color,
    pub accent_hover: Color,
    pub accent_light: Color,
    pub accent_soft: Color,
    pub accent_border: Color,
    pub accent_on_text: Color,

    pub text: Color,
    pub subtle_text: Color,
    pub muted_text: Color,

    pub danger: Color,
    pub danger_hover: Color,
    pub danger_soft: Color,
    pub danger_border: Color,
}

impl ThemePalette {
    pub fn build(cfg: &AppConfig) -> Self {
        let is_light = resolve_is_light(cfg);
        let def_acc = if is_light {
            Rgb8::new(79, 70, 229)
        } else {
            Rgb8::new(129, 140, 248)
        };
        let def_bg = if is_light {
            Rgb8::new(241, 245, 249)
        } else {
            Rgb8::new(15, 17, 23)
        };
        let def_txt = if is_light {
            Rgb8::new(15, 23, 42)
        } else {
            Rgb8::new(241, 245, 249)
        };

        let accent_rgb = parse_hex_color(&cfg.accent_color, def_acc);
        let bg_rgb = parse_hex_color(&cfg.background_color, def_bg);
        let txt_rgb = parse_hex_color(&cfg.text_color, def_txt);

        let c_factor = 0.6 + (f64::from(cfg.contrast.clamp(0, 100)) / 100.0) * 1.0;
        let near_white = relative_luminance(bg_rgb) > 0.85;

        let surf_delta =
            ((if near_white { -6.0 } else if is_light { 14.0 } else { 12.0 }) * c_factor).round() as i32;
        let modal_delta =
            ((if near_white { -3.0 } else if is_light { 12.0 } else { 10.0 }) * c_factor).round() as i32;
        let ctrl_delta =
            ((if near_white { -11.0 } else if is_light { 10.0 } else { 14.0 }) * c_factor).round() as i32;
        let hover_delta =
            ((if near_white { -20.0 } else if is_light { -12.0 } else { 24.0 }) * c_factor).round() as i32;
        let brd_delta = ((if is_light { -30.0 } else { 32.0 }) * c_factor).round() as i32;
        let track_delta = ((if is_light { -24.0 } else { 28.0 }) * c_factor).round() as i32;
        let side_delta = if near_white {
            -10
        } else if is_light {
            -6
        } else {
            6
        };

        let surf_base = adjust_rgb(bg_rgb, surf_delta);
        let modal_base = adjust_rgb(bg_rgb, modal_delta);
        let side_base = adjust_rgb(bg_rgb, side_delta);
        let brd_base = adjust_rgb(bg_rgb, brd_delta);

        let acc_hover_base = adjust_rgb(accent_rgb, if is_light { -18 } else { 22 });
        let acc_light_base = adjust_rgb(accent_rgb, if is_light { -30 } else { 42 });

        let c_txt = contrast_ratio(txt_rgb, accent_rgb);
        let c_bg = contrast_ratio(bg_rgb, accent_rgb);
        let accent_on_rgb = if relative_luminance(accent_rgb) > 0.55 {
            Rgb8::new(15, 23, 42)
        } else if c_txt.max(c_bg) >= 3.0 {
            if c_txt >= c_bg { txt_rgb } else { bg_rgb }
        } else if relative_luminance(accent_rgb) > 0.35 {
            Rgb8::new(15, 23, 42)
        } else {
            Rgb8::new(255, 255, 255)
        };

        let danger_rgb = Rgb8::new(239, 68, 68);

        Self {
            is_light,

            bg: bg_rgb.to_color(255),
            surface: surf_base.to_color(255),
            modal: modal_base.to_color(255),
            sidebar: side_base.to_color(255),
            control: adjust_rgb(bg_rgb, ctrl_delta).to_color(255),
            hover: adjust_rgb(bg_rgb, hover_delta).to_color(255),
            track: adjust_rgb(bg_rgb, track_delta).to_color(255),
            border: brd_base.to_color(255),

            accent_rgb,
            accent: accent_rgb.to_color(255),
            accent_hover: acc_hover_base.to_color(255),
            accent_light: acc_light_base.to_color(255),
            accent_soft: accent_rgb.to_color(if is_light { 40 } else { 52 }),
            accent_border: accent_rgb.to_color(165),
            accent_on_text: accent_on_rgb.to_color(255),

            text: txt_rgb.to_color(255),
            subtle_text: txt_rgb.to_color(205),
            muted_text: txt_rgb.to_color(150),

            danger: danger_rgb.to_color(255),
            danger_hover: Rgb8::new(220, 38, 38).to_color(255),
            danger_soft: danger_rgb.to_color(if is_light { 36 } else { 48 }),
            danger_border: danger_rgb.to_color(145),
        }
    }
}

pub fn card_style(pal: ThemePalette, radius: f32) -> impl Fn(&Theme) -> container::Style {
    move |_| container::Style {
        background: Some(Background::Color(pal.surface)),
        text_color: Some(pal.text),
        border: Border {
            color: pal.border,
            width: 1.0,
            radius: Radius::from(radius),
        },
        shadow: Shadow {
            color: Color::from_rgba8(0, 0, 0, if pal.is_light { 0.08 } else { 0.28 }),
            offset: Vector::new(0.0, 4.0),
            blur_radius: 16.0,
        },
    }
}

pub fn modal_style(pal: ThemePalette) -> impl Fn(&Theme) -> container::Style {
    move |_| container::Style {
        background: Some(Background::Color(pal.modal)),
        text_color: Some(pal.text),
        border: Border {
            color: pal.border,
            width: 1.2,
            radius: Radius::from(20.0),
        },
        shadow: Shadow {
            color: Color::from_rgba8(0, 0, 0, 0.55),
            offset: Vector::new(0.0, 12.0),
            blur_radius: 32.0,
        },
    }
}

pub fn sidebar_style(pal: ThemePalette) -> impl Fn(&Theme) -> container::Style {
    move |_| container::Style {
        background: Some(Background::Color(pal.sidebar)),
        text_color: Some(pal.text),
        border: Border {
            color: pal.border,
            width: 1.0,
            radius: Radius::from(16.0),
        },
        shadow: Shadow::default(),
    }
}

pub fn primary_button_style(
    pal: ThemePalette,
    radius: f32,
) -> impl Fn(&Theme, button::Status) -> button::Style {
    move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        let bg = if hovered { pal.accent_hover } else { pal.accent };
        button::Style {
            background: Some(Background::Color(bg)),
            text_color: pal.accent_on_text,
            border: Border {
                color: if hovered { pal.accent_light } else { pal.accent_border },
                width: if hovered { 1.8 } else { 1.0 },
                radius: Radius::from(radius),
            },
            shadow: Shadow::default(),
        }
    }
}

pub fn secondary_button_style(
    pal: ThemePalette,
    radius: f32,
) -> impl Fn(&Theme, button::Status) -> button::Style {
    move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        let bg = if hovered { pal.hover } else { pal.control };
        button::Style {
            background: Some(Background::Color(bg)),
            text_color: pal.text,
            border: Border {
                color: if hovered { pal.accent } else { pal.border },
                width: if hovered { 1.8 } else { 1.0 },
                radius: Radius::from(radius),
            },
            shadow: Shadow::default(),
        }
    }
}

pub fn pill_button_style(
    pal: ThemePalette,
    active: bool,
) -> impl Fn(&Theme, button::Status) -> button::Style {
    move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        let (bg, fg, brd, bw) = if active {
            let b = if hovered { pal.accent_hover } else { pal.accent };
            let c = if hovered { pal.accent_light } else { pal.accent_border };
            (b, pal.accent_on_text, c, if hovered { 2.0 } else { 1.0 })
        } else {
            let b = if hovered { pal.hover } else { pal.control };
            let c = if hovered { pal.accent } else { pal.border };
            (b, pal.subtle_text, c, if hovered { 1.8 } else { 1.0 })
        };
        button::Style {
            background: Some(Background::Color(bg)),
            text_color: fg,
            border: Border {
                color: brd,
                width: bw,
                radius: Radius::from(32.0),
            },
            shadow: Shadow {
                color: Color::from_rgba8(0, 0, 0, 0.32),
                offset: Vector::new(0.0, 4.0),
                blur_radius: 12.0,
            },
        }
    }
}

pub fn input_style(pal: ThemePalette) -> impl Fn(&Theme, text_input::Status) -> text_input::Style {
    move |_, status| {
        let (brd, bw) = match status {
            text_input::Status::Focused => (pal.accent, 1.8),
            text_input::Status::Hovered => (pal.accent, 1.5),
            _ => (pal.border, 1.0),
        };
        text_input::Style {
            background: Background::Color(pal.control),
            border: Border {
                color: brd,
                width: bw,
                radius: Radius::from(12.0),
            },
            icon: pal.muted_text,
            placeholder: pal.muted_text,
            value: pal.text,
            selection: pal.accent_soft,
        }
    }
}

pub fn pick_style(pal: ThemePalette) -> impl Fn(&Theme, pick_list::Status) -> pick_list::Style {
    move |_, status| {
        let (brd, bw) = match status {
            pick_list::Status::Opened => (pal.accent, 1.8),
            pick_list::Status::Hovered => (pal.accent, 1.5),
            _ => (pal.border, 1.0),
        };
        pick_list::Style {
            text_color: pal.text,
            placeholder_color: pal.muted_text,
            handle_color: pal.subtle_text,
            background: Background::Color(pal.control),
            border: Border {
                color: brd,
                width: bw,
                radius: Radius::from(12.0),
            },
        }
    }
}

pub fn sidebar_nav_style(
    pal: ThemePalette,
    active: bool,
) -> impl Fn(&Theme, button::Status) -> button::Style {
    move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        let bg = if active {
            pal.accent_soft
        } else if hovered {
            pal.hover
        } else {
            Color::TRANSPARENT
        };
        let (brd, bw) = if active {
            (pal.accent_border, if hovered { 1.8 } else { 1.0 })
        } else if hovered {
            (pal.accent, 1.6)
        } else {
            (Color::TRANSPARENT, 1.0)
        };
        button::Style {
            background: Some(Background::Color(bg)),
            text_color: if active || hovered { pal.text } else { pal.muted_text },
            border: Border {
                color: brd,
                width: bw,
                radius: Radius::from(14.0),
            },
            shadow: Shadow::default(),
        }
    }
}

pub fn segmented_btn_style(
    pal: ThemePalette,
    active: bool,
) -> impl Fn(&Theme, button::Status) -> button::Style {
    move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        let bg = if active {
            pal.accent_soft
        } else if hovered {
            pal.hover
        } else {
            Color::TRANSPARENT
        };
        let (brd, bw) = if active {
            (pal.accent_border, if hovered { 1.8 } else { 1.0 })
        } else if hovered {
            (pal.accent, 1.6)
        } else {
            (Color::TRANSPARENT, 1.0)
        };
        button::Style {
            background: Some(Background::Color(bg)),
            text_color: if active || hovered { pal.text } else { pal.subtle_text },
            border: Border {
                color: brd,
                width: bw,
                radius: Radius::from(10.0),
            },
            shadow: Shadow::default(),
        }
    }
}

pub fn dark_fab_style(pal: ThemePalette) -> impl Fn(&Theme, button::Status) -> button::Style {
    move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        let bg = if hovered { pal.hover } else { pal.surface };
        let (brd, bw) = if hovered {
            (pal.accent, 2.0)
        } else {
            (pal.border, 1.0)
        };
        button::Style {
            background: Some(Background::Color(bg)),
            text_color: pal.text,
            border: Border {
                color: brd,
                width: bw,
                radius: Radius::from(32.0),
            },
            shadow: Shadow {
                color: Color::from_rgba8(0, 0, 0, 0.32),
                offset: Vector::new(0.0, 4.0),
                blur_radius: 12.0,
            },
        }
    }
}

pub fn win_chrome_btn_style(
    pal: ThemePalette,
    is_close: bool,
) -> impl Fn(&Theme, button::Status) -> button::Style {
    move |_, status| {
        let hovered = matches!(status, button::Status::Hovered | button::Status::Pressed);
        let (bg, fg, brd, bw) = if hovered && is_close {
            (pal.danger_hover, Color::WHITE, pal.danger, 1.4)
        } else if hovered {
            (pal.hover, pal.text, pal.accent_border, 1.4)
        } else {
            (Color::TRANSPARENT, pal.subtle_text, Color::TRANSPARENT, 0.0)
        };
        button::Style {
            background: Some(Background::Color(bg)),
            text_color: fg,
            border: Border {
                color: brd,
                width: bw,
                radius: Radius::from(15.0),
            },
            shadow: Shadow::default(),
        }
    }
}

pub fn pick_menu_style(pal: ThemePalette) -> impl Fn(&Theme) -> menu::Style {
    move |_| menu::Style {
        background: Background::Color(pal.modal),
        border: Border {
            color: pal.border,
            width: 1.0,
            radius: Radius::from(14.0),
        },
        text_color: pal.text,
        selected_text_color: pal.accent_on_text,
        selected_background: Background::Color(pal.accent),
    }
}

pub fn scroll_style(
    pal: ThemePalette,
) -> impl Fn(&Theme, scrollable::Status) -> scrollable::Style {
    move |_, status| {
        let hovered = matches!(
            status,
            scrollable::Status::Hovered { .. } | scrollable::Status::Dragged { .. }
        );
        let scroller_col = if hovered {
            pal.accent_light
        } else {
            Color {
                a: 0.50,
                ..pal.muted_text
            }
        };
        let rail = scrollable::Rail {
            background: Some(Background::Color(Color::TRANSPARENT)),
            border: Border::default(),
            scroller: scrollable::Scroller {
                color: scroller_col,
                border: Border {
                    color: Color::TRANSPARENT,
                    width: 0.0,
                    radius: Radius::from(5.0),
                },
            },
        };
        scrollable::Style {
            container: container::Style::default(),
            vertical_rail: rail,
            horizontal_rail: rail,
            gap: None,
        }
    }
}

pub fn vertical_scrollbar() -> scrollable::Direction {
    scrollable::Direction::Vertical(
        scrollable::Scrollbar::new()
            .width(10)
            .scroller_width(10)
            .spacing(12),
    )
}

pub fn chk_style(pal: ThemePalette) -> impl Fn(&Theme, checkbox::Status) -> checkbox::Style {
    move |_, status| {
        let checked = matches!(
            status,
            checkbox::Status::Active { is_checked: true }
                | checkbox::Status::Hovered { is_checked: true }
                | checkbox::Status::Disabled { is_checked: true }
        );
        checkbox::Style {
            background: Background::Color(if checked { pal.accent } else { pal.control }),
            icon_color: pal.accent_on_text,
            border: Border {
                color: if checked { pal.accent_border } else { pal.border },
                width: 1.2,
                radius: Radius::from(6.0),
            },
            text_color: Some(pal.text),
        }
    }
}

pub fn sld_style(pal: ThemePalette) -> impl Fn(&Theme, slider::Status) -> slider::Style {
    move |_, _| slider::Style {
        rail: slider::Rail {
            backgrounds: (Background::Color(pal.accent), Background::Color(pal.track)),
            width: 5.0,
            border: Border {
                radius: Radius::from(3.0),
                ..Default::default()
            },
        },
        handle: slider::Handle {
            shape: slider::HandleShape::Circle { radius: 8.0 },
            background: Background::Color(pal.accent_light),
            border_width: 1.5,
            border_color: pal.accent_border,
        },
    }
}

struct SpinnerRing {
    phase: f32,
    track: Color,
    accent: Color,
    stroke_width: f32,
}

impl<M> canvas::Program<M> for SpinnerRing {
    type State = ();

    fn draw(
        &self,
        _state: &Self::State,
        renderer: &iced::Renderer,
        _theme: &Theme,
        bounds: Rectangle,
        _cursor: mouse::Cursor,
    ) -> Vec<Geometry> {
        let mut frame = Frame::new(renderer, bounds.size());
        let center = Point::new(bounds.width * 0.5, bounds.height * 0.5);
        let radius = (bounds.width.min(bounds.height) * 0.5 - self.stroke_width).max(2.0);

        frame.stroke(
            &Path::circle(center, radius),
            Stroke::default()
                .with_color(self.track)
                .with_width(self.stroke_width),
        );

        let arc_path = Path::new(|b| {
            b.arc(canvas::path::Arc {
                center,
                radius,
                start_angle: Radians(self.phase),
                end_angle: Radians(self.phase + 2.0),
            });
        });

        frame.stroke(
            &arc_path,
            Stroke::default()
                .with_color(self.accent)
                .with_width(self.stroke_width)
                .with_line_cap(LineCap::Round),
        );

        vec![frame.into_geometry()]
    }
}

/// Renders a theme-colored animated spinning ring using `canvas` (works on both `wgpu` and `tiny-skia`).
pub fn spinner_ring<'a, M: 'a>(
    phase: f32,
    pal: ThemePalette,
    size: f32,
    stroke_width: f32,
) -> Element<'a, M> {
    Canvas::new(SpinnerRing {
        phase,
        track: pal.track,
        accent: pal.accent,
        stroke_width,
    })
    .width(Length::Fixed(size))
    .height(Length::Fixed(size))
    .into()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn all_28_presets_parse_and_contrast_works() {
        assert_eq!(THEME_PRESETS.len(), 28);
        for p in THEME_PRESETS {
            let cfg = AppConfig {
                theme_mode: if p.is_light { "light" } else { "dark" }.to_string(),
                theme_preset: p.name.to_string(),
                accent_color: p.accent_hex.to_string(),
                background_color: p.background_hex.to_string(),
                text_color: p.text_hex.to_string(),
                ..Default::default()
            };
            let pal = ThemePalette::build(&cfg);
            assert_eq!(pal.is_light, p.is_light);
            assert!((pal.surface.a - 1.0).abs() < 0.001);
        }

        // Bright yellow accent must yield dark checkmark/text
        let bright = AppConfig {
            accent_color: "#FDE047".to_string(),
            ..Default::default()
        };
        let pal_b = ThemePalette::build(&bright);
        assert!(pal_b.accent_on_text.r < 0.2);
    }

    #[test]
    fn hsv_rgb_roundtrip_works() {
        let samples = [
            Rgb8::new(255, 0, 0),
            Rgb8::new(0, 255, 0),
            Rgb8::new(0, 0, 255),
            Rgb8::new(255, 255, 255),
            Rgb8::new(0, 0, 0),
            Rgb8::new(129, 140, 248), // #818CF8
        ];
        for c in samples {
            let (h, s, v) = rgb_to_hsv(c);
            let back = hsv_to_rgb(h, s, v);
            assert!(
                (i32::from(c.r) - i32::from(back.r)).abs() <= 1
                    && (i32::from(c.g) - i32::from(back.g)).abs() <= 1
                    && (i32::from(c.b) - i32::from(back.b)).abs() <= 1,
                "roundtrip mismatch for {c:?} -> ({h}, {s}, {v}) -> {back:?}"
            );
        }
        assert_eq!(try_parse_hex_color("#818CF8"), Some(Rgb8::new(129, 140, 248)));
        assert_eq!(try_parse_hex_color("#818C"), None);
    }
}
