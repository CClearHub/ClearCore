use std::borrow::Cow;
use std::path::Path;
use std::time::Instant;

use iced::mouse;
use iced::widget::image::Handle;
use iced::widget::shader::{wgpu, Primitive, Program, Storage, Viewport};
use iced::Rectangle;
use image::{DynamicImage, GenericImageView, RgbaImage};

use crate::theme::Rgb8;

const SILK_SHADER_WGSL: &str = r#"
struct Uniforms {
    time: f32,
    aspect: f32,
    mouse_x: f32,
    mouse_y: f32,
    mouse_strength: f32,
    is_light: f32,
    is_srgb: f32,
    accent_r: f32,
    accent_g: f32,
    accent_b: f32,
    bounds_x: f32,
    bounds_y: f32,
    bounds_w: f32,
    bounds_h: f32,
    _pad0: f32,
    _pad1: f32,
};

@group(0) @binding(0)
var<uniform> u: Uniforms;

struct VsOut {
    @builtin(position) pos: vec4<f32>,
};

@vertex
fn vs_main(@builtin(vertex_index) idx: u32) -> VsOut {
    var verts = array<vec2<f32>, 3>(
        vec2<f32>(-1.0, -1.0),
        vec2<f32>(3.0, -1.0),
        vec2<f32>(-1.0, 3.0)
    );
    var out: VsOut;
    out.pos = vec4<f32>(verts[idx], 0.0, 1.0);
    return out;
}

fn hash21(ix: i32, iy: i32) -> f32 {
    var h: u32 = bitcast<u32>(ix) * 374761393u + bitcast<u32>(iy) * 668265263u;
    h = (h ^ (h >> 13u)) * 1274126177u;
    h = h ^ (h >> 16u);
    return f32(h >> 8u) * (1.0 / 16777216.0);
}

fn noise2(px: f32, py: f32) -> f32 {
    let fx_fl = floor(px);
    let fy_fl = floor(py);
    let ix = i32(fx_fl);
    let iy = i32(fy_fl);
    let fx = px - fx_fl;
    let fy = py - fy_fl;
    let ux = fx * fx * (3.0 - 2.0 * fx);
    let uy = fy * fy * (3.0 - 2.0 * fy);
    let a = hash21(ix, iy);
    let b = hash21(ix + 1, iy);
    let c = hash21(ix, iy + 1);
    let d = hash21(ix + 1, iy + 1);
    return mix(mix(a, b, ux), mix(c, d, ux), uy);
}

fn fbm(px_in: f32, py_in: f32) -> f32 {
    var px = px_in;
    var py = py_in;
    var value = 0.0;
    var amp = 0.5;
    for (var i = 0; i < 4; i = i + 1) {
        value += amp * noise2(px, py);
        let nx = px * 1.616 + py * 1.212 + 17.1;
        let ny = -px * 1.212 + py * 1.616 + 31.7;
        px = nx;
        py = ny;
        amp *= 0.5;
    }
    return value;
}

fn hex_edge(px_in: f32, py_in: f32) -> f32 {
    let px = px_in * 1.65;
    let py = py_in * 1.65;
    let rx = 1.0;
    let ry = 1.7320508;
    let hx = 0.5;
    let hy = 0.8660254;
    let ax = (px - floor(px / rx) * rx) - hx;
    let ay = (py - floor(py / ry) * ry) - hy;
    let bx = ((px - hx) - floor((px - hx) / rx) * rx) - hx;
    let by = ((py - hy) - floor((py - hy) / ry) * ry) - hy;
    var gvx = bx;
    var gvy = by;
    if (ax * ax + ay * ay < bx * bx + by * by) {
        gvx = ax;
        gvy = ay;
    }
    let abs_x = abs(gvx);
    let abs_y = abs(gvy);
    let dot_abs = abs_x * 0.5 + abs_y * 0.8660254;
    let edge = max(abs_x, dot_abs);
    return smoothstep(0.42, 0.5, edge);
}

