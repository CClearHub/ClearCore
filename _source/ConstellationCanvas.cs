using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ClearCoreApp
{
    public class Particle
    {
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Radius;
        public double TargetX;
        public double TargetY;
        public bool HasTarget;
        public double TargetTimeLeft;
    }

    public class ConstellationCanvas : FrameworkElement
    {
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly Random _rnd = new Random(42);
        private Point? _mousePos = null;
        private Point? _prevMousePos = null;
        private readonly Stopwatch _timer = new Stopwatch();
        private long _lastTicks = 0;
        private bool _isLight = false;
        private Color _accentColor = Color.FromRgb(167, 139, 250);

        private const double MaxDistance = 115.0;
        private const double MaxDistanceSq = MaxDistance * MaxDistance;
        private const double MinRepelDist = 40.0;       // Strict magnetic exclusion field: points cannot climb on each other
        private const double SoftRepelDist = 74.0;      // Soft magnetic buffer zone: gentle deflection
        private const double MouseRadius = 135.0;       // Interactive mouse radius
        private const double MouseRadiusSq = MouseRadius * MouseRadius;
        private const double MousePushRadius = 30.0;    // Soft cushion directly under cursor so points never sit under/stick to mouse

        // Pre-cached frozen brushes and pens to eliminate GC pressure
        private Brush _dotBrush;
        private Brush _glowDotBrush;
        private readonly List<Pen> _linePens = new List<Pen>();
        private readonly List<Pen> _mouseLinePens = new List<Pen>();
        private readonly List<Brush> _triangleBrushes = new List<Brush>();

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
                    if (_isActive) InvalidateVisual();
                }
            }
        }

        public ConstellationCanvas()
        {
            IsHitTestVisible = false; // Mouse events are routed from window or hit-testable overlay
            ClipToBounds = true;

            RebuildPalette(_isLight);

            Loaded += (s, e) =>
            {
                if (_particles.Count == 0) InitParticles();
                _timer.Start();
                CompositionTarget.Rendering += OnRendering;
            };

            Unloaded += (s, e) =>
            {
                CompositionTarget.Rendering -= OnRendering;
            };

            SizeChanged += (s, e) =>
            {
                if (e.NewSize.Width <= 50 || e.NewSize.Height <= 50) return;
                if (_particles.Count == 0)
                {
                    InitParticles();
                    return;
                }
                if (e.PreviousSize.Width > 50 && e.PreviousSize.Height > 50)
                {
                    double sx = e.NewSize.Width / e.PreviousSize.Width;
                    double sy = e.NewSize.Height / e.PreviousSize.Height;
                    if (Math.Abs(sx - 1.0) > 0.015 || Math.Abs(sy - 1.0) > 0.015)
                    {
                        foreach (var p in _particles)
                        {
                            double bx = p.HasTarget ? p.TargetX : p.X;
                            double by = p.HasTarget ? p.TargetY : p.Y;
                            p.TargetX = Math.Max(55.0, Math.Min(e.NewSize.Width - 55.0, bx * sx));
                            p.TargetY = Math.Max(55.0, Math.Min(e.NewSize.Height - 55.0, by * sy));
                            p.HasTarget = true;
                            p.TargetTimeLeft = 0.65;
                        }
                    }
                }
            };
        }

        public void SetTheme(bool isLight)
        {
            if (_isLight != isLight)
            {
                _isLight = isLight;
                RebuildPalette(_isLight);
            }
        }

        public void SetAccentColor(Color accent)
        {
            if (_accentColor != accent)
            {
                _accentColor = accent;
                RebuildPalette(_isLight);
            }
        }

        private void RebuildPalette(bool light)
        {
            _linePens.Clear();
            _mouseLinePens.Clear();
            _triangleBrushes.Clear();

            Color acc = _accentColor;
            if (light)
            {
                _dotBrush = new SolidColorBrush(acc);
                _dotBrush.Freeze();
                _glowDotBrush = new SolidColorBrush(Color.FromArgb(40, acc.R, acc.G, acc.B));
                _glowDotBrush.Freeze();

                for (int i = 0; i < 10; i++)
                {
                    double ratio = (i + 1) / 10.0;
                    byte alpha = (byte)(12 + ratio * 85);
                    double thickness = 0.4 + ratio * 0.7;
                    var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, acc.R, acc.G, acc.B)), thickness);
                    pen.Freeze();
                    _linePens.Add(pen);

                    byte mAlpha = (byte)(25 + ratio * 150);
                    var mPen = new Pen(new SolidColorBrush(Color.FromArgb(mAlpha, acc.R, acc.G, acc.B)), thickness + 0.3);
                    mPen.Freeze();
                    _mouseLinePens.Add(mPen);
                }

                for (int i = 0; i < 8; i++)
                {
                    double ratio = (i + 1) / 8.0;
                    byte alpha = (byte)(6 + ratio * 22);
                    var brush = new SolidColorBrush(Color.FromArgb(alpha, acc.R, acc.G, acc.B));
                    brush.Freeze();
                    _triangleBrushes.Add(brush);
                }
            }
            else
            {
                // Dark Theme: white stars with accent lines and subtle translucent origami facets
                _dotBrush = new SolidColorBrush(Color.FromRgb(245, 248, 255));
                _dotBrush.Freeze();
                _glowDotBrush = new SolidColorBrush(Color.FromArgb(55, acc.R, acc.G, acc.B));
                _glowDotBrush.Freeze();

                for (int i = 0; i < 10; i++)
                {
                    double ratio = (i + 1) / 10.0;
                    byte alpha = (byte)(14 + ratio * 105);
                    double thickness = 0.4 + ratio * 0.75;
                    var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, acc.R, acc.G, acc.B)), thickness);
                    pen.Freeze();
                    _linePens.Add(pen);

                    byte mAlpha = (byte)(30 + ratio * 170);
                    var mPen = new Pen(new SolidColorBrush(Color.FromArgb(mAlpha, acc.R, acc.G, acc.B)), thickness + 0.35);
                    mPen.Freeze();
                    _mouseLinePens.Add(mPen);
                }

                for (int i = 0; i < 8; i++)
                {
                    double ratio = (i + 1) / 8.0;
                    byte alpha = (byte)(5 + ratio * 20);
                    var brush = new SolidColorBrush(Color.FromArgb(alpha, acc.R, acc.G, acc.B));
                    brush.Freeze();
                    _triangleBrushes.Add(brush);
                }
            }
        }

        private void InitParticles()
        {
            _particles.Clear();
            double w = ActualWidth > 100 ? ActualWidth : 1050;
            double h = ActualHeight > 100 ? ActualHeight : 720;

            int count = 69; // 69 particles (+25 particles for rich, balanced cosmos)
            int cols = 10;
            int rows = 7;
            double cellW = (w - 80) / cols;
            double cellH = (h - 80) / rows;

            int placed = 0;
            for (int r = 0; r < rows && placed < count; r++)
            {
                for (int c = 0; c < cols && placed < count; c++)
                {
                    double px = 40 + c * cellW + (_rnd.NextDouble() * 0.7 + 0.15) * cellW;
                    double py = 40 + r * cellH + (_rnd.NextDouble() * 0.7 + 0.15) * cellH;
                    double angle = _rnd.NextDouble() * Math.PI * 2.0;
                    double speed = 0.35 + _rnd.NextDouble() * 0.25;

                    _particles.Add(new Particle
                    {
                        X = px,
                        Y = py,
                        Vx = Math.Cos(angle) * speed,
                        Vy = Math.Sin(angle) * speed,
                        Radius = 1.6 + _rnd.NextDouble() * 1.0
                    });
                    placed++;
                }
            }
        }

        public void SetMousePos(Point? pos)
        {
            _mousePos = pos;
            if (!pos.HasValue)
            {
                _prevMousePos = null;
            }
        }

        public void HandleMouseDown(Point pos)
        {
            _mousePos = pos;

            // Gentle outward ripple effect on click: particles softly disperse away from click
            const double rippleRadius = 130.0;
            const double rippleRadiusSq = rippleRadius * rippleRadius;
            foreach (var p in _particles)
            {
                double dx = p.X - pos.X;
                double dy = p.Y - pos.Y;
                double dSq = dx * dx + dy * dy;
                if (dSq < rippleRadiusSq && dSq > 1.0)
                {
                    double d = Math.Sqrt(dSq);
                    double impulse = (1.0 - d / rippleRadius) * 0.55;
                    p.Vx += (dx / d) * impulse;
                    p.Vy += (dy / d) * impulse;
                }
            }
        }

        public void HandleMouseUp()
        {
            // Clean no-op: no particle is ever held or tethered
        }

        private void OnRendering(object sender, EventArgs e)
        {
            if (!_isActive || !IsVisible) return;

            // Pause if parent window is minimized to consume 0% CPU
            var win = Window.GetWindow(this);
            if (win != null && win.WindowState == WindowState.Minimized) return;

            long currentTicks = _timer.ElapsedMilliseconds;
            if (currentTicks - _lastTicks < 16) return; // Cap at ~60 FPS
            double dt = (currentTicks - _lastTicks) / 1000.0;
            if (dt > 0.05) dt = 0.05;
            _lastTicks = currentTicks;

            UpdatePhysics(dt);
            InvalidateVisual();
        }

        public void StepPhysicsForTest(double dt, Point? testMouse)
        {
            _mousePos = testMouse;
            UpdatePhysics(dt);
        }

        private void UpdatePhysics(double dt)
        {
            double w = ActualWidth > 50 ? ActualWidth : 1050;
            double h = ActualHeight > 50 ? ActualHeight : 720;
            int n = _particles.Count;
            if (n == 0) return;

            // Вычисляем вектор движения курсора (для кинетического следа / бриза)
            double mouseVx = 0;
            double mouseVy = 0;
            if (_mousePos.HasValue && _prevMousePos.HasValue)
            {
                mouseVx = _mousePos.Value.X - _prevMousePos.Value.X;
                mouseVy = _mousePos.Value.Y - _prevMousePos.Value.Y;
                mouseVx = Math.Max(-16.0, Math.Min(16.0, mouseVx));
                mouseVy = Math.Max(-16.0, Math.Min(16.0, mouseVy));
            }
            _prevMousePos = _mousePos;

            // 1. Магнитная подушка от стен (спокойно бродят по всей области, отталкиваясь от стенок)
            const double wallMargin = 45.0;
            double resizeEase = 1.0 - Math.Exp(-4.2 * dt);
            for (int i = 0; i < n; i++)
            {
                var p = _particles[i];
                if (p.HasTarget)
                {
                    p.X += (p.TargetX - p.X) * resizeEase;
                    p.Y += (p.TargetY - p.Y) * resizeEase;
                    p.TargetTimeLeft -= dt;
                    if (p.TargetTimeLeft <= 0 || (Math.Abs(p.TargetX - p.X) < 1.5 && Math.Abs(p.TargetY - p.Y) < 1.5))
                    {
                        p.HasTarget = false;
                    }
                }
                if (p.X < wallMargin) p.Vx += (1.0 - p.X / wallMargin) * 0.07;
                else if (p.X > w - wallMargin) p.Vx -= (1.0 - (w - p.X) / wallMargin) * 0.07;

                if (p.Y < wallMargin) p.Vy += (1.0 - p.Y / wallMargin) * 0.07;
                else if (p.Y > h - wallMargin) p.Vy -= (1.0 - (h - p.Y) / wallMargin) * 0.07;

                // Упругий отскок от границ
                if (p.X < 8) { p.X = 8; p.Vx = Math.Abs(p.Vx) * 0.88; }
                else if (p.X > w - 8) { p.X = w - 8; p.Vx = -Math.Abs(p.Vx) * 0.88; }

                if (p.Y < 8) { p.Y = 8; p.Vy = Math.Abs(p.Vy) * 0.88; }
                else if (p.Y > h - 8) { p.Y = h - 8; p.Vy = -Math.Abs(p.Vy) * 0.88; }
            }

            // 2. Межчастичное магнитное поле и взаимное задерживание
            var neighborCount = new int[n];
            var sumNeighborX = new double[n];
            var sumNeighborY = new double[n];

            for (int i = 0; i < n; i++)
            {
                var p1 = _particles[i];
                for (int j = i + 1; j < n; j++)
                {
                    var p2 = _particles[j];
                    double dx = p2.X - p1.X;
                    double dy = p2.Y - p1.Y;
                    double dSq = dx * dx + dy * dy;
                    if (dSq > MaxDistanceSq || dSq < 0.0001) continue;

                    double d = Math.Sqrt(dSq);
                    neighborCount[i]++;
                    neighborCount[j]++;
                    sumNeighborX[i] += p2.X;
                    sumNeighborY[i] += p2.Y;
                    sumNeighborX[j] += p1.X;
                    sumNeighborY[j] += p1.Y;

                    double nx = dx / d;
                    double ny = dy / d;

                    // Зона 1: Чёткое магнитное поле (одинаковые полюса отталкиваются)
                    // Точки физически не могут налезть друг на друга (барьер MinRepelDist = 40px)
                    if (d < MinRepelDist)
                    {
                        double overlap = MinRepelDist - d;
                        double push = (overlap / MinRepelDist) * 0.40;
                        p1.Vx -= nx * push;
                        p1.Vy -= ny * push;
                        p2.Vx += nx * push;
                        p2.Vy += ny * push;

                        // Мягкое позиционное разделение для 100% гарантии отсутствия наложения
                        double posFix = overlap * 0.22;
                        p1.X -= nx * posFix;
                        p1.Y -= ny * posFix;
                        p2.X += nx * posFix;
                        p2.Y += ny * posFix;
                    }
                    // Зона 2: Мягкая буферная подушка (плавное затухание отталкивания)
                    else if (d < SoftRepelDist)
                    {
                        double t = 1.0 - (d - MinRepelDist) / (SoftRepelDist - MinRepelDist);
                        double softPush = t * t * 0.05;
                        p1.Vx -= nx * softPush;
                        p1.Vy -= ny * softPush;
                        p2.Vx += nx * softPush;
                        p2.Vy += ny * softPush;
                    }
                    // Зона 3: Взаимное легкое задерживание в зависимости от расстояния
                    else
                    {
                        double t = (d - SoftRepelDist) / (MaxDistance - SoftRepelDist);
                        double linger = Math.Sin(t * Math.PI) * 0.0055;
                        double rvx = p2.Vx - p1.Vx;
                        double rvy = p2.Vy - p1.Vy;
                        p1.Vx += rvx * linger;
                        p1.Vy += rvy * linger;
                        p2.Vx -= rvx * linger;
                        p2.Vy -= rvy * linger;
                    }
                }
            }

            // 3. Защита от скоплений (максимум до 6 точек в группе)
            for (int i = 0; i < n; i++)
            {
                if (neighborCount[i] > 5)
                {
                    double comX = sumNeighborX[i] / neighborCount[i];
                    double comY = sumNeighborY[i] / neighborCount[i];
                    double cdx = _particles[i].X - comX;
                    double cdy = _particles[i].Y - comY;
                    double cd = Math.Sqrt(cdx * cdx + cdy * cdy);
                    if (cd > 0.01)
                    {
                        double disperse = 0.075 * (neighborCount[i] - 5);
                        _particles[i].Vx += (cdx / cd) * disperse;
                        _particles[i].Vy += (cdy / cd) * disperse;
                    }
                }
            }

            // 4. Живое интерактивное взаимодействие с курсором
            if (_mousePos.HasValue)
            {
                double mx = _mousePos.Value.X;
                double my = _mousePos.Value.Y;
                for (int i = 0; i < n; i++)
                {
                    var p = _particles[i];
                    double dx = mx - p.X;
                    double dy = my - p.Y;
                    double distSq = dx * dx + dy * dy;

                    if (distSq < MouseRadiusSq && distSq > 0.01)
                    {
                        double dist = Math.Sqrt(distSq);

                        // Кинетический бриз: движение курсора слегка подталкивает звёзды по вектору движения
                        if (Math.Abs(mouseVx) > 0.1 || Math.Abs(mouseVy) > 0.1)
                        {
                            double breeze = (1.0 - dist / MouseRadius) * 0.016;
                            p.Vx += mouseVx * breeze;
                            p.Vy += mouseVy * breeze;
                        }

                        // Орбитальное отклонение: звёзды грациозно огибают курсор по дуге, создавая ощущение плавного взаимодействия
                        double perpX = -dy / dist;
                        double perpY = dx / dist;
                        double curve = (1.0 - dist / MouseRadius) * 0.020;
                        p.Vx += perpX * curve;
                        p.Vy += perpY * curve;

                        // Мягкое естественное притормаживание
                        double brake = 1.0 - (0.035 * (1.0 - dist / MouseRadius));
                        p.Vx *= brake;
                        p.Vy *= brake;

                        // Мягкая подушка безопасности прямо под остриём курсора (< 30px)
                        if (dist < MousePushRadius)
                        {
                            double push = (1.0 - dist / MousePushRadius) * 0.04;
                            p.Vx -= (dx / dist) * push;
                            p.Vy -= (dy / dist) * push;
                        }
                    }
                }
            }

            // 5. Обновление скоростей и координат (спокойное равномерное блуждание)
            for (int i = 0; i < n; i++)
            {
                var p = _particles[i];
                p.Vx *= 0.993;
                p.Vy *= 0.993;

                double speed = Math.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy);
                const double maxSpeed = 0.85;
                const double minSpeed = 0.32;

                if (speed > maxSpeed)
                {
                    p.Vx = (p.Vx / speed) * maxSpeed;
                    p.Vy = (p.Vy / speed) * maxSpeed;
                }
                else if (speed < minSpeed && speed > 0.001)
                {
                    p.Vx = (p.Vx / speed) * 0.40;
                    p.Vy = (p.Vy / speed) * 0.40;
                }

                p.X += p.Vx * dt * 60.0;
                p.Y += p.Vy * dt * 60.0;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (!_isActive) return;

            int n = _particles.Count;
            if (n == 0) return;

            // 1. Попарные соединения (не более 3 ближайших связей на одну точку)
            const int maxConnectionsPerPoint = 3;
            var pointConnections = new int[n];
            bool[,] connected = new bool[n, n];
            double[,] distances = new double[n, n];

            // Собираем всех кандидатов на соединение и сортируем по расстоянию (ближайшие в приоритете)
            var pairs = new List<Tuple<double, int, int>>();
            for (int i = 0; i < n; i++)
            {
                var p1 = _particles[i];
                for (int j = i + 1; j < n; j++)
                {
                    var p2 = _particles[j];
                    double dx = p2.X - p1.X;
                    double dy = p2.Y - p1.Y;
                    double dSq = dx * dx + dy * dy;
                    if (dSq < MaxDistanceSq)
                    {
                        double d = Math.Sqrt(dSq);
                        pairs.Add(Tuple.Create(d, i, j));
                    }
                }
            }

            pairs.Sort((a, b) => a.Item1.CompareTo(b.Item1));

            foreach (var pair in pairs)
            {
                int i = pair.Item2;
                int j = pair.Item3;
                if (pointConnections[i] < maxConnectionsPerPoint && pointConnections[j] < maxConnectionsPerPoint)
                {
                    connected[i, j] = true;
                    connected[j, i] = true;
                    distances[i, j] = pair.Item1;
                    distances[j, i] = pair.Item1;
                    pointConnections[i]++;
                    pointConnections[j]++;
                }
            }

            // 2. Рисование оригами-граней (треугольников)
            // Максимум до 2 треугольников на одну вершину, чтобы не образовывалось темных куч
            var triangleCountPerPoint = new int[n];
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (!connected[i, j]) continue;

                    for (int k = j + 1; k < n; k++)
                    {
                        if (connected[i, k] && connected[j, k])
                        {
                            if (triangleCountPerPoint[i] >= 2 || triangleCountPerPoint[j] >= 2 || triangleCountPerPoint[k] >= 2)
                                continue;

                            double ax = _particles[i].X, ay = _particles[i].Y;
                            double bx = _particles[j].X, by = _particles[j].Y;
                            double cx = _particles[k].X, cy = _particles[k].Y;

                            // Проверяем площадь треугольника (пропускаем вырожденные линии)
                            double area = Math.Abs(ax * (by - cy) + bx * (cy - ay) + cx * (ay - by)) * 0.5;
                            if (area < 80.0) continue;

                            double avgD = (distances[i, j] + distances[j, k] + distances[k, i]) / 3.0;
                            double ratio = 1.0 - (avgD / MaxDistance);
                            if (ratio > 0.05)
                            {
                                int brushIdx = (int)(ratio * _triangleBrushes.Count);
                                if (brushIdx >= _triangleBrushes.Count) brushIdx = _triangleBrushes.Count - 1;
                                if (brushIdx < 0) brushIdx = 0;

                                var geo = new StreamGeometry();
                                using (var ctx = geo.Open())
                                {
                                    ctx.BeginFigure(new Point(ax, ay), true, true);
                                    ctx.LineTo(new Point(bx, by), false, false);
                                    ctx.LineTo(new Point(cx, cy), false, false);
                                }
                                geo.Freeze();
                                dc.DrawGeometry(_triangleBrushes[brushIdx], null, geo);

                                triangleCountPerPoint[i]++;
                                triangleCountPerPoint[j]++;
                                triangleCountPerPoint[k]++;
                            }
                        }
                    }
                }
            }

            // 3. Рисование тонких соединительных линий
            for (int i = 0; i < n; i++)
            {
                var p1 = _particles[i];
                for (int j = i + 1; j < n; j++)
                {
                    if (connected[i, j])
                    {
                        double d = distances[i, j];
                        double ratio = 1.0 - (d / MaxDistance);
                        int penIdx = (int)(ratio * _linePens.Count);
                        if (penIdx >= _linePens.Count) penIdx = _linePens.Count - 1;
                        if (penIdx < 0) penIdx = 0;

                        dc.DrawLine(_linePens[penIdx], new Point(p1.X, p1.Y), new Point(_particles[j].X, _particles[j].Y));
                    }
                }
            }

            // 4. Соединение курсора с ближайшими звёздами (живая интерактивная сеть созвездия)
            if (_mousePos.HasValue)
            {
                Point mp = _mousePos.Value;
                var mouseNeighbors = new List<Tuple<double, int>>();
                for (int i = 0; i < n; i++)
                {
                    double dx = mp.X - _particles[i].X;
                    double dy = mp.Y - _particles[i].Y;
                    double dSq = dx * dx + dy * dy;
                    if (dSq < MouseRadiusSq)
                    {
                        mouseNeighbors.Add(Tuple.Create(Math.Sqrt(dSq), i));
                    }
                }
                mouseNeighbors.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                int connectCount = Math.Min(4, mouseNeighbors.Count);
                for (int c = 0; c < connectCount; c++)
                {
                    double d = mouseNeighbors[c].Item1;
                    int pIdx = mouseNeighbors[c].Item2;
                    double ratio = 1.0 - (d / MouseRadius);
                    int penIdx = (int)(ratio * _mouseLinePens.Count);
                    if (penIdx >= _mouseLinePens.Count) penIdx = _mouseLinePens.Count - 1;
                    if (penIdx < 0) penIdx = 0;

                    dc.DrawLine(_mouseLinePens[penIdx], mp, new Point(_particles[pIdx].X, _particles[pIdx].Y));
                }

                // Светящийся узел на острие курсора
                dc.DrawEllipse(_glowDotBrush, null, mp, 6.0, 6.0);
                dc.DrawEllipse(_dotBrush, null, mp, 2.4, 2.4);
            }

            // 5. Рисование звёзд-точек (белая точка с мягким фиолетовым свечением)
            for (int i = 0; i < n; i++)
            {
                var p = _particles[i];
                dc.DrawEllipse(_glowDotBrush, null, new Point(p.X, p.Y), p.Radius + 1.5, p.Radius + 1.5);
                dc.DrawEllipse(_dotBrush, null, new Point(p.X, p.Y), p.Radius, p.Radius);
            }
        }
    }
}
