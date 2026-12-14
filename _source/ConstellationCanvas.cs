using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClearCoreApp
{
    public class ConstellationCanvas : FrameworkElement
    {
        private const int BufW = 560;
        private const int BufH = 340;
        private const int Stride = BufW * 4;

        private const int LutSize = 4096;
        private const int LutMask = LutSize - 1;
        private const float RadToLut = LutSize / (float)(2.0 * Math.PI);
        private static readonly float[] SinLut = new float[LutSize];
        private static readonly float[] CosLut = new float[LutSize];

        static ConstellationCanvas()
        {
            double step = (2.0 * Math.PI) / LutSize;
            for (int i = 0; i < LutSize; i++)
            {
                double a = i * step;
                SinLut[i] = (float)Math.Sin(a);
                CosLut[i] = (float)Math.Cos(a);
            }
        }

        private readonly WriteableBitmap _bitmap;
        private readonly byte[] _pixels = new byte[BufW * BufH * 4];
        private readonly Int32Rect _dirtyRect = new Int32Rect(0, 0, BufW, BufH);

        private readonly Stopwatch _timer = new Stopwatch();
        private double _lastRenderMs = -100.0;

        private bool _isLight = false;
        private Color _accentColor = Color.FromRgb(255, 255, 255);

        // Smooth spring-interpolated pointer state (normalized 0..1)
        private float _targetMx = 0.5f;
        private float _targetMy = 0.5f;
        private float _mx = 0.5f;
        private float _my = 0.5f;
        private bool _mouseActive = false;
        private float _mouseStrength = 0.0f;

        private bool _isActive = true;
        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (_isActive != value)
                {
                    _isActive = value;
                    Visibility = _isActive ? Visibility.Visible : Visibility.Collapsed;
                    if (_isActive)
                    {
                        _lastRenderMs = -100.0;
                        InvalidateVisual();
                    }
                }
            }
        }

        public ConstellationCanvas()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

            _bitmap = new WriteableBitmap(BufW, BufH, 96, 96, PixelFormats.Bgra32, null);

            Loaded += (s, e) =>
            {
                if (!_timer.IsRunning) _timer.Start();
                RenderShaderFrame();
                CompositionTarget.Rendering += OnRendering;
            };

            Unloaded += (s, e) =>
            {
                CompositionTarget.Rendering -= OnRendering;
            };

            SizeChanged += (s, e) =>
            {
                if (e.NewSize.Width > 50 && e.NewSize.Height > 50 && _isActive)
                {
                    InvalidateVisual();
                }
            };
        }

        public void SetTheme(bool isLight)
        {
            if (_isLight != isLight)
            {
                _isLight = isLight;
                if (_isActive) RenderShaderFrame();
            }
        }

        public void SetAccentColor(Color accent)
        {
            if (_accentColor != accent)
            {
                _accentColor = accent;
                if (_isActive) RenderShaderFrame();
            }
        }

        public void SetMousePos(Point? pos)
        {
            if (!pos.HasValue || ActualWidth <= 1.0 || ActualHeight <= 1.0)
            {
                _mouseActive = false;
                return;
            }
            _targetMx = Clamp((float)(pos.Value.X / ActualWidth), 0.0f, 1.0f);
            _targetMy = Clamp((float)(pos.Value.Y / ActualHeight), 0.0f, 1.0f);
            _mouseActive = true;
        }

        public void HandleMouseDown(Point pos)
        {
            // No-op: click ripple disabled; cursor hover wave remains active
        }

        public void HandleMouseUp()
        {
        }

        private void OnRendering(object sender, EventArgs e)
        {
            if (!_isActive || ActualWidth <= 50 || ActualHeight <= 50) return;

            var win = Window.GetWindow(this);
            if (win != null && win.WindowState == WindowState.Minimized) return;

            double nowMs = _timer.Elapsed.TotalMilliseconds;
            if (nowMs - _lastRenderMs < 18.0) return; // Smooth ~55 FPS cap
            _lastRenderMs = nowMs;

            RenderShaderFrame();
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (!_isActive || ActualWidth <= 0 || ActualHeight <= 0) return;
            dc.DrawImage(_bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
        }

        private void RenderShaderFrame()
        {
            if (_mouseActive)
            {
                _mx += (_targetMx - _mx) * 0.09f;
                _my += (_targetMy - _my) * 0.09f;
                _mouseStrength += (1.0f - _mouseStrength) * 0.10f;
            }
            else
            {
                _mouseStrength += (0.0f - _mouseStrength) * 0.06f;
            }

            float nowSec = (float)(_timer.Elapsed.TotalSeconds % 1000.0);
            float t = nowSec * 0.30f;
            float aspect = (ActualWidth > 1.0 && ActualHeight > 1.0)
                ? (float)(ActualWidth / ActualHeight)
                : ((float)BufW / BufH);

            float mNormX = (_mx - 0.5f) * aspect;
            float mNormY = (0.5f - _my);
            float mStrength = _mouseStrength;

            bool light = _isLight;
            float accR = _accentColor.R;
            float accG = _accentColor.G;
            float accB = _accentColor.B;

            // Pure monochrome base -> silver highlight (gentle 25% tint if colored swatch selected)
            const float darkR = 5.0f, darkG = 6.0f, darkB = 8.0f;
            float hiR = light ? Mix(196.0f, accR, 0.18f) : Mix(235.0f, accR, 0.25f);
            float hiG = light ? Mix(204.0f, accG, 0.18f) : Mix(240.0f, accG, 0.25f);
            float hiB = light ? Mix(216.0f, accB, 0.18f) : Mix(247.0f, accB, 0.25f);
            const float lightBaseR = 242.0f, lightBaseG = 244.0f, lightBaseB = 248.0f;

            float tQ1x = t * 0.45f, tQ1y = -t * 0.30f;
            float tQ2x = -t * 0.35f + 5.2f, tQ2y = t * 0.50f + 1.3f;
            float tR1 = t * 0.22f;
            float tR2 = -t * 0.18f;
            float tW1 = t * 1.3f;
            float tW2 = -t * 1.1f;

            float invW = 1.0f / (BufW - 1);
            float invH = 1.0f / (BufH - 1);

            Parallel.For(0, BufH, y =>
            {
                float py = (1.0f - y * invH) - 0.5f;
                int rowOffset = y * Stride;

                for (int x = 0; x < BufW; x++)
                {
                    float px = (x * invW - 0.5f) * aspect;

                    // Smooth Gaussian optical dome warp around cursor
                    float dx = px - mNormX;
                    float dy = py - mNormY;
                    float d2 = dx * dx + dy * dy;
                    float lens = (mStrength > 0.002f && d2 < 3.2f)
                        ? (float)Math.Exp(-d2 * 3.8f) * mStrength
                        : 0.0f;

                    float warpedX = px - dx * lens * 0.32f;
                    float warpedY = py - dy * lens * 0.32f;

                    // Exact two-stage FBM liquid silk domain warp from AmbientBackground.tsx
                    float wx16 = warpedX * 1.6f;
                    float wy16 = warpedY * 1.6f;
                    float qx = Fbm(wx16 + tQ1x, wy16 + tQ1y);
                    float qy = Fbm(wx16 + tQ2x, wy16 + tQ2y);

                    float wx19 = warpedX * 1.9f + 1.5f * qx;
                    float wy19 = warpedY * 1.9f + 1.5f * qy;
                    float rx = Fbm(wx19 + 1.7f + tR1, wy19 + 9.2f + tR1);
                    float ry = Fbm(wx19 + 8.3f + tR2, wy19 + 2.8f + tR2);

                    float flow = Fbm(warpedX * 1.45f + 1.35f * rx, warpedY * 1.45f + 1.35f * ry);
                    float silk = Smoothstep(0.18f, 0.86f, flow);

                    // Caustic light ridges via fast LUT + multiplications
                    float waveA = FastSin((warpedX * 2.4f + warpedY * 1.6f) + rx * 4.8f + tW1);
                    float waveB = FastCos((warpedY * 2.7f - warpedX * 1.4f) + qy * 4.2f + tW2);

                    float bA = 1.0f - (waveA >= 0.0f ? waveA : -waveA);
                    if (bA < 0.0f) bA = 0.0f;
                    float bA2 = bA * bA;
                    float ridgeA = bA2 * bA2 * bA2;

                    float bB = 1.0f - (waveB >= 0.0f ? waveB : -waveB);
                    if (bB < 0.0f) bB = 0.0f;
                    float bB2 = bB * bB;
                    float ridgeB = bB2 * bB2 * bB2 * bB;

                    float caustics = ridgeA * 0.65f + ridgeB * 0.55f;
                    if (caustics > 1.0f) caustics = 1.0f;

                    // Faint hexagonal crystal cell sheen
                    float hex = HexEdge(warpedX + rx * 0.25f, warpedY + ry * 0.25f);
                    float crystalFacet = hex * (0.14f + 0.55f * caustics);

                    float vDist = (float)Math.Sqrt((px * 0.85f) * (px * 0.85f) + py * py);
                    float vignette = 1.0f - Smoothstep(0.25f, 1.15f, vDist);

                    float lum = 0.022f + silk * 0.105f + caustics * 0.24f + crystalFacet * 0.09f + lens * (0.12f + caustics * 0.16f);
                    lum *= Mix(0.48f, 1.0f, vignette);
                    float k = lum < 0.0f ? 0.0f : (lum > 0.56f ? 0.56f : lum);

                    int idx = rowOffset + x * 4;
                    if (light)
                    {
                        float lk = k * 1.1f;
                        if (lk > 0.65f) lk = 0.65f;
                        _pixels[idx] = (byte)(lightBaseB + (hiB - lightBaseB) * lk);
                        _pixels[idx + 1] = (byte)(lightBaseG + (hiG - lightBaseG) * lk);
                        _pixels[idx + 2] = (byte)(lightBaseR + (hiR - lightBaseR) * lk);
                        _pixels[idx + 3] = 255;
                    }
                    else
                    {
                        _pixels[idx] = (byte)(darkB + (hiB - darkB) * k);
                        _pixels[idx + 1] = (byte)(darkG + (hiG - darkG) * k);
                        _pixels[idx + 2] = (byte)(darkR + (hiR - darkR) * k);
                        _pixels[idx + 3] = 255;
                    }
                }
            });

            _bitmap.WritePixels(_dirtyRect, _pixels, Stride, 0);
        }

        private static float FastSin(float rad)
        {
            float scaled = rad * RadToLut;
            int i0 = scaled >= 0.0f ? (int)scaled : (int)scaled - 1;
            float frac = scaled - i0;
            int idx0 = i0 & LutMask;
            int idx1 = (idx0 + 1) & LutMask;
            float s0 = SinLut[idx0];
            return s0 + (SinLut[idx1] - s0) * frac;
        }

        private static float FastCos(float rad)
        {
            float scaled = rad * RadToLut;
            int i0 = scaled >= 0.0f ? (int)scaled : (int)scaled - 1;
            float frac = scaled - i0;
            int idx0 = i0 & LutMask;
            int idx1 = (idx0 + 1) & LutMask;
            float c0 = CosLut[idx0];
            return c0 + (CosLut[idx1] - c0) * frac;
        }

        private static int FastFloor(float x) { return x >= 0.0f ? (int)x : (int)x - 1; }
        private static float Fract(float x) { return x - FastFloor(x); }
        private static float Mod(float x, float y) { return x - y * FastFloor(x / y); }
        private static float Mix(float a, float b, float t) { return a + (b - a) * t; }
        private static float Clamp(float x, float lo, float hi) { return x < lo ? lo : (x > hi ? hi : x); }

        private static float Smoothstep(float e0, float e1, float x)
        {
            float t = (x - e0) / (e1 - e0);
            if (t <= 0.0f) return 0.0f;
            if (t >= 1.0f) return 1.0f;
            return t * t * (3.0f - 2.0f * t);
        }

        private static float Hash21(float px, float py)
        {
            float p3x = Fract(px * 0.1031f);
            float p3y = Fract(py * 0.1031f);
            float p3z = p3x;
            float d = p3x * (p3y + 33.33f) + p3y * (p3z + 33.33f) + p3z * (p3x + 33.33f);
            p3x += d;
            p3y += d;
            p3z += d;
            return Fract((p3x + p3y) * p3z);
        }

        private static float Noise(float px, float py)
        {
            int ix = FastFloor(px);
            int iy = FastFloor(py);
            float fx = px - ix;
            float fy = py - iy;
            float ux = fx * fx * (3.0f - 2.0f * fx);
            float uy = fy * fy * (3.0f - 2.0f * fy);
            float a = Hash21(ix, iy);
            float b = Hash21(ix + 1.0f, iy);
            float c = Hash21(ix, iy + 1.0f);
            float d = Hash21(ix + 1.0f, iy + 1.0f);
            float ab = a + (b - a) * ux;
            float cd = c + (d - c) * ux;
            return ab + (cd - ab) * uy;
        }

        private static float Fbm(float px, float py)
        {
            float value = 0.0f;
            float amp = 0.5f;
            for (int i = 0; i < 4; i++)
            {
                value += amp * Noise(px, py);
                float nx = (0.8f * px + 0.6f * py) * 2.02f + 17.1f;
                float ny = (-0.6f * px + 0.8f * py) * 2.02f + 31.7f;
                px = nx;
                py = ny;
                amp *= 0.5f;
            }
            return value;
        }

        private static float HexEdge(float px, float py)
        {
            px *= 1.65f;
            py *= 1.65f;
            const float rx = 1.0f;
            const float ry = 1.7320508f;
            const float hx = 0.5f;
            const float hy = 0.8660254f;
            float ax = Mod(px, rx) - hx;
            float ay = Mod(py, ry) - hy;
            float bx = Mod(px - hx, rx) - hx;
            float by = Mod(py - hy, ry) - hy;
            float gvx, gvy;
            if (ax * ax + ay * ay < bx * bx + by * by)
            {
                gvx = ax;
                gvy = ay;
            }
            else
            {
                gvx = bx;
                gvy = by;
            }
            float absX = gvx >= 0.0f ? gvx : -gvx;
            float absY = gvy >= 0.0f ? gvy : -gvy;
            float dotAbs = absX * 0.5f + absY * 0.8660254f;
            float edge = absX > dotAbs ? absX : dotAbs;
            return Smoothstep(0.42f, 0.5f, edge);
        }
    }
}