fn srgb_to_linear_ch(c: f32) -> f32 {
    if (c <= 0.04045) {
        return c / 12.92;
    }
    return pow((c + 0.055) / 1.055, 2.4);
}

@fragment
fn fs_main(in: VsOut) -> @location(0) vec4<f32> {
    let uvx = clamp((in.pos.x - u.bounds_x) / max(u.bounds_w, 1.0), 0.0, 1.0);
    let uvy = clamp((in.pos.y - u.bounds_y) / max(u.bounds_h, 1.0), 0.0, 1.0);

    let px = (uvx - 0.5) * u.aspect;
    let py = (1.0 - uvy) - 0.5;

    let m_norm_x = (u.mouse_x - 0.5) * u.aspect;
    let m_norm_y = 0.5 - u.mouse_y;

    let dx = px - m_norm_x;
    let dy = py - m_norm_y;
    let d2 = dx * dx + dy * dy;
    let lens = exp(-d2 * 3.8) * u.mouse_strength;

    let wx = px - dx * lens * 0.32;
    let wy = py - dy * lens * 0.32;

    let t = u.time * 0.30;
    let qx = fbm(wx * 1.6 + t * 0.45, wy * 1.6 - t * 0.30);
    let qy = fbm(wx * 1.6 - t * 0.35 + 5.2, wy * 1.6 + t * 0.50 + 1.3);

    let rx_in = wx * 1.9 + 1.5 * qx;
    let ry_in = wy * 1.9 + 1.5 * qy;
    let rx = fbm(rx_in + 1.7 + t * 0.22, ry_in + 9.2 + t * 0.22);
    let ry = fbm(rx_in + 8.3 - t * 0.18, ry_in + 2.8 - t * 0.18);

    let flow = fbm(wx * 1.45 + 1.35 * rx, wy * 1.45 + 1.35 * ry);
    let silk = smoothstep(0.18, 0.86, flow);

    let wave_a = sin((wx * 2.4 + wy * 1.6) + rx * 4.8 + t * 1.3);
    let wave_b = cos((wy * 2.7 - wx * 1.4) + qy * 4.2 - t * 1.1);

    let b_a = max(0.0, 1.0 - abs(wave_a));
    let b_a2 = b_a * b_a;
    let ridge_a = b_a2 * b_a2 * b_a2;
    let b_b = max(0.0, 1.0 - abs(wave_b));
    let b_b2 = b_b * b_b;
    let ridge_b = b_b2 * b_b2 * b_b2 * b_b;
    let caustics = min(1.0, ridge_a * 0.65 + ridge_b * 0.55);

    let hex = hex_edge(wx + rx * 0.25, wy + ry * 0.25);
    let crystal = hex * (0.14 + 0.55 * caustics);

    let v_dist = sqrt((px * 0.85) * (px * 0.85) + py * py);
    let vignette = 1.0 - smoothstep(0.25, 1.15, v_dist);

    let lum = (0.022 + silk * 0.105 + caustics * 0.24 + crystal * 0.09 + lens * (0.12 + caustics * 0.16))
        * mix(0.48, 1.0, vignette);
    let k = clamp(lum, 0.0, 0.56);

    let acc = vec3<f32>(u.accent_r, u.accent_g, u.accent_b);
    var rgb: vec3<f32>;
    if (u.is_light > 0.5) {
        let base_col = vec3<f32>(242.0 / 255.0, 244.0 / 255.0, 248.0 / 255.0);
        let hi_col = mix(vec3<f32>(196.0 / 255.0, 204.0 / 255.0, 216.0 / 255.0), acc, 0.18);
        let lk = min(0.65, k * 1.1);
        rgb = mix(base_col, hi_col, lk);
    } else {
        let base_col = vec3<f32>(5.0 / 255.0, 6.0 / 255.0, 8.0 / 255.0);
        let hi_col = mix(vec3<f32>(235.0 / 255.0, 240.0 / 255.0, 247.0 / 255.0), acc, 0.25);
        rgb = mix(base_col, hi_col, k);
    }

    if (u.is_srgb > 0.5) {
        rgb = vec3<f32>(
            srgb_to_linear_ch(rgb.x),
            srgb_to_linear_ch(rgb.y),
            srgb_to_linear_ch(rgb.z)
        );
    }
    return vec4<f32>(rgb, 1.0);
}
"#;

