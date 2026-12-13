using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ClearCoreApp
{
    public class ModernInfoDialog : Window
    {
        private AppConfig _config;
        private WindowHelper.ThemePalette _pal;

        public static void Show(Window owner, string title, string rawContent, AppConfig config)
        {
            var dlg = new ModernInfoDialog(owner, title, rawContent, config);
            dlg.ShowDialog();
        }

        public ModernInfoDialog(Window owner, string title, string rawContent, AppConfig config)
        {
            _config = config;
            if (owner != null) Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            Title = title;
            Width = 640;
            SizeToContent = SizeToContent.Height;
            ShowInTaskbar = false;

            _pal = WindowHelper.ApplyWindowTheme(this, _config);
            bool isLight = _pal.IsLight;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI, sans-serif");
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            // Main Root Grid
            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Content (dynamic height)
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Bottom Bar

            // ----------------------------------------------------
            // ROW 0: Content with Auto-Size & Smooth Scrollbar
            // ----------------------------------------------------
            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 540, // Prevents window from exceeding screen when text is long
                Padding = new Thickness(24, 6, 24, 14)
            };

            var contentStack = new StackPanel { Orientation = Orientation.Vertical };
            BuildContentCards(contentStack, rawContent, isLight);
            scrollViewer.Content = contentStack;

            Grid.SetRow(scrollViewer, 0);
            rootGrid.Children.Add(scrollViewer);

            // ----------------------------------------------------
            // ROW 1: Bottom Sticky Action Bar with Styled Button
            // ----------------------------------------------------
            var bottomBar = new Border
            {
                Padding = new Thickness(24, 14, 24, 16),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 18, 18),
                Background = _pal.SidebarBgBrush,
                BorderBrush = _pal.BorderBrush
            };

            var closeBtn = CreateDialogButton(I18n.CurrentLanguage == "en" ? "Got it" : "Понятно", _pal);
            closeBtn.HorizontalAlignment = HorizontalAlignment.Center;
            closeBtn.IsDefault = true;
            closeBtn.Click += (s, e) => Close();

            bottomBar.Child = closeBtn;
            Grid.SetRow(bottomBar, 1);
            rootGrid.Children.Add(bottomBar);

            WindowHelper.WrapAsGlassModal(
                this,
                rootGrid,
                title,
                I18n.CurrentLanguage == "en" ? "Reference guide & parameters overview" : "Справочное руководство и описание параметров",
                _pal);
        }

        private static Button CreateDialogButton(string text, WindowHelper.ThemePalette pal)
        {
            var btn = new Button
            {
                Content = text,
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(1),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(28, 9, 28, 9),
                Height = 38,
                MinWidth = 130,
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "btnBorder";
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));

            var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(cpFactory);

            var triggerHover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            triggerHover.Setters.Add(new Setter(Border.BackgroundProperty, pal.ControlHoverBgBrush, "btnBorder"));
            triggerHover.Setters.Add(new Setter(Border.BorderBrushProperty, pal.AccentBorderBrush, "btnBorder"));
            template.Triggers.Add(triggerHover);

            var triggerPressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
            triggerPressed.Setters.Add(new Setter(Border.BackgroundProperty, pal.AccentSoftBrush, "btnBorder"));
            template.Triggers.Add(triggerPressed);

            template.VisualTree = borderFactory;
            btn.Template = template;
            return btn;
        }

        private void BuildContentCards(StackPanel parent, string rawContent, bool isLight)
        {
            if (string.IsNullOrEmpty(rawContent)) return;

            string text = rawContent.Replace("\r\n", "\n").Trim();

            // Check if text has numbered items like "1. Title:\n..."
            var itemMatches = Regex.Matches(text, @"(?m)^(?<num>\d+)\.\s*(?<title>[^\n:]+):?(?<bodycontent>(?:(?!^\d+\.).|\n)*)");

            if (itemMatches.Count > 0)
            {
                // Find if there is intro text before the first match
                int firstIndex = itemMatches[0].Index;
                if (firstIndex > 0)
                {
                    string intro = text.Substring(0, firstIndex).Trim();
                    if (!string.IsNullOrEmpty(intro))
                    {
                        var introCard = CreateIntroCard(intro, isLight);
                        parent.Children.Add(introCard);
                    }
                }

                foreach (Match m in itemMatches)
                {
                    string num = m.Groups["num"].Value.Trim();
                    string secTitle = m.Groups["title"].Value.Trim();
                    string secBody = m.Groups["bodycontent"].Value.Trim();

                    var card = CreateNumberedSectionCard(num, secTitle, secBody, isLight);
                    parent.Children.Add(card);
                }
            }
            else
            {
                // Standard text without numbering: split by double newlines into friendly cards
                string[] paragraphs = text.Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in paragraphs)
                {
                    var card = CreateNarrativeCard(p.Trim(), isLight);
                    parent.Children.Add(card);
                }
            }
        }

        private Border CreateIntroCard(string introText, bool isLight)
        {
            var card = new Border
            {
                Margin = new Thickness(0, 0, 0, 14),
                Padding = new Thickness(16, 12, 16, 12),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Background = _pal.AccentSoftBrush,
                BorderBrush = _pal.AccentBorderBrush
            };

            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var iconTb = new TextBlock
            {
                Text = "💡",
                FontSize = 15,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            sp.Children.Add(iconTb);

            var textTb = new TextBlock
            {
                Text = introText.TrimEnd(':').Trim(),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.AccentLightBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            sp.Children.Add(textTb);

            card.Child = sp;
            return card;
        }

        private Border CreateNumberedSectionCard(string num, string secTitle, string secBody, bool isLight)
        {
            var card = new Border
            {
                Margin = new Thickness(0, 0, 0, 12),
                Padding = new Thickness(18, 16, 18, 16),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Background = _pal.SurfaceBgBrush,
                BorderBrush = _pal.BorderBrush
            };

            var stack = new StackPanel();

            // Header Row: [Badge 01] Section Title
            var headerDock = new DockPanel();
            
            // Badge (e.g. "01")
            var badgeBorder = new Border
            {
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 12, 0),
                BorderThickness = new Thickness(1),
                Background = _pal.AccentSoftBrush,
                BorderBrush = _pal.AccentBorderBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            var badgeText = new TextBlock
            {
                Text = num.Length == 1 ? "0" + num : num,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = _pal.AccentLightBrush
            };
            badgeBorder.Child = badgeText;
            DockPanel.SetDock(badgeBorder, Dock.Left);
            headerDock.Children.Add(badgeBorder);

            var titleTb = new TextBlock
            {
                Text = secTitle,
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                Foreground = _pal.TextBrush,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            headerDock.Children.Add(titleTb);
            stack.Children.Add(headerDock);

            // Parse secBody for paragraphs and bullets
            var lines = secBody.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            var generalTextLines = new List<string>();
            var bulletLines = new List<string>();

            foreach (var l in lines)
            {
                string tr = l.Trim();
                if (tr.StartsWith("•") || tr.StartsWith("-") || tr.StartsWith("*"))
                {
                    bulletLines.Add(tr.TrimStart('•', '-', '*', ' '));
                }
                else
                {
                    generalTextLines.Add(tr);
                }
            }

            if (generalTextLines.Count > 0)
            {
                var bodyTb = new TextBlock
                {
                    Text = string.Join(" ", generalTextLines.ToArray()),
                    FontSize = 14.0,
                    LineHeight = 22,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 10, 0, 0),
                    Foreground = _pal.SubtleTextBrush
                };
                stack.Children.Add(bodyTb);
            }

            if (bulletLines.Count > 0)
            {
                var bulletsPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                foreach (var bullet in bulletLines)
                {
                    var bulletRow = CreateBulletRow(bullet, isLight);
                    bulletsPanel.Children.Add(bulletRow);
                }
                stack.Children.Add(bulletsPanel);
            }

            card.Child = stack;
            return card;
        }

        private Border CreateBulletRow(string bulletText, bool isLight)
        {
            var rowBorder = new Border
            {
                Margin = new Thickness(0, 0, 0, 8),
                Padding = new Thickness(12, 9, 12, 9),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Background = _pal.ControlBgBrush,
                BorderBrush = _pal.BorderBrush
            };

            var tb = new TextBlock
            {
                FontSize = 13.5,
                LineHeight = 21,
                TextWrapping = TextWrapping.Wrap
            };

            // Check for delimiter: " — " or " – " or ": "
            int delimIndex = -1;
            int delimLength = 0;
            string[] delims = new[] { " — ", " – ", ": " };
            foreach (var d in delims)
            {
                int idx = bulletText.IndexOf(d, StringComparison.Ordinal);
                if (idx > 0 && (delimIndex == -1 || idx < delimIndex))
                {
                    delimIndex = idx;
                    delimLength = d.Length;
                }
            }

            if (delimIndex > 0)
            {
                string key = bulletText.Substring(0, delimIndex).Trim();
                string val = bulletText.Substring(delimIndex + delimLength).Trim();

                // Bold accented key
                var keyRun = new Run("▸ " + key + " ")
                {
                    FontWeight = FontWeights.Bold,
                    Foreground = _pal.AccentLightBrush
                };
                tb.Inlines.Add(keyRun);

                // Normal val
                var valRun = new Run("— " + val)
                {
                    Foreground = _pal.SubtleTextBrush
                };
                tb.Inlines.Add(valRun);
            }
            else
            {
                var bulletRun = new Run("● ")
                {
                    FontWeight = FontWeights.Bold,
                    Foreground = _pal.AccentLightBrush
                };
                tb.Inlines.Add(bulletRun);

                var textRun = new Run(bulletText)
                {
                    Foreground = _pal.SubtleTextBrush
                };
                tb.Inlines.Add(textRun);
            }

            rowBorder.Child = tb;
            return rowBorder;
        }

        private Border CreateNarrativeCard(string paragraph, bool isLight)
        {
            var card = new Border
            {
                Margin = new Thickness(0, 0, 0, 10),
                Padding = new Thickness(18, 16, 18, 16),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Background = _pal.SurfaceBgBrush,
                BorderBrush = _pal.BorderBrush
            };

            var tb = new TextBlock
            {
                Text = paragraph,
                FontSize = 14.5,
                LineHeight = 23,
                TextWrapping = TextWrapping.Wrap,
                Foreground = _pal.TextBrush
            };
            card.Child = tb;
            return card;
        }
    }

    public class ModernAlertDialog : Window
    {
        public bool Confirmed { get; private set; }

        public static void ShowInfo(Window owner, string title, string message, AppConfig config)
        {
            var dlg = new ModernAlertDialog(owner, title, message, config, false);
            dlg.ShowDialog();
        }

        public static bool ShowConfirm(Window owner, string title, string message, AppConfig config)
        {
            var dlg = new ModernAlertDialog(owner, title, message, config, true);
            dlg.ShowDialog();
            return dlg.Confirmed;
        }

        public ModernAlertDialog(Window owner, string title, string message, AppConfig config, bool isConfirm)
        {
            if (owner != null) Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Title = title;
            Width = 460;
            SizeToContent = SizeToContent.Height;
            ShowInTaskbar = false;

            var pal = WindowHelper.ApplyWindowTheme(this, config);
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI, sans-serif");
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var card = new Border
            {
                Margin = new Thickness(22, 6, 22, 16),
                Padding = new Thickness(18, 16, 18, 16),
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Background = pal.SurfaceBgBrush,
                BorderBrush = pal.BorderBrush
            };

            var rowPanel = new DockPanel();
            var iconBadge = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(19),
                Background = pal.AccentSoftBrush,
                BorderBrush = pal.AccentBorderBrush,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 14, 0)
            };
            var iconTxt = new TextBlock
            {
                Text = isConfirm ? "?" : "✓",
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = pal.AccentLightBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBadge.Child = iconTxt;
            DockPanel.SetDock(iconBadge, Dock.Left);
            rowPanel.Children.Add(iconBadge);

            var msgText = new TextBlock
            {
                Text = message ?? "",
                FontSize = 14,
                LineHeight = 21,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = pal.TextBrush
            };
            rowPanel.Children.Add(msgText);
            card.Child = rowPanel;

            Grid.SetRow(card, 0);
            rootGrid.Children.Add(card);

            var bottomBar = new Border
            {
                Padding = new Thickness(22, 14, 22, 16),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 18, 18),
                Background = pal.SidebarBgBrush,
                BorderBrush = pal.BorderBrush
            };

            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            if (isConfirm)
            {
                var cancelBtn = CreateThemedBtn(I18n.T("BtnCancel"), false, pal);
                cancelBtn.Margin = new Thickness(0, 0, 10, 0);
                cancelBtn.IsCancel = true;
                cancelBtn.Click += (s, e) => { Confirmed = false; Close(); };
                btnRow.Children.Add(cancelBtn);
            }

            string okText = isConfirm
                ? (I18n.CurrentLanguage == "en" ? "Yes" : "Да")
                : (I18n.CurrentLanguage == "en" ? "Got it" : "Понятно");
            var okBtn = CreateThemedBtn(okText, true, pal);
            okBtn.IsDefault = true;
            okBtn.Click += (s, e) => { Confirmed = true; Close(); };
            btnRow.Children.Add(okBtn);

            bottomBar.Child = btnRow;
            Grid.SetRow(bottomBar, 1);
            rootGrid.Children.Add(bottomBar);

            WindowHelper.WrapAsGlassModal(
                this,
                rootGrid,
                title,
                isConfirm
                    ? (I18n.CurrentLanguage == "en" ? "Confirmation" : "Подтверждение действия")
                    : (I18n.CurrentLanguage == "en" ? "Operation status" : "Статус операции"),
                pal);
        }

        private static Button CreateThemedBtn(string text, bool isPrimary, WindowHelper.ThemePalette pal)
        {
            var btn = new Button
            {
                Content = text,
                Background = isPrimary ? pal.AccentBrush : pal.ControlBgBrush,
                Foreground = isPrimary ? pal.AccentOnTextBrush : pal.TextBrush,
                BorderBrush = isPrimary ? pal.AccentBorderBrush : pal.BorderBrush,
                BorderThickness = new Thickness(1),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(22, 8, 22, 8),
                Height = 36,
                MinWidth = 104,
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };
            var tpl = new ControlTemplate(typeof(Button));
            var b = new FrameworkElementFactory(typeof(Border));
            b.Name = "btnB";
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            b.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            b.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            b.AppendChild(cp);
            tpl.VisualTree = b;

            var hoverTrig = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            hoverTrig.Setters.Add(new Setter(Border.BackgroundProperty, isPrimary ? pal.AccentHoverBrush : pal.ControlHoverBgBrush, "btnB"));
            tpl.Triggers.Add(hoverTrig);

            btn.Template = tpl;
            return btn;
        }
    }

    public class ModernColorPickerWindow : Window
    {
        private WindowHelper.ThemePalette _pal;
        private double _hue; // 0..360
        private double _sat; // 0..1
        private double _val; // 0..1
        private bool _suppressHexEvent;
        private bool _draggingSv;
        private bool _draggingHue;

        private const int SvWidth = 316;
        private const int SvHeight = 166;
        private Image _svImage;
        private WriteableBitmap _svBitmap;
        private Ellipse _svThumb;
        private Canvas _svOverlay;

        private Border _hueTrack;
        private Border _hueThumb;
        private Canvas _hueOverlay;

        private Border _previewSwatch;
        private TextBox _hexInput;
        private TextBlock _rgbInfoText;

        public Color SelectedColor { get; private set; }
        public bool DialogConfirmed { get; private set; }

        public static Color? PickColor(Window owner, Color initial, AppConfig config)
        {
            var dlg = new ModernColorPickerWindow(owner, initial, config);
            dlg.ShowDialog();
            return dlg.DialogConfirmed ? (Color?)dlg.SelectedColor : null;
        }

        public ModernColorPickerWindow(Window owner, Color initial, AppConfig config)
        {
            if (owner != null) Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SelectedColor = initial;
            RgbToHsv(initial, out _hue, out _sat, out _val);

            Title = I18n.T("ColorPickerTitle");
            Width = 396;
            SizeToContent = SizeToContent.Height;
            ShowInTaskbar = false;

            _pal = WindowHelper.ApplyWindowTheme(this, config);
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI, sans-serif");
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var contentStack = new StackPanel
            {
                Margin = new Thickness(22, 4, 22, 16)
            };

            // 1. 2D Saturation/Value Picker Card
            var svHost = new Border
            {
                Width = SvWidth,
                Height = SvHeight,
                CornerRadius = new CornerRadius(12),
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                Cursor = Cursors.Cross,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var svGrid = new Grid { Width = SvWidth, Height = SvHeight };
            _svBitmap = new WriteableBitmap(SvWidth, SvHeight, 96, 96, PixelFormats.Bgra32, null);
            _svImage = new Image
            {
                Source = _svBitmap,
                Width = SvWidth,
                Height = SvHeight,
                Stretch = Stretch.Fill
            };
            svGrid.Children.Add(_svImage);

            _svOverlay = new Canvas { Width = SvWidth, Height = SvHeight, Background = Brushes.Transparent };
            _svThumb = new Ellipse
            {
                Width = 14,
                Height = 14,
                Stroke = Brushes.White,
                StrokeThickness = 2.2,
                Fill = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)),
                IsHitTestVisible = false
            };
            _svOverlay.Children.Add(_svThumb);
            svGrid.Children.Add(_svOverlay);
            svHost.Child = svGrid;

            _svOverlay.MouseLeftButtonDown += (s, e) =>
            {
                _draggingSv = true;
                _svOverlay.CaptureMouse();
                UpdateSvFromPoint(e.GetPosition(_svOverlay));
            };
            _svOverlay.MouseMove += (s, e) =>
            {
                if (_draggingSv && e.LeftButton == MouseButtonState.Pressed)
                    UpdateSvFromPoint(e.GetPosition(_svOverlay));
            };
            _svOverlay.MouseLeftButtonUp += (s, e) =>
            {
                if (_draggingSv)
                {
                    _draggingSv = false;
                    _svOverlay.ReleaseMouseCapture();
                }
            };
            contentStack.Children.Add(svHost);

            // 2. Hue Spectrum Slider
            var hueGrid = new Grid
            {
                Width = SvWidth,
                Height = 22,
                Margin = new Thickness(0, 14, 0, 14),
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand
            };
            var hueBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
            hueBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 0), 0.00));
            hueBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 255, 0), 0.17));
            hueBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 255, 0), 0.33));
            hueBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 255, 255), 0.50));
            hueBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 0, 255), 0.67));
            hueBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 255), 0.83));
            hueBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 0, 0), 1.00));

            _hueTrack = new Border
            {
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = hueBrush,
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center
            };
            hueGrid.Children.Add(_hueTrack);

            _hueOverlay = new Canvas { Width = SvWidth, Height = 22, Background = Brushes.Transparent };
            _hueThumb = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = Brushes.White,
                BorderBrush = _pal.WindowBgBrush,
                BorderThickness = new Thickness(2.5),
                IsHitTestVisible = false
            };
            _hueOverlay.Children.Add(_hueThumb);
            hueGrid.Children.Add(_hueOverlay);

            _hueOverlay.MouseLeftButtonDown += (s, e) =>
            {
                _draggingHue = true;
                _hueOverlay.CaptureMouse();
                UpdateHueFromPoint(e.GetPosition(_hueOverlay));
            };
            _hueOverlay.MouseMove += (s, e) =>
            {
                if (_draggingHue && e.LeftButton == MouseButtonState.Pressed)
                    UpdateHueFromPoint(e.GetPosition(_hueOverlay));
            };
            _hueOverlay.MouseLeftButtonUp += (s, e) =>
            {
                if (_draggingHue)
                {
                    _draggingHue = false;
                    _hueOverlay.ReleaseMouseCapture();
                }
            };
            contentStack.Children.Add(hueGrid);

            // 3. HEX Input + Preview Swatch Card
            var infoCard = new Border
            {
                Width = SvWidth,
                Padding = new Thickness(12, 10, 12, 10),
                CornerRadius = new CornerRadius(12),
                Background = _pal.SurfaceBgBrush,
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var infoDock = new DockPanel();

            _previewSwatch = new Border
            {
                Width = 38,
                Height = 32,
                CornerRadius = new CornerRadius(8),
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0)
            };
            DockPanel.SetDock(_previewSwatch, Dock.Left);
            infoDock.Children.Add(_previewSwatch);

            _rgbInfoText = new TextBlock
            {
                FontSize = 11.5,
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                Foreground = _pal.MutedTextBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            DockPanel.SetDock(_rgbInfoText, Dock.Right);
            infoDock.Children.Add(_rgbInfoText);

            var hexBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = _pal.ControlBgBrush,
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 4, 8, 4),
                VerticalAlignment = VerticalAlignment.Center
            };
            _hexInput = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = _pal.TextBrush,
                CaretBrush = _pal.AccentLightBrush,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                MaxLength = 7,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _hexInput.TextChanged += (s, e) =>
            {
                if (_suppressHexEvent) return;
                string raw = (_hexInput.Text ?? "").Trim();
                if (!raw.StartsWith("#")) raw = "#" + raw;
                if (Regex.IsMatch(raw, "^#[0-9A-Fa-f]{6}$"))
                {
                    Color parsed = AppearanceHelper.ParseHexColor(raw, SelectedColor);
                    SelectedColor = parsed;
                    RgbToHsv(parsed, out _hue, out _sat, out _val);
                    RenderSvBitmap();
                    SyncVisuals(false);
                }
            };
            hexBorder.Child = _hexInput;
            infoDock.Children.Add(hexBorder);
            infoCard.Child = infoDock;
            contentStack.Children.Add(infoCard);

            // 4. Quick Curated Swatches (2 rows x 8)
            string[] quickHex = new string[]
            {
                "#818CF8", "#60A5FA", "#38BDF8", "#2DD4BF", "#34D399", "#84CC16", "#FACC15", "#FB923C",
                "#F43F5E", "#EC4899", "#A855F7", "#F9A8D4", "#FFFFFF", "#94A3B8", "#1E293B", "#0F1117"
            };
            var swatchWrap = new WrapPanel
            {
                Width = SvWidth,
                Margin = new Thickness(0, 14, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            foreach (string hx in quickHex)
            {
                Color qc = AppearanceHelper.ParseHexColor(hx, Colors.White);
                var dotBtn = new Button
                {
                    Width = 31,
                    Height = 26,
                    Margin = new Thickness(4),
                    Background = new SolidColorBrush(qc),
                    BorderBrush = _pal.BorderBrush,
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    ToolTip = hx,
                    FocusVisualStyle = null
                };
                var dtpl = new ControlTemplate(typeof(Button));
                var db = new FrameworkElementFactory(typeof(Border));
                db.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
                db.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
                db.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
                db.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
                dtpl.VisualTree = db;
                dotBtn.Template = dtpl;
                Color captured = qc;
                dotBtn.Click += (s, e) =>
                {
                    SelectedColor = captured;
                    RgbToHsv(captured, out _hue, out _sat, out _val);
                    RenderSvBitmap();
                    SyncVisuals(true);
                };
                swatchWrap.Children.Add(dotBtn);
            }
            contentStack.Children.Add(swatchWrap);

            Grid.SetRow(contentStack, 0);
            rootGrid.Children.Add(contentStack);

            // Bottom Action Bar
            var bottomBar = new Border
            {
                Padding = new Thickness(22, 13, 22, 15),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 18, 18),
                Background = _pal.SidebarBgBrush,
                BorderBrush = _pal.BorderBrush
            };
            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var cancelBtn = CreatePickerBtn(I18n.T("BtnCancel"), false);
            cancelBtn.Margin = new Thickness(0, 0, 10, 0);
            cancelBtn.IsCancel = true;
            cancelBtn.Click += (s, e) => { DialogConfirmed = false; Close(); };
            btnRow.Children.Add(cancelBtn);

            var applyBtn = CreatePickerBtn(I18n.T("BtnApplyColor"), true);
            applyBtn.IsDefault = true;
            applyBtn.Click += (s, e) => { DialogConfirmed = true; Close(); };
            btnRow.Children.Add(applyBtn);

            bottomBar.Child = btnRow;
            Grid.SetRow(bottomBar, 1);
            rootGrid.Children.Add(bottomBar);

            RenderSvBitmap();
            SyncVisuals(true);

            WindowHelper.WrapAsGlassModal(
                this,
                rootGrid,
                I18n.T("ColorPickerTitle"),
                I18n.T("ColorPickerSubtitle"),
                _pal);
        }

        private Button CreatePickerBtn(string text, bool isPrimary)
        {
            var btn = new Button
            {
                Content = text,
                Background = isPrimary ? _pal.AccentBrush : _pal.ControlBgBrush,
                Foreground = isPrimary ? _pal.AccentOnTextBrush : _pal.TextBrush,
                BorderBrush = isPrimary ? _pal.AccentBorderBrush : _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(20, 8, 20, 8),
                Height = 36,
                MinWidth = 104,
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };
            var tpl = new ControlTemplate(typeof(Button));
            var b = new FrameworkElementFactory(typeof(Border));
            b.Name = "pBtn";
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            b.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            b.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            b.AppendChild(cp);
            tpl.VisualTree = b;

            var ht = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            ht.Setters.Add(new Setter(Border.BackgroundProperty, isPrimary ? _pal.AccentHoverBrush : _pal.ControlHoverBgBrush, "pBtn"));
            tpl.Triggers.Add(ht);
            btn.Template = tpl;
            return btn;
        }

        private void UpdateSvFromPoint(Point pt)
        {
            double x = Math.Max(0, Math.Min(SvWidth, pt.X));
            double y = Math.Max(0, Math.Min(SvHeight, pt.Y));
            _sat = x / SvWidth;
            _val = 1.0 - (y / SvHeight);
            SelectedColor = HsvToRgb(_hue, _sat, _val);
            SyncVisuals(true);
        }

        private void UpdateHueFromPoint(Point pt)
        {
            double x = Math.Max(0, Math.Min(SvWidth, pt.X));
            _hue = (x / SvWidth) * 360.0;
            if (_hue >= 360.0) _hue = 359.9;
            SelectedColor = HsvToRgb(_hue, _sat, _val);
            RenderSvBitmap();
            SyncVisuals(true);
        }

        private void SyncVisuals(bool updateHexBox)
        {
            if (_svThumb != null)
            {
                Canvas.SetLeft(_svThumb, _sat * SvWidth - 7);
                Canvas.SetTop(_svThumb, (1.0 - _val) * SvHeight - 7);
            }
            if (_hueThumb != null)
            {
                double hx = (_hue / 360.0) * (SvWidth - 18);
                Canvas.SetLeft(_hueThumb, Math.Max(0, Math.Min(SvWidth - 18, hx)));
                Canvas.SetTop(_hueThumb, 2);
            }
            if (_previewSwatch != null)
                _previewSwatch.Background = new SolidColorBrush(SelectedColor);
            if (_rgbInfoText != null)
                _rgbInfoText.Text = string.Format("{0},{1},{2}", SelectedColor.R, SelectedColor.G, SelectedColor.B);
            if (updateHexBox && _hexInput != null)
            {
                _suppressHexEvent = true;
                _hexInput.Text = string.Format("#{0:X2}{1:X2}{2:X2}", SelectedColor.R, SelectedColor.G, SelectedColor.B);
                _suppressHexEvent = false;
            }
        }

        private void RenderSvBitmap()
        {
            if (_svBitmap == null) return;
            byte[] pixels = new byte[SvWidth * SvHeight * 4];
            Color hueCol = HsvToRgb(_hue, 1.0, 1.0);
            for (int y = 0; y < SvHeight; y++)
            {
                double v = 1.0 - (double)y / (SvHeight - 1);
                for (int x = 0; x < SvWidth; x++)
                {
                    double s = (double)x / (SvWidth - 1);
                    double rTop = 255.0 * (1.0 - s) + hueCol.R * s;
                    double gTop = 255.0 * (1.0 - s) + hueCol.G * s;
                    double bTop = 255.0 * (1.0 - s) + hueCol.B * s;
                    int idx = (y * SvWidth + x) * 4;
                    pixels[idx + 0] = (byte)Math.Round(bTop * v);
                    pixels[idx + 1] = (byte)Math.Round(gTop * v);
                    pixels[idx + 2] = (byte)Math.Round(rTop * v);
                    pixels[idx + 3] = 255;
                }
            }
            _svBitmap.WritePixels(new Int32Rect(0, 0, SvWidth, SvHeight), pixels, SvWidth * 4, 0);
        }

        private static Color HsvToRgb(double h, double s, double v)
        {
            double c = v * s;
            double x = c * (1.0 - Math.Abs(((h / 60.0) % 2.0) - 1.0));
            double m = v - c;
            double r1 = 0, g1 = 0, b1 = 0;
            if (h < 60) { r1 = c; g1 = x; }
            else if (h < 120) { r1 = x; g1 = c; }
            else if (h < 180) { g1 = c; b1 = x; }
            else if (h < 240) { g1 = x; b1 = c; }
            else if (h < 300) { r1 = x; b1 = c; }
            else { r1 = c; b1 = x; }
            return Color.FromRgb(
                (byte)Math.Max(0, Math.Min(255, Math.Round((r1 + m) * 255.0))),
                (byte)Math.Max(0, Math.Min(255, Math.Round((g1 + m) * 255.0))),
                (byte)Math.Max(0, Math.Min(255, Math.Round((b1 + m) * 255.0))));
        }

        private static void RgbToHsv(Color col, out double h, out double s, out double v)
        {
            double r = col.R / 255.0, g = col.G / 255.0, b = col.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;
            v = max;
            s = max <= 0.0001 ? 0.0 : delta / max;
            if (delta <= 0.0001) h = 0.0;
            else if (max == r) h = 60.0 * (((g - b) / delta) % 6.0);
            else if (max == g) h = 60.0 * (((b - r) / delta) + 2.0);
            else h = 60.0 * (((r - g) / delta) + 4.0);
            if (h < 0) h += 360.0;
        }
    }
}
