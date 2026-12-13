using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ClearCoreApp
{
    public class ScannerWindow : Window
    {
        private AppConfig _config;
        private WindowHelper.ThemePalette _pal;
        private Action<int> _onGamesAdded;
        private List<DetectedGame> _detectedGames = new List<DetectedGame>();
        private StackPanel _cardsPanel;
        private Border _loadingBorder;
        private ScrollViewer _scrollViewer;
        private TextBlock _statsText;
        private TextBlock _selectionSummaryText;
        private Button _btnAddSelected;
        private TextBox _searchBox;

        public ScannerWindow(AppConfig config, Action<int> onGamesAdded)
        {
            _config = config ?? new AppConfig();
            _onGamesAdded = onGamesAdded;

            Title = I18n.CurrentLanguage == "en" ? "🔍 Game Save Scanner • 12,500+ Games" : "🔍 Сканер сохранений игр • База 12 500+ игр";
            Width = 1040;
            Height = 760;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI, sans-serif");
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            _pal = WindowHelper.ApplyWindowTheme(this, _config);

            BuildUI();
            Loaded += (s, e) => StartScanAsync();
        }

        private void BuildUI()
        {
            var mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Filter & Action bar
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 1: Body (Loading or Cards)
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: Bottom action bar

            // ==========================================
            // 0. FILTER & CONTROLS BAR
            // ==========================================
            var filterBorder = new Border
            {
                Background = _pal.SurfaceBgBrush,
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(0, 1, 0, 1),
                Padding = new Thickness(26, 12, 26, 12)
            };

            var filterGrid = new Grid();
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) }); // Search box
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Stats text
            filterGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Quick select buttons

            _searchBox = new TextBox
            {
                Background = _pal.ControlBgBrush,
                Foreground = _pal.TextBrush,
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6),
                FontSize = 13
            };
            _searchBox.TextChanged += (s, e) => FilterCards();
            Grid.SetColumn(_searchBox, 0);
            filterGrid.Children.Add(_searchBox);

            _statsText = new TextBlock
            {
                Text = I18n.CurrentLanguage == "en" ? "Scanning system for games..." : "Поиск игр в системе...",
                FontSize = 13,
                Foreground = _pal.MutedTextBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(20, 0, 0, 0)
            };
            Grid.SetColumn(_statsText, 1);
            filterGrid.Children.Add(_statsText);

            var quickButtonsPanel = new StackPanel { Orientation = Orientation.Horizontal };
            var btnSelectAll = CreateMiniButton(I18n.CurrentLanguage == "en" ? "Select all new" : "Выбрать все новые");
            btnSelectAll.Click += (s, e) => ToggleAllSelection(true);
            quickButtonsPanel.Children.Add(btnSelectAll);

            var btnDeselectAll = CreateMiniButton(I18n.CurrentLanguage == "en" ? "Deselect all" : "Снять выбор");
            btnDeselectAll.Margin = new Thickness(8, 0, 0, 0);
            btnDeselectAll.Click += (s, e) => ToggleAllSelection(false);
            quickButtonsPanel.Children.Add(btnDeselectAll);

            Grid.SetColumn(quickButtonsPanel, 2);
            filterGrid.Children.Add(quickButtonsPanel);

            filterBorder.Child = filterGrid;
            Grid.SetRow(filterBorder, 0);
            mainGrid.Children.Add(filterBorder);

            // ==========================================
            // 2. MAIN BODY (Loading or Cards List)
            // ==========================================
            var bodyGrid = new Grid();

            // 1.1 Loading View
            _loadingBorder = new Border
            {
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var loadStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Orientation = Orientation.Vertical };

            var pBar = new ProgressBar
            {
                IsIndeterminate = true,
                Width = 340,
                Height = 8,
                Foreground = _pal.AccentBrush,
                Background = _pal.TrackBrush,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 16)
            };
            loadStack.Children.Add(pBar);

            var loadText = new TextBlock
            {
                Text = I18n.CurrentLanguage == "en" ? "Scanning drives and registry against 12,500+ games..." : "Сканирование дисков и реестра по базе 12 500+ игр...",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.TextBrush,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            loadStack.Children.Add(loadText);

            var loadSubText = new TextBlock
            {
                Text = I18n.CurrentLanguage == "en" ? "Checking Steam, Epic Games, AppData, and Documents saves..." : "Сверяем сохранения Steam, Epic Games, AppData и других игр...",
                FontSize = 13,
                Foreground = _pal.MutedTextBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0)
            };
            loadStack.Children.Add(loadSubText);

            _loadingBorder.Child = loadStack;
            bodyGrid.Children.Add(_loadingBorder);

            // 2.2 Results List
            _cardsPanel = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(30, 20, 30, 20) };
            _scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _cardsPanel,
                Visibility = Visibility.Collapsed
            };
            bodyGrid.Children.Add(_scrollViewer);

            Grid.SetRow(bodyGrid, 1);
            mainGrid.Children.Add(bodyGrid);

            // ==========================================
            // 2. BOTTOM ACTION BAR
            // ==========================================
            var bottomBorder = new Border
            {
                Background = _pal.SidebarBgBrush,
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 18, 18),
                Padding = new Thickness(26, 14, 26, 16)
            };

            var bottomGrid = new Grid();
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _selectionSummaryText = new TextBlock
            {
                Text = I18n.CurrentLanguage == "en" ? "Selected: 0 games" : "Выбрано: 0 игр",
                FontSize = 14,
                FontWeight = FontWeights.Medium,
                Foreground = _pal.SubtleTextBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_selectionSummaryText, 0);
            bottomGrid.Children.Add(_selectionSummaryText);

            var bottomButtonsPanel = new StackPanel { Orientation = Orientation.Horizontal };

            _btnAddSelected = CreateStyledButton(I18n.CurrentLanguage == "en" ? "➕ Add Selected to ClearCore" : "➕ Добавить выбранные в ClearCore", true, true, 14.5, new CornerRadius(22));
            _btnAddSelected.IsEnabled = false;
            _btnAddSelected.Click += (s, e) => AddSelectedGamesToClearCore();
            bottomButtonsPanel.Children.Add(_btnAddSelected);

            var btnClose = CreateStyledButton(I18n.CurrentLanguage == "en" ? "Close" : "Закрыть", false, false, 14.5, new CornerRadius(22));
            btnClose.Margin = new Thickness(12, 0, 0, 0);
            btnClose.Click += (s, e) => Close();
            bottomButtonsPanel.Children.Add(btnClose);

            Grid.SetColumn(bottomButtonsPanel, 1);
            bottomGrid.Children.Add(bottomButtonsPanel);

            bottomBorder.Child = bottomGrid;
            Grid.SetRow(bottomBorder, 2);
            mainGrid.Children.Add(bottomBorder);

            WindowHelper.WrapAsGlassModal(
                this,
                mainGrid,
                I18n.CurrentLanguage == "en" ? "🔍 Game Save Scanner" : "🔍 Сканер сохранений игр",
                I18n.CurrentLanguage == "en"
                    ? "PCGamingWiki database • 12,500+ supported games • Automatic scan across Steam, libraries, and AppData"
                    : "База данных PCGamingWiki • Более 12 500 поддерживаемых игр • Автоматический поиск в Steam, библиотеках игр и AppData",
                _pal);
        }

        private Button CreateMiniButton(string text)
        {
            var btn = CreateStyledButton(text, false, false, 13.5, new CornerRadius(19));
            btn.Padding = new Thickness(18, 9, 18, 9);
            return btn;
        }

        private Button CreateStyledButton(string text, bool isPrimary, bool isBold, double fontSize, CornerRadius cornerRadius)
        {
            var btn = new Button
            {
                Content = text,
                Background = isPrimary ? _pal.AccentBrush : _pal.ControlBgBrush,
                Foreground = isPrimary ? _pal.AccentOnTextBrush : _pal.TextBrush,
                BorderBrush = isPrimary ? _pal.AccentBorderBrush : _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif"),
                FontSize = fontSize,
                FontWeight = isBold ? FontWeights.Bold : FontWeights.SemiBold,
                Padding = new Thickness(26, 12, 26, 12),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "btnBorder";
            borderFactory.SetValue(Border.CornerRadiusProperty, cornerRadius);
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(cpFactory);

            // Hover Trigger (only when enabled)
            var triggerHover = new MultiTrigger();
            triggerHover.Conditions.Add(new Condition(Button.IsMouseOverProperty, true));
            triggerHover.Conditions.Add(new Condition(Button.IsEnabledProperty, true));
            triggerHover.Setters.Add(new Setter(Border.BackgroundProperty, isPrimary ? _pal.AccentHoverBrush : _pal.ControlHoverBgBrush, "btnBorder"));
            triggerHover.Setters.Add(new Setter(Border.BorderBrushProperty, isPrimary ? _pal.AccentLightBrush : _pal.AccentBorderBrush, "btnBorder"));
            template.Triggers.Add(triggerHover);

            // Disabled Trigger
            var triggerDisabled = new Trigger { Property = Button.IsEnabledProperty, Value = false };
            triggerDisabled.Setters.Add(new Setter(Border.BackgroundProperty, _pal.TrackBrush, "btnBorder"));
            triggerDisabled.Setters.Add(new Setter(Border.BorderBrushProperty, _pal.BorderBrush, "btnBorder"));
            triggerDisabled.Setters.Add(new Setter(Button.ForegroundProperty, _pal.MutedTextBrush));
            template.Triggers.Add(triggerDisabled);

            template.VisualTree = borderFactory;
            btn.Template = template;
            return btn;
        }

        private async void StartScanAsync()
        {
            _loadingBorder.Visibility = Visibility.Visible;
            _scrollViewer.Visibility = Visibility.Collapsed;

            List<DetectedGame> scanned = null;
            await Task.Run(() =>
            {
                scanned = BackupEngine.ScanGames(_config);
            });

            _detectedGames = scanned ?? new List<DetectedGame>();
            _loadingBorder.Visibility = Visibility.Collapsed;
            _scrollViewer.Visibility = Visibility.Visible;

            RenderCards();
            UpdateStats();
        }

        private void RenderCards()
        {
            _cardsPanel.Children.Clear();
            string filter = (_searchBox.Text ?? "").Trim().ToLower();

            foreach (var game in _detectedGames)
            {
                if (!string.IsNullOrEmpty(filter) && !game.name.ToLower().Contains(filter))
                    continue;

                _cardsPanel.Children.Add(CreateGameCard(game));
            }
        }

        private void FilterCards()
        {
            RenderCards();
        }

        private UIElement CreateGameCard(DetectedGame game)
        {
            var border = new Border
            {
                Background = _pal.SurfaceBgBrush,
                BorderBrush = _pal.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 10),
                Opacity = game.alreadyAdded ? 0.72 : 1.0
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Checkbox
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Info

            // CheckBox
            var chk = new CheckBox
            {
                IsChecked = game.isSelected,
                IsEnabled = !game.alreadyAdded,
                ToolTip = I18n.T("ScannerGameChkDesc"),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 0)
            };
            chk.Checked += (s, e) => { game.isSelected = true; UpdateStats(); };
            chk.Unchecked += (s, e) => { game.isSelected = false; UpdateStats(); };
            Grid.SetColumn(chk, 0);
            grid.Children.Add(chk);

            var infoStack = new StackPanel { Orientation = Orientation.Vertical };

            // Title + Badges row
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = game.name,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = _pal.TextBrush,
                VerticalAlignment = VerticalAlignment.Center
            });

            // Size badge
            double mb = game.totalBytes / (1024.0 * 1024.0);
            string sizeStr = mb >= 1.0 ? string.Format("{0:F2} MB", mb) : string.Format("{0:F1} KB", game.totalBytes / 1024.0);
            var sizeBadge = CreateBadge(sizeStr, _pal.ControlBgBrush, _pal.SubtleTextBrush);
            sizeBadge.Margin = new Thickness(10, 0, 0, 0);
            titleRow.Children.Add(sizeBadge);

            // Files count badge
            var filesBadge = CreateBadge(string.Format(I18n.CurrentLanguage == "en" ? "{0} files" : "{0} файлов", game.fileCount), _pal.ControlBgBrush, _pal.MutedTextBrush);
            filesBadge.Margin = new Thickness(8, 0, 0, 0);
            titleRow.Children.Add(filesBadge);

            // Status badge
            if (game.alreadyAdded)
            {
                var addedBadge = CreateBadge(I18n.CurrentLanguage == "en" ? "● Already in backup" : "● Уже в бэкапе", _pal.ControlBgBrush, _pal.MutedTextBrush);
                addedBadge.Margin = new Thickness(8, 0, 0, 0);
                titleRow.Children.Add(addedBadge);
            }
            else
            {
                bool isApp = string.Equals(game.itemType, "App", StringComparison.OrdinalIgnoreCase);
                string badgeTxt = isApp
                    ? (I18n.CurrentLanguage == "en" ? "New app" : "Новая программа")
                    : (I18n.CurrentLanguage == "en" ? "New game" : "Новая игра");
                var newBadge = CreateBadge(badgeTxt, _pal.AccentSoftBrush, _pal.AccentLightBrush);
                newBadge.Margin = new Thickness(8, 0, 0, 0);
                titleRow.Children.Add(newBadge);
            }

            infoStack.Children.Add(titleRow);

            // Paths & Registry preview
            var pathsStack = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 8, 0, 0) };
            foreach (var p in game.paths.Take(3))
            {
                pathsStack.Children.Add(new TextBlock
                {
                    Text = "📁 " + p,
                    FontSize = 12,
                    Foreground = _pal.AccentLightBrush,
                    Margin = new Thickness(0, 1, 0, 1),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }
            if (game.paths.Count > 3)
            {
                pathsStack.Children.Add(new TextBlock
                {
                    Text = string.Format(I18n.CurrentLanguage == "en" ? "   ... and {0} more folders" : "   ... и ещё папок: {0}", game.paths.Count - 3),
                    FontSize = 11,
                    Foreground = _pal.MutedTextBrush
                });
            }

            foreach (var r in game.registryKeys.Take(2))
            {
                pathsStack.Children.Add(new TextBlock
                {
                    Text = "🔑 " + r,
                    FontSize = 12,
                    Foreground = _pal.SubtleTextBrush,
                    Margin = new Thickness(0, 1, 0, 1),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }

            infoStack.Children.Add(pathsStack);

            Grid.SetColumn(infoStack, 1);
            grid.Children.Add(infoStack);

            border.Child = grid;
            return border;
        }

        private Border CreateBadge(string text, Brush bg, Brush fg)
        {
            var b = new Border
            {
                Background = bg,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 3, 9, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            b.Child = new TextBlock
            {
                Text = text,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg
            };
            return b;
        }

        private void ToggleAllSelection(bool select)
        {
            foreach (var g in _detectedGames)
            {
                if (!g.alreadyAdded) g.isSelected = select;
            }
            RenderCards();
            UpdateStats();
        }

        private void UpdateStats()
        {
            int totalFound = _detectedGames.Count;
            long totalBytes = _detectedGames.Sum(x => x.totalBytes);
            double totalMb = totalBytes / (1024.0 * 1024.0);

            int selectedCount = _detectedGames.Count(x => x.isSelected && !x.alreadyAdded);
            long selectedBytes = _detectedGames.Where(x => x.isSelected && !x.alreadyAdded).Sum(x => x.totalBytes);
            double selectedMb = selectedBytes / (1024.0 * 1024.0);

            bool isEn = I18n.CurrentLanguage == "en";
            _statsText.Text = string.Format(
                isEn ? "Games with saves found: {0} ({1:F1} MB) • In backup: {2}" : "Найдено игр с сохранениями: {0} ({1:F1} MB) • В бэкапе: {2}",
                totalFound, totalMb, _detectedGames.Count(x => x.alreadyAdded));

            _selectionSummaryText.Text = string.Format(
                isEn ? "Selected to add: {0} games ({1:F1} MB)" : "Выбрано для добавления: {0} игр ({1:F1} MB)",
                selectedCount, selectedMb);
            _btnAddSelected.Content = string.Format(
                isEn ? "➕ Add Selected to ClearCore ({0})" : "➕ Добавить выбранные в ClearCore ({0})",
                selectedCount);
            _btnAddSelected.IsEnabled = selectedCount > 0;
        }

        private void AddSelectedGamesToClearCore()
        {
            var toAdd = _detectedGames.Where(x => x.isSelected && !x.alreadyAdded).ToList();
            if (toAdd.Count == 0) return;

            int addedCount = 0;
            foreach (var g in toAdd)
            {
                var item = new BackupItem
                {
                    id = g.id,
                    name = g.name,
                    type = string.IsNullOrEmpty(g.itemType) ? "Game" : g.itemType,
                    enabled = true,
                    description = !string.IsNullOrEmpty(g.description)
                        ? g.description
                        : (I18n.CurrentLanguage == "en" ? "Auto-detected via PCGamingWiki database" : "Автоматически найдено через базу PCGamingWiki"),
                    paths = g.paths,
                    registryKeys = g.registryKeys,
                    lastSize = g.totalBytes,
                    lastBackup = I18n.CurrentLanguage == "en" ? "Pending backup" : "Ожидает бэкапа"
                };

                _config.items.Add(item);
                addedCount++;
            }

            BackupEngine.SaveConfig(_config);

            if (_onGamesAdded != null)
            {
                _onGamesAdded(addedCount);
            }

            Close();
        }
    }
}