pub struct SilkBackgroundState {
    start: Instant,
    target_mx: f32,
    target_my: f32,
    mx: f32,
    my: f32,
    mouse_active: bool,
    mouse_strength: f32,
}

impl SilkBackgroundState {
    pub fn new() -> Self {
        Self {
            start: Instant::now(),
            target_mx: 0.5,
            target_my: 0.5,
            mx: 0.5,
            my: 0.5,
            mouse_active: false,
            mouse_strength: 0.0,
        }
    }

    pub fn set_mouse_norm(&mut self, pos: Option<(f32, f32)>) {
        match pos {
            Some((nx, ny)) => {
                self.target_mx = nx.clamp(0.0, 1.0);
                self.target_my = ny.clamp(0.0, 1.0);
                self.mouse_active = true;
            }
            None => self.mouse_active = false,
        }
    }

    pub fn tick(&mut self) {
        if self.mouse_active {
            self.mx += (self.target_mx - self.mx) * 0.09;
            self.my += (self.target_my - self.my) * 0.09;
            self.mouse_strength += (1.0 - self.mouse_strength) * 0.10;
        } else {
            self.mouse_strength += (0.0 - self.mouse_strength) * 0.06;
        }
    }

    pub fn elapsed_secs(&self) -> f32 {
        (self.start.elapsed().as_secs_f32()) % 1000.0
    }

    pub fn mx_val(&self) -> f32 {
        self.mx
    }

    pub fn my_val(&self) -> f32 {
        self.my
    }

    pub fn strength_val(&self) -> f32 {
        self.mouse_strength
    }
}

#[derive(Debug, Clone, Copy)]
pub struct SilkShaderProgram {
    pub time: f32,
    pub mouse_x: f32,
    pub mouse_y: f32,
    pub mouse_strength: f32,
    pub is_light: bool,
    pub accent: Rgb8,
}

#[derive(Debug)]
pub struct SilkPrimitive {
    time: f32,
    mouse_x: f32,
    mouse_y: f32,
    mouse_strength: f32,
    is_light: bool,
    accent: Rgb8,
}

struct SilkGpuPipeline {
    format: wgpu::TextureFormat,
    pipeline: wgpu::RenderPipeline,
    uniform_buffer: wgpu::Buffer,
    bind_group: wgpu::BindGroup,
}

