using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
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
}