impl SilkGpuPipeline {
    fn new(device: &wgpu::Device, format: wgpu::TextureFormat) -> Self {
        let shader = device.create_shader_module(wgpu::ShaderModuleDescriptor {
            label: Some("clearcore.silk.shader"),
            source: wgpu::ShaderSource::Wgsl(Cow::Borrowed(SILK_SHADER_WGSL)),
        });

        let bind_group_layout = device.create_bind_group_layout(&wgpu::BindGroupLayoutDescriptor {
            label: Some("clearcore.silk.bgl"),
            entries: &[wgpu::BindGroupLayoutEntry {
                binding: 0,
                visibility: wgpu::ShaderStages::FRAGMENT,
                ty: wgpu::BindingType::Buffer {
                    ty: wgpu::BufferBindingType::Uniform,
                    has_dynamic_offset: false,
                    min_binding_size: None,
                },
                count: None,
            }],
        });

        let pipeline_layout = device.create_pipeline_layout(&wgpu::PipelineLayoutDescriptor {
            label: Some("clearcore.silk.layout"),
            bind_group_layouts: &[&bind_group_layout],
            push_constant_ranges: &[],
        });

        let pipeline = device.create_render_pipeline(&wgpu::RenderPipelineDescriptor {
            label: Some("clearcore.silk.pipeline"),
            layout: Some(&pipeline_layout),
            vertex: wgpu::VertexState {
                module: &shader,
                entry_point: "vs_main",
                buffers: &[],
            },
            fragment: Some(wgpu::FragmentState {
                module: &shader,
                entry_point: "fs_main",
                targets: &[Some(wgpu::ColorTargetState {
                    format,
                    blend: None,
                    write_mask: wgpu::ColorWrites::ALL,
                })],
            }),
            primitive: wgpu::PrimitiveState {
                topology: wgpu::PrimitiveTopology::TriangleList,
                ..wgpu::PrimitiveState::default()
            },
            depth_stencil: None,
            multisample: wgpu::MultisampleState::default(),
            multiview: None,
        });

        let uniform_buffer = device.create_buffer(&wgpu::BufferDescriptor {
            label: Some("clearcore.silk.uniforms"),
            size: 64,
            usage: wgpu::BufferUsages::UNIFORM | wgpu::BufferUsages::COPY_DST,
            mapped_at_creation: false,
        });

        let bind_group = device.create_bind_group(&wgpu::BindGroupDescriptor {
            label: Some("clearcore.silk.bg"),
            layout: &bind_group_layout,
            entries: &[wgpu::BindGroupEntry {
                binding: 0,
                resource: uniform_buffer.as_entire_binding(),
            }],
        });

        Self {
            format,
            pipeline,
            uniform_buffer,
            bind_group,
        }
    }
}

fn write_f32(dst: &mut [u8], slot: usize, val: f32) {
    let off = slot * 4;
    if let Some(slice) = dst.get_mut(off..off + 4) {
        slice.copy_from_slice(&val.to_ne_bytes());
    }
}

impl Primitive for SilkPrimitive {
    fn prepare(
        &self,
        device: &wgpu::Device,
        queue: &wgpu::Queue,
        format: wgpu::TextureFormat,
        storage: &mut Storage,
        bounds: &Rectangle,
        viewport: &Viewport,
    ) {
        let needs_rebuild = match storage.get::<SilkGpuPipeline>() {
            Some(existing) => existing.format != format,
            None => true,
        };
        if needs_rebuild {
            storage.store(SilkGpuPipeline::new(device, format));
        }

        if let Some(gpu) = storage.get::<SilkGpuPipeline>() {
            let scale = viewport.scale_factor() as f32;
            let phys_x = bounds.x * scale;
            let phys_y = bounds.y * scale;
            let phys_w = (bounds.width * scale).max(1.0);
            let phys_h = (bounds.height * scale).max(1.0);
            let aspect = phys_w / phys_h;

            let mut buf = [0u8; 64];
            write_f32(&mut buf, 0, self.time);
            write_f32(&mut buf, 1, aspect);
            write_f32(&mut buf, 2, self.mouse_x);
            write_f32(&mut buf, 3, self.mouse_y);
            write_f32(&mut buf, 4, self.mouse_strength);
            write_f32(&mut buf, 5, if self.is_light { 1.0 } else { 0.0 });
            write_f32(&mut buf, 6, if format.is_srgb() { 1.0 } else { 0.0 });
            write_f32(&mut buf, 7, f32::from(self.accent.r) / 255.0);
            write_f32(&mut buf, 8, f32::from(self.accent.g) / 255.0);
            write_f32(&mut buf, 9, f32::from(self.accent.b) / 255.0);
            write_f32(&mut buf, 10, phys_x);
            write_f32(&mut buf, 11, phys_y);
            write_f32(&mut buf, 12, phys_w);
            write_f32(&mut buf, 13, phys_h);

            queue.write_buffer(&gpu.uniform_buffer, 0, &buf);
        }
    }

    fn render(
        &self,
        encoder: &mut wgpu::CommandEncoder,
        storage: &Storage,
        target: &wgpu::TextureView,
        clip_bounds: &Rectangle<u32>,
    ) {
        if clip_bounds.width == 0 || clip_bounds.height == 0 {
            return;
        }
        let Some(gpu) = storage.get::<SilkGpuPipeline>() else {
            return;
        };

        let mut pass = encoder.begin_render_pass(&wgpu::RenderPassDescriptor {
            label: Some("clearcore.silk.pass"),
            color_attachments: &[Some(wgpu::RenderPassColorAttachment {
                view: target,
                resolve_target: None,
                ops: wgpu::Operations {
                    load: wgpu::LoadOp::Load,
                    store: wgpu::StoreOp::Store,
                },
            })],
            depth_stencil_attachment: None,
            timestamp_writes: None,
            occlusion_query_set: None,
        });

        pass.set_scissor_rect(
            clip_bounds.x,
            clip_bounds.y,
            clip_bounds.width,
            clip_bounds.height,
        );
        pass.set_pipeline(&gpu.pipeline);
        pass.set_bind_group(0, &gpu.bind_group, &[]);
        pass.draw(0..3, 0..1);
    }
}

impl<Message> Program<Message> for SilkShaderProgram {
    type State = ();
    type Primitive = SilkPrimitive;

    fn draw(
        &self,
        _state: &Self::State,
        _cursor: mouse::Cursor,
        _bounds: Rectangle,
    ) -> Self::Primitive {
        SilkPrimitive {
            time: self.time,
            mouse_x: self.mouse_x,
            mouse_y: self.mouse_y,
            mouse_strength: self.mouse_strength,
            is_light: self.is_light,
            accent: self.accent,
        }
    }
}

// =========================================================================
// Wallpaper Loading, Scaling & 5 Pixel Effects (Bayer, Scanlines, Halftone, ASCII)
// =========================================================================

fn apply_bayer_dithering(img: &mut RgbaImage) {
    const BAYER: [[i32; 4]; 4] = [
        [-8, 0, -6, 2],
        [4, -4, 6, -2],
        [-5, 3, -7, 1],
        [7, -1, 5, -3],
    ];
    let (w, h) = img.dimensions();
    for y in 0..h {
        for x in 0..w {
            let px = img.get_pixel_mut(x, y);
            let t = BAYER[(y % 4) as usize][(x % 4) as usize] * 4;
            for c in 0..3 {
                let v = (i32::from(px[c]) + t).clamp(0, 255);
                px[c] = ((v / 51) * 51) as u8;
            }
        }
    }
}

fn apply_scanlines(img: &mut RgbaImage) {
    let (w, h) = img.dimensions();
    for y in (0..h).step_by(3) {
        for x in 0..w {
            let px = img.get_pixel_mut(x, y);
            px[0] = (f32::from(px[0]) * 0.55) as u8;
            px[1] = (f32::from(px[1]) * 0.55) as u8;
            px[2] = (f32::from(px[2]) * 0.55) as u8;
        }
    }
}

fn apply_halftone(img: &mut RgbaImage) {
    let (w, h) = img.dimensions();
    let cell = 6u32;
    let mut cy = 0;
    while cy < h {
        let mut cx = 0;
        while cx < w {
            let sx = (cx + cell / 2).min(w.saturating_sub(1));
            let sy = (cy + cell / 2).min(h.saturating_sub(1));
            let s = *img.get_pixel(sx, sy);
            let lum = (0.299 * f32::from(s[0]) + 0.587 * f32::from(s[1]) + 0.114 * f32::from(s[2]))
                / 255.0;
            let rad = ((f32::from(cell as u8) * 0.52) * lum).max(0.5);
            let r2 = rad * rad;
            for dy in 0..cell {
                let y = cy + dy;
                if y >= h {
                    break;
                }
                for dx in 0..cell {
                    let x = cx + dx;
                    if x >= w {
                        break;
                    }
                    let ddx = (dx as f32) - (cell as f32) * 0.5;
                    let ddy = (dy as f32) - (cell as f32) * 0.5;
                    let px = img.get_pixel_mut(x, y);
                    if ddx * ddx + ddy * ddy <= r2 {
                        *px = s;
                    } else {
                        px[0] = 12;
                        px[1] = 14;
                        px[2] = 20;
                    }
                }
            }
            cx += cell;
        }
        cy += cell;
    }
}

fn apply_ascii_tint(img: &mut RgbaImage) {
    let (w, h) = img.dimensions();
    let cell = 6u32;
    let mut cy = 0;
    while cy < h {
        let mut cx = 0;
        while cx < w {
            let sx = (cx + cell / 2).min(w.saturating_sub(1));
            let sy = (cy + cell / 2).min(h.saturating_sub(1));
            let s = *img.get_pixel(sx, sy);
            let lum = (0.299 * f32::from(s[0]) + 0.587 * f32::from(s[1]) + 0.114 * f32::from(s[2]))
                / 255.0;
            let level = (lum * 9.0).round() as u32;
            for dy in 0..cell {
                let y = cy + dy;
                if y >= h {
                    break;
                }
                for dx in 0..cell {
                    let x = cx + dx;
                    if x >= w {
                        break;
                    }
                    let px = img.get_pixel_mut(x, y);
                    let stroke = match level {
                        0 => false,
                        1..=3 => dx == 2 && dy == 2,
                        4..=6 => dx == 2 || dy == 2,
                        _ => dx > 0 && dx < cell - 1 && dy > 0 && dy < cell - 1,
                    };
                    if stroke {
                        *px = s;
                    } else {
                        px[0] = 10;
                        px[1] = 12;
                        px[2] = 18;
                    }
                }
            }
            cx += cell;
        }
        cy += cell;
    }
}

fn apply_smooth_edge_fade(img: &mut RgbaImage) {
    let (w, h) = img.dimensions();
    if w < 16 || h < 16 {
        return;
    }
    let wf = w as f32;
    let hf = h as f32;
    let margin = 0.14f32;
    for y in 0..h {
        let ny = (y as f32) / hf;
        let fy = (ny.min(1.0 - ny) / margin).clamp(0.0, 1.0);
        for x in 0..w {
            let nx = (x as f32) / wf;
            let fx = (nx.min(1.0 - nx) / margin).clamp(0.0, 1.0);
            let t = fx.min(fy);
            if t < 1.0 {
                let s = t * t * (3.0 - 2.0 * t);
                let px = img.get_pixel_mut(x, y);
                px[3] = ((f32::from(px[3])) * s) as u8;
            }
        }
    }
}

pub fn build_wallpaper_handle(
    path: &str,
    effect: &str,
    blur_px: i32,
    smooth_fade: bool,
) -> Option<Handle> {
    let trimmed = path.trim();
    if trimmed.is_empty() || !Path::new(trimmed).is_file() {
        return None;
    }
    let dyn_img: DynamicImage = image::open(trimmed).ok()?;
    let (ow, oh) = dyn_img.dimensions();
    let max_dim = if matches!(effect, "dithering" | "ascii" | "halftone") {
        1920
    } else {
        3840
    };

    let mut scaled = if ow > max_dim || oh > max_dim {
        dyn_img.resize(max_dim, max_dim, image::imageops::FilterType::Lanczos3)
    } else {
        dyn_img
    };

    if blur_px > 0 {
        scaled = scaled.blur((blur_px.clamp(1, 30) as f32) * 0.45);
    }

    let mut rgba = scaled.to_rgba8();
    match effect {
        "dithering" => apply_bayer_dithering(&mut rgba),
        "scanlines" => apply_scanlines(&mut rgba),
        "halftone" => apply_halftone(&mut rgba),
        "ascii" => apply_ascii_tint(&mut rgba),
        _ => {}
    }
    if smooth_fade {
        apply_smooth_edge_fade(&mut rgba);
    }

    let (w, h) = rgba.dimensions();
    Some(Handle::from_rgba(w, h, rgba.into_raw()))
}
