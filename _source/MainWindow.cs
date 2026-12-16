using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Threading.Tasks;
using System.Windows.Threading;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Image = System.Windows.Controls.Image;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = System.Windows.Forms.OpenFileDialog;
using Orientation = System.Windows.Controls.Orientation;
using Panel = System.Windows.Controls.Panel;
using ProgressBar = System.Windows.Controls.ProgressBar;
using Rectangle = System.Windows.Shapes.Rectangle;
using TextBox = System.Windows.Controls.TextBox;
using Cursors = System.Windows.Input.Cursors;

namespace ClearCoreApp
{
    public class MainWindow : Window
    {
        private AppConfig _config;

        // Views
        private Grid _backupView;
        private Grid _otherView;
        private string _activeTab = "BACKUP";

        // Navigation tab buttons
        private Button _tabBtnScanner;
        private Button _tabBtnAddProgram;
        private Button _btnBackupNow;
        private Button _tabBtnRestore;
        private Button _btnOpenStorage;
        private Button _tabBtnOther;
        private Button _btnTelegram;
        private Button _btnGitHub;

        // Header controls
        private TextBlock _itemsCountText;
        private StackPanel _statsBox;
        private TextBlock _lastBackupText;
        private ProgressBar _progressBar;
        private TextBlock _actionStatusText;

        // Backup View controls
        private StackPanel _cardsPanel;
        private ColumnDefinition _backupCenterCol;
        private bool _isTwoColumnLayout;
        private Button _btnFilterAll;
        private Button _btnFilterGames;
        private Button _btnFilterApps;
        private string _currentFilter = "ALL";

        // Other View (Settings) controls
        private ConstellationCanvas _bgCanvas;
        private System.Windows.Media.Effects.BlurEffect _bgBackdropBlurEffect;
        private Grid _wallpaperLayer;
        private Image _wallpaperImage;
        private System.Windows.Media.Effects.BlurEffect _wallpaperBlurEffect;
        private Rectangle _wallpaperFadeRect;
        private System.Windows.Media.Imaging.BitmapImage _wallpaperBitmap;
        private string _loadedWallpaperKey = "";
        private int _wallpaperLoadSeq = 0;

        // 2-Tab Settings Modal & Appearance Controls
        private Border _settingsModalCard;
        private Border _settingsSidebarBorder;
        private Button _settingsNavGeneral;
        private Button _settingsNavAppearance;
        private TextBlock _settingsRightTitle;
        private TextBlock _settingsRightSubtitle;
        private ScrollViewer _generalSettingsScroll;
        private ScrollViewer _appearanceSettingsScroll;
        private Grid _generalLayoutHost;
        private Grid _appearanceLayoutHost;
        private List<FrameworkElement> _generalSectionCards = new List<FrameworkElement>();
        private List<FrameworkElement> _appearanceSectionCards = new List<FrameworkElement>();
        private DockPanel _appearanceWallpaperHeader;
        private bool _isSettingsTwoColumnLayout;
        private string _activeSettingsSection = "GENERAL";
        private bool _suppressAppearanceEvents = false;
        private DispatcherTimer _configSaveTimer;
        private DispatcherTimer _contrastThemeTimer;
        private DispatcherTimer _wallpaperUpdateTimer;
        private DispatcherTimer _rcloneCheckTimer;
        private int _rcloneCheckSeq = 0;
        private bool _suppressFormatEvent = false;
        private HwndSource _hwndSource;
        private bool _shutdownHookAttached = false;
        private int _shutdownBackupRunning = 0;
        private DateTime _lastShutdownBackupUtc = DateTime.MinValue;
        private bool _taskSyncInProgress = false;

        private void ScheduleConfigSave()
        {
            if (_configSaveTimer == null)
            {
                _configSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                _configSaveTimer.Tick += (s, e) =>
                {
                    _configSaveTimer.Stop();
                    if (_config != null) BackupEngine.SaveConfig(_config);
                };
            }
            _configSaveTimer.Stop();
            _configSaveTimer.Start();
        }

        private void ScheduleContrastApply()
        {
            if (_contrastThemeTimer == null)
            {
                _contrastThemeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
                _contrastThemeTimer.Tick += (s, e) =>
                {
                    _contrastThemeTimer.Stop();
                    if (_config != null) ApplyTheme(_config.theme);
                };
            }
            if (!_contrastThemeTimer.IsEnabled)
                _contrastThemeTimer.Start();
        }

        private void ScheduleWallpaperUpdate()
        {
            if (_wallpaperUpdateTimer == null)
            {
                _wallpaperUpdateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
                _wallpaperUpdateTimer.Tick += (s, e) =>
                {
                    _wallpaperUpdateTimer.Stop();
                    UpdateWallpaperDisplay();
                };
            }
            if (!_wallpaperUpdateTimer.IsEnabled)
                _wallpaperUpdateTimer.Start();
        }

        private Button _modeLightBtn;
        private Button _modeDarkBtn;
        private Button _modeSystemBtn;
        private ComboBox _themePresetCombo;
        private TextBlock _themeCustomNameText;
        private TextBlock _cleanDaylightHintText;
        private Button _accentSwatchBtn;
        private Button _bgSwatchBtn;
        private Button _textSwatchBtn;
        private Slider _contrastSlider;
        private TextBlock _contrastValText;
        private Border _contrastValBadge;
        private ComboBox _glassStyleCombo;
        private CheckBox _animBgToggleChk;
        private Button _constellationSwatchBtn;

        private Button _btnChooseWallpaper;
        private Button _btnRemoveWallpaper;
        private Border _previewMainCard;
        private Border _previewSettingsCard;
        private Image _previewMainImg;
        private Image _previewSettingsImg;
        private System.Windows.Media.Effects.BlurEffect _previewMainBlur;
        private System.Windows.Media.Effects.BlurEffect _previewSettingsBlur;
        private Rectangle _previewMainFade;
        private Rectangle _previewSettingsFade;
        private Border _previewMainPill;
        private TextBlock _previewMainText;
        private TextBlock _previewSettingsText;
        private ComboBox _wpShowOnCombo;
        private ComboBox _wpEffectCombo;
        private ComboBox _wpScalingCombo;
        private Slider _wpOpacitySlider;
        private TextBlock _wpOpacityValText;
        private Slider _wpSettingsOpacitySlider;
        private TextBlock _wpSettingsOpacityValText;
        private Slider _wpBlurSlider;
        private TextBlock _wpBlurValText;
        private CheckBox _wpFadeToggleChk;
        private List<Border> _appearanceRows = new List<Border>();
        private List<Border> _appearanceBadges = new List<Border>();
        private List<TextBlock> _appearanceMutedTexts = new List<TextBlock>();
        private List<Border> _contrastBars = new List<Border>();

        private ComboBox _langCombo;
        private CheckBox _chkOverrideThreads;
        private CheckBox _chkExcludeScreenshots;
        private CheckBox _chkShowDeselected;
        private CheckBox _chkShowUnchanged;
        private CheckBox _chkShowUnscanned;
        private CheckBox _chkCloudSteam;
        private CheckBox _chkCloudEpic;
        private CheckBox _chkCloudGOG;
        private CheckBox _chkCloudOrigin;
        private CheckBox _chkCloudUplay;

        private TextBlock _retentionFullText;
        private TextBlock _retentionDiffText;
        private ComboBox _formatCombo;
        private CheckBox _chkStartup;
        private CheckBox _chkShutdown;
        private CheckBox _chkOnlyConstructive;
        private CheckBox _chkLightModsMode;
        private CheckBox _chkAutoUpdates;
        private Button _btnCheckUpdNow;
        private TextBox _storagePathBox;

        private TextBox _manifestUrlBox;
        private TextBlock _manifestCheckedText;
        private TextBlock _manifestUpdatedText;
        private Button _btnUpdateManifest;
        private StackPanel _rootsStack;
        private StackPanel _exclusionPathsStack;
        private StackPanel _exclusionRegistryStack;
        private StackPanel _redirectsStack;
        private CheckBox _chkRevRedir;

        private TextBox _rclonePathBox;
        private TextBox _rcloneArgsBox;
        private ComboBox _rcloneRemotesCombo;
        private Border _rcloneStatusBorder;
        private TextBlock _rcloneStatusText;
        private Button _btnGetRclone;
        private Button _btnSyncCloudNow;
        private CheckBox _chkSyncCloudOnBackup;

        // Dynamic elements for localization and theme
        private List<Tuple<TextBlock, string>> _locTextBlocks = new List<Tuple<TextBlock, string>>();
        private List<Tuple<CheckBox, string, string>> _locCheckBoxes = new List<Tuple<CheckBox, string, string>>();
        private List<Tuple<Button, string>> _locButtons = new List<Tuple<Button, string>>();
        private List<Tuple<Button, string, string>> _locInfoButtons = new List<Tuple<Button, string, string>>();
        private List<Tuple<FrameworkElement, string>> _locToolTips = new List<Tuple<FrameworkElement, string>>();

        // Themed elements collections
        private Border _headerBorder;
        private Button _btnBrowseStorage;
        private List<Border> _settingsBoxes = new List<Border>();
        private List<TextBlock> _sectionHeaderTexts = new List<TextBlock>();
        private List<Button> _infoButtons = new List<Button>();
        private List<TextBlock> _labels = new List<TextBlock>();
        private List<CheckBox> _checkBoxes = new List<CheckBox>();
        private List<TextBox> _textBoxes = new List<TextBox>();
        private List<ComboBox> _comboBoxes = new List<ComboBox>();
        private List<TextBox> _rootTextBoxes = new List<TextBox>();
        private List<ComboBox> _rootComboBoxes = new List<ComboBox>();
        private Grid _mainGrid;
        private Border _modalOverlay;
        private Button _btnWinUpdate;
        private Button _btnWinMin;
        private Button _btnWinMax;
        private Button _btnWinClose;
        private AppUpdateInfo _pendingUpdate;

        public MainWindow()
        {
            _config = BackupEngine.LoadConfig();
            I18n.CurrentLanguage = _config.language;

            Title = I18n.T("AppTitle");
            Width = 1240;
            Height = 840;
            MinWidth = 980;
            MinHeight = 650;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI Variable Text, Segoe UI, sans-serif");
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

            WindowHelper.ApplyTitleBarTheme(this, _config.theme != "light");

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 34,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });
            WindowHelper.EnableRoundedCorners(this);
            StateChanged += (s, e) =>
            {
                if (_mainGrid != null)
                    _mainGrid.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
                UpdateMaximizeIcon();
                UpdateBackupLayout(ActualWidth > 0 ? ActualWidth : Width);
            };

            Loaded += (s, e) =>
            {
                UpdateBackupLayout(ActualWidth > 0 ? ActualWidth : Width);
                SyncShutdownHook(_config.autoOnShutdown);
                ReconcileAutoTasksOnStartup();
                CheckUpdatesInBackground(0);
                var updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(15) };
                updateTimer.Tick += (ts, te) =>
                {
                    if (_pendingUpdate == null)
                        CheckUpdatesInBackground(0);
                };
                updateTimer.Start();
            };
            SourceInitialized += (s, e) =>
            {
                if (_config != null)
                    SyncShutdownHook(_config.autoOnShutdown);
            };
            Closed += (s, e) =>
            {
                SyncShutdownHook(false);
            };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && _activeTab == "OTHER")
                {
                    SwitchTab("BACKUP");
                    e.Handled = true;
                }
            };

            BuildUI();
            RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
            RefreshCards();
            SwitchTab("BACKUP");
            ApplyTheme(_config.theme);
            SyncAppearanceControls();
            UpdateWallpaperDisplay(true);

            BackupEngine.SyncScannerConfig(_config);

            // Wire mouse events for interactive background constellation
            PreviewMouseMove += (s, e) =>
            {
                if (_bgCanvas != null && _bgCanvas.IsActive)
                    _bgCanvas.SetMousePos(e.GetPosition(_bgCanvas));
            };
            MouseLeave += (s, e) =>
            {
                if (_bgCanvas != null)
                    _bgCanvas.SetMousePos(null);
            };
            PreviewMouseDown += (s, e) =>
            {
                if (_bgCanvas != null && _bgCanvas.IsActive)
                    _bgCanvas.HandleMouseDown(e.GetPosition(_bgCanvas));
            };
            PreviewMouseUp += (s, e) =>
            {
                if (_bgCanvas != null && _bgCanvas.IsActive)
                    _bgCanvas.HandleMouseUp();
            };
        }

        private void BuildUI()
        {
            var mainGrid = new Grid();
            _mainGrid = mainGrid;
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Top Header & Tabs
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Progress Bar
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2: Content (Backup or Other)

            // Custom Wallpaper Background Layer
            _wallpaperLayer = new Grid
            {
                IsHitTestVisible = false,
                ClipToBounds = true
            };
            _wallpaperBlurEffect = new System.Windows.Media.Effects.BlurEffect { Radius = 0 };
            _wallpaperImage = new Image
            {
                Stretch = Stretch.UniformToFill,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = _wallpaperBlurEffect
            };
            RenderOptions.SetBitmapScalingMode(_wallpaperImage, BitmapScalingMode.HighQuality);
            _wallpaperFadeRect = new Rectangle { IsHitTestVisible = false };
            _wallpaperLayer.Children.Add(_wallpaperImage);
            _wallpaperLayer.Children.Add(_wallpaperFadeRect);
            _wallpaperLayer.SizeChanged += (s, e) =>
            {
                if (_config != null && (_config.wallpaperScaling == "fit_width" || _config.wallpaperScaling == "fit_height"))
                    UpdateWallpaperDisplay();
            };
            Grid.SetRowSpan(_wallpaperLayer, 3);
            Panel.SetZIndex(_wallpaperLayer, -2);
            mainGrid.Children.Add(_wallpaperLayer);

            // Animated Origami Constellation Background
            _bgCanvas = new ConstellationCanvas();
            _bgCanvas.IsActive = _config.enableBackgroundAnimation;
            _bgBackdropBlurEffect = new System.Windows.Media.Effects.BlurEffect { Radius = 0 };
            Grid.SetRowSpan(_bgCanvas, 3);
            Panel.SetZIndex(_bgCanvas, -1);
            mainGrid.Children.Add(_bgCanvas);

            // ==========================================
            // 0. TOP HEADER WITH NAVIGATION TABS
            // ==========================================
            _headerBorder = new Border
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(28, 6, 12, 0)
            };

            var headerStack = new StackPanel { Orientation = Orientation.Vertical };

            // Top Window Controls Row (clean header: no icon, no title text, Discord-style green update button + minimize/maximize/close)
            var captionRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 0, 4)
            };
            _btnWinUpdate = CreateUpdateCaptionButton();
            _btnWinMin = CreateCaptionButton("MIN", false);
            _btnWinMin.ToolTip = I18n.CurrentLanguage == "en" ? "Minimize" : "Свернуть";
            ToolTipService.SetPlacement(_btnWinMin, System.Windows.Controls.Primitives.PlacementMode.Bottom);
            _btnWinMin.Click += (s, e) => WindowState = WindowState.Minimized;
            _btnWinMax = CreateCaptionButton("MAX", false);
            _btnWinMax.ToolTip = I18n.CurrentLanguage == "en" ? "Maximize / Restore" : "Развернуть / Восстановить";
            ToolTipService.SetPlacement(_btnWinMax, System.Windows.Controls.Primitives.PlacementMode.Bottom);
            _btnWinMax.Click += (s, e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            _btnWinClose = CreateCaptionButton("CLOSE", true);
            _btnWinClose.ToolTip = I18n.CurrentLanguage == "en" ? "Close" : "Закрыть";
            ToolTipService.SetPlacement(_btnWinClose, System.Windows.Controls.Primitives.PlacementMode.Left);
            ToolTipService.SetHorizontalOffset(_btnWinClose, -6);
            _btnWinClose.Click += (s, e) => Close();

            captionRow.Children.Add(_btnWinUpdate);
            captionRow.Children.Add(_btnWinMin);
            captionRow.Children.Add(_btnWinMax);
            captionRow.Children.Add(_btnWinClose);
            headerStack.Children.Add(captionRow);

            // Row 0: Stats on Right (hidden when idle, visible only during active tasks)
            var titleAndStatsGrid = new Grid();
            titleAndStatsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Left spacer
            titleAndStatsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Right: Stats

            _statsBox = new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 16, 4),
                Visibility = Visibility.Collapsed
            };
            var statsBox = _statsBox;

            var backupRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _lastBackupText = new TextBlock
            {
                Text = I18n.T("LastBackupLabel") + " " + (_config.lastBackupTime ?? I18n.T("NeverBackedUp")),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold
            };
            _lastBackupText.SetResourceReference(TextBlock.ForegroundProperty, "SubtleTextBrush");
            backupRow.Children.Add(_lastBackupText);

            _actionStatusText = new TextBlock
            {
                Text = "",
                FontSize = 12.5,
                FontWeight = FontWeights.Bold
            };
            _actionStatusText.SetResourceReference(TextBlock.ForegroundProperty, "AccentLightBrush");
            backupRow.Children.Add(_actionStatusText);
            statsBox.Children.Add(backupRow);

            _itemsCountText = new TextBlock
            {
                Text = I18n.T("TotalItemsLabel", _config.items.Count, _config.items.Count(x => x.enabled)),
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 3, 0, 0)
            };
            _itemsCountText.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            statsBox.Children.Add(_itemsCountText);

            Grid.SetColumn(statsBox, 1);
            titleAndStatsGrid.Children.Add(statsBox);

            headerStack.Children.Add(titleAndStatsGrid);

            _headerBorder.Child = headerStack;
            Grid.SetRow(_headerBorder, 0);
            mainGrid.Children.Add(_headerBorder);

            // ==========================================
            // 1. PROGRESS BAR (Active only during backup)
            // ==========================================
            _progressBar = new ProgressBar
            {
                Height = 5,
                Margin = new Thickness(0, 0, 0, 0),
                BorderThickness = new Thickness(0),
                Visibility = Visibility.Collapsed
            };
            _progressBar.SetResourceReference(ProgressBar.ForegroundProperty, "AccentBrush");
            _progressBar.SetResourceReference(ProgressBar.BackgroundProperty, "TrackBrush");
            Grid.SetRow(_progressBar, 1);
            mainGrid.Children.Add(_progressBar);

            // ==========================================
            // 2. FLOATING CORNER ACTION BUTTONS (created before BuildBackupView)
            // ==========================================
            _tabBtnOther = CreateFloatingCircleButton(
                "OTHER",
                "M19.14,12.94 C19.18,12.64 19.2,12.33 19.2,12 C19.2,11.67 19.18,11.36 19.14,11.06 L21.16,9.48 C21.34,9.34 21.39,9.07 21.28,8.87 L19.36,5.55 C19.24,5.35 18.99,5.27 18.77,5.35 L16.38,6.31 C15.88,5.93 15.35,5.61 14.76,5.37 L14.4,2.83 C14.36,2.6 14.16,2.44 13.92,2.44 L10.08,2.44 C9.84,2.44 9.64,2.6 9.6,2.83 L9.24,5.37 C8.65,5.61 8.12,5.94 7.62,6.31 L5.23,5.35 C5.01,5.27 4.76,5.35 4.64,5.55 L2.72,8.87 C2.6,9.08 2.66,9.34 2.84,9.48 L4.86,11.06 C4.82,11.36 4.8,11.68 4.8,12 C4.8,12.32 4.82,12.64 4.86,12.94 L2.84,14.52 C2.66,14.66 2.61,14.93 2.72,15.13 L4.64,18.45 C4.76,18.65 5.01,18.73 5.23,18.65 L7.62,17.69 C8.12,18.07 8.65,18.39 9.24,18.63 L9.6,21.17 C9.64,21.4 9.84,21.56 10.08,21.56 L13.92,21.56 C14.16,21.56 14.36,21.4 14.4,21.17 L14.76,18.63 C15.35,18.39 15.88,18.06 16.38,17.69 L18.77,18.65 C18.99,18.73 19.24,18.65 19.36,18.45 L21.28,15.13 C21.4,14.92 21.34,14.66 21.16,14.52 L19.14,12.94 Z M12,15.6 C10.01,15.6 8.4,13.99 8.4,12 C8.4,10.01 10.01,8.4 12,8.4 C13.99,8.4 15.6,10.01 15.6,12 C15.6,13.99 13.99,15.6 12,15.6 Z",
                I18n.T("TabOtherTip"),
                HorizontalAlignment.Right,
                new Thickness(0, 0, 0, 0),
                64,
                false);
            _tabBtnOther.Click += (s, e) => SwitchTab(_activeTab == "OTHER" ? "BACKUP" : "OTHER");

            _btnOpenStorage = CreateFloatingCircleButton(
                "OPEN_STORAGE",
                "M10,4 L4,4 C2.9,4 2,4.9 2,6 L2,18 C2,19.1 2.9,20 4,20 L20,20 C21.1,20 22,19.1 22,18 L22,8 C22,6.9 21.1,6 20,6 L12,6 L10,4 Z",
                I18n.T("BtnOpenStorageTip"),
                HorizontalAlignment.Right,
                new Thickness(0, 0, 0, 78),
                64,
                false);
            _btnOpenStorage.Click += (s, e) =>
            {
                string p = BackupEngine.GetStorageRoot(_config);
                try
                {
                    if (!Directory.Exists(p)) Directory.CreateDirectory(p);
                    OpenInExplorer(p);
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка открытия папки бэкапов (" + p + "): " + ex.Message);
                    ModernAlertDialog.ShowInfo(
                        this,
                        I18n.T("StorageNotWritableTitle"),
                        I18n.T("StorageNotWritableMsg", p, ex.Message),
                        _config);
                }
            };

            _btnBackupNow = CreateFloatingCircleButton(
                "BACKUP_NOW",
                "M13,2 L4,14 L11,14 L10,22 L20,10 L13,10 Z",
                I18n.T("BtnBackupNowTip"),
                HorizontalAlignment.Right,
                new Thickness(0, 0, 0, 156),
                64,
                false);
            _btnBackupNow.Click += (s, e) =>
            {
                if (ModernAlertDialog.ShowConfirm(this, I18n.T("ConfirmBackupNowTitle"), I18n.T("ConfirmBackupNowMsg"), _config))
                    RunBackupAsync();
            };

            _btnTelegram = CreateCrystalLinkFloatingButton(
                "TELEGRAM",
                "telegram.png",
                "BtnTelegramTip",
                "https://t.me/clear_hub",
                new Thickness(0, 0, 14, 0),
                2.3,
                new Thickness(0, 4, -2, 0));

            _btnGitHub = CreateCrystalLinkFloatingButton(
                "GITHUB",
                "github.png",
                "BtnGitHubTip",
                "https://github.com/CClearHub",
                new Thickness(0),
                0.0,
                new Thickness(0, -2, 6, 0));

            _tabBtnRestore = CreateFloatingCircleButton(
                "RESTORE",
                "M13,3 C8.03,3 4,7.03 4,12 L1,12 L4.89,15.89 L4.96,16.03 L9,12 L6,12 C6,8.13 9.13,5 13,5 C16.87,5 20,8.13 20,12 C20,15.87 16.87,19 13,19 C11.07,19 9.32,18.21 8.06,16.94 L6.64,18.36 C8.27,19.99 10.51,21 13,21 C17.97,21 22,16.97 22,12 C22,7.03 17.97,3 13,3 Z M12,8 L12,13 L16.28,15.54 L17,14.33 L13.5,12.25 L13.5,8 L12,8 Z",
                I18n.T("TabRestoreTip"),
                HorizontalAlignment.Center,
                new Thickness(0),
                64,
                false);
            _tabBtnRestore.Click += (s, e) => OpenRestoreDialog();

            // ==========================================
            // 3. MAIN VIEWS (Backup View & Other/Settings View)
            // ==========================================
            var contentGrid = new Grid();

            // View 1: Backup View
            BuildBackupView();
            contentGrid.Children.Add(_backupView);

            // View 2: Other/Settings View
            BuildOtherView();
            contentGrid.Children.Add(_otherView);

            Grid.SetRow(contentGrid, 2);
            mainGrid.Children.Add(contentGrid);

            _modalOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0)),
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = true
            };
            Grid.SetRowSpan(_modalOverlay, 3);
            Panel.SetZIndex(_modalOverlay, 90);
            mainGrid.Children.Add(_modalOverlay);

            Content = mainGrid;
        }

        private Button CreateCrystalLinkFloatingButton(
            string tag,
            string resourceName,
            string toolTipKey,
            string targetUrl,
            Thickness margin,
            double delaySeconds,
            Thickness sparkleMargin)
        {
            var btn = new Button
            {
                Tag = tag,
                Width = 64,
                Height = 64,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = margin,
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                ToolTip = I18n.T(toolTipKey),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1.0, 1.0)
            };
            ToolTipService.SetInitialShowDelay(btn, 180);
            ToolTipService.SetShowDuration(btn, 12000);
            ToolTipService.SetPlacement(btn, System.Windows.Controls.Primitives.PlacementMode.Top);
            ToolTipService.SetHorizontalOffset(btn, 0);
            ToolTipService.SetVerticalOffset(btn, -6);

            var root = new Grid
            {
                Width = 64,
                Height = 64,
                Background = null,
                ClipToBounds = false
            };

            // Centered circular hit-test zone covering the crystal icon cleanly to its edges
            var hitCircle = new System.Windows.Shapes.Ellipse
            {
                Width = 60,
                Height = 60,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
                IsHitTestVisible = true
            };
            root.Children.Add(hitCircle);

            System.Windows.Media.Imaging.BitmapImage bmp = null;
            try
            {
                using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream != null)
                    {
                        bmp = new System.Windows.Media.Imaging.BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                        bmp.StreamSource = stream;
                        bmp.EndInit();
                        bmp.Freeze();
                    }
                }
            }
            catch { }

            var shadow = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 12,
                ShadowDepth = 2,
                Opacity = 0.45
            };
            root.Effect = shadow;

            if (bmp != null)
            {
                var img = new Image
                {
                    Source = bmp,
                    Width = 64,
                    Height = 64,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                root.Children.Add(img);

                // White glass wave sweeping bottom-left -> top-right, masked strictly to the crystal icon's alpha
                var shimmerTranslate = new TranslateTransform(-64, 64);
                var shimmerBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 1),
                    EndPoint = new Point(1, 0),
                    Transform = shimmerTranslate
                };
                shimmerBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.28));
                shimmerBrush.GradientStops.Add(new GradientStop(Color.FromArgb(242, 255, 255, 255), 0.50));
                shimmerBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.72));

                var shimmerRect = new System.Windows.Shapes.Rectangle
                {
                    Width = 64,
                    Height = 64,
                    Fill = shimmerBrush,
                    IsHitTestVisible = false,
                    OpacityMask = new ImageBrush(bmp) { Stretch = Stretch.Uniform }
                };
                root.Children.Add(shimmerRect);

                // Glass sparkle burst at the end of each shimmer pass
                var sparkleScale = new ScaleTransform(0.2, 0.2);
                var sparkle = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 8,0 L 9.8,6.2 L 16,8 L 9.8,9.8 L 8,16 L 6.2,9.8 L 0,8 L 6.2,6.2 Z"),
                    Fill = Brushes.White,
                    Width = 16,
                    Height = 16,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = sparkleMargin,
                    Opacity = 0,
                    IsHitTestVisible = false,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = sparkleScale
                };
                root.Children.Add(sparkle);

                var beginDelay = TimeSpan.FromSeconds(Math.Max(0.0, delaySeconds));
                var sweepEase = new System.Windows.Media.Animation.KeySpline(0.25, 0.1, 0.25, 1);

                var shimmerAnimX = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames
                {
                    BeginTime = beginDelay,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
                    Duration = new Duration(TimeSpan.FromSeconds(4.6))
                };
                shimmerAnimX.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(-64, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.Zero)));
                shimmerAnimX.KeyFrames.Add(new System.Windows.Media.Animation.SplineDoubleKeyFrame(64, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.15)), sweepEase));
                shimmerAnimX.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(-64, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.6))));
                shimmerTranslate.BeginAnimation(TranslateTransform.XProperty, shimmerAnimX);

                var shimmerAnimY = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames
                {
                    BeginTime = beginDelay,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
                    Duration = new Duration(TimeSpan.FromSeconds(4.6))
                };
                shimmerAnimY.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(64, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.Zero)));
                shimmerAnimY.KeyFrames.Add(new System.Windows.Media.Animation.SplineDoubleKeyFrame(-64, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.15)), sweepEase));
                shimmerAnimY.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(64, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(4.6))));
                shimmerTranslate.BeginAnimation(TranslateTransform.YProperty, shimmerAnimY);

                var sparkleOpacity = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames
                {
                    BeginTime = beginDelay,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
                    Duration = new Duration(TimeSpan.FromSeconds(4.6))
                };
                sparkleOpacity.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.Zero)));
                sparkleOpacity.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.80))));
                sparkleOpacity.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(1.0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.04))));
                sparkleOpacity.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0.0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.50))));
                sparkle.BeginAnimation(UIElement.OpacityProperty, sparkleOpacity);

                var sparkleScaleAnim = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames
                {
                    BeginTime = beginDelay,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
                    Duration = new Duration(TimeSpan.FromSeconds(4.6))
                };
                sparkleScaleAnim.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(0.2, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.80))));
                sparkleScaleAnim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(1.2, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.04))));
                sparkleScaleAnim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0.2, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.50))));
                sparkleScale.BeginAnimation(ScaleTransform.ScaleXProperty, sparkleScaleAnim);
                sparkleScale.BeginAnimation(ScaleTransform.ScaleYProperty, sparkleScaleAnim);
            }

            var tpl = new ControlTemplate(typeof(Button));
            var contentHost = new FrameworkElementFactory(typeof(ContentPresenter));
            contentHost.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentHost.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            tpl.VisualTree = contentHost;
            btn.Template = tpl;
            btn.Content = root;

            btn.MouseEnter += (s, e) =>
            {
                var p = WindowHelper.BuildThemePalette(_config);
                var ac = p.AccentBrush as SolidColorBrush;
                shadow.Color = ac != null ? ac.Color : Colors.White;
                shadow.BlurRadius = 18;
                shadow.ShadowDepth = 0;
                shadow.Opacity = 0.75;
                var st = (ScaleTransform)btn.RenderTransform;
                st.ScaleX = 1.08;
                st.ScaleY = 1.08;
            };
            btn.MouseLeave += (s, e) =>
            {
                shadow.Color = Colors.Black;
                shadow.BlurRadius = 12;
                shadow.ShadowDepth = 2;
                shadow.Opacity = 0.45;
                var st = (ScaleTransform)btn.RenderTransform;
                st.ScaleX = 1.0;
                st.ScaleY = 1.0;
            };
            btn.Click += (s, e) =>
            {
                try
                {
                    Process.Start(new ProcessStartInfo(targetUrl) { UseShellExecute = true });
                }
                catch { }
            };
            return btn;
        }

        private Button CreateFloatingCircleButton(string tag, string geomData, string toolTip, HorizontalAlignment hAlign, Thickness margin, int size, bool isAccent)
        {
            var btn = new Button
            {
                Tag = tag,
                Width = size,
                Height = size,
                HorizontalAlignment = hAlign,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = margin,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1),
                ToolTip = toolTip,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 14,
                    ShadowDepth = 3,
                    Opacity = 0.45
                }
            };
            ToolTipService.SetInitialShowDelay(btn, 220);
            ToolTipService.SetShowDuration(btn, 12000);
            if (hAlign == HorizontalAlignment.Right)
            {
                ToolTipService.SetPlacement(btn, System.Windows.Controls.Primitives.PlacementMode.Left);
                ToolTipService.SetHorizontalOffset(btn, -8);
            }
            else if (margin.Bottom > 0)
            {
                ToolTipService.SetPlacement(btn, System.Windows.Controls.Primitives.PlacementMode.Right);
                ToolTipService.SetHorizontalOffset(btn, 8);
            }
            else
            {
                ToolTipService.SetPlacement(btn, System.Windows.Controls.Primitives.PlacementMode.Bottom);
                ToolTipService.SetVerticalOffset(btn, 6);
            }

            var tpl = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(size / 2.0));

            var vbFactory = new FrameworkElementFactory(typeof(Viewbox));
            vbFactory.SetValue(Viewbox.WidthProperty, size * 0.44);
            vbFactory.SetValue(Viewbox.HeightProperty, size * 0.44);
            vbFactory.SetValue(Viewbox.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            vbFactory.SetValue(Viewbox.VerticalAlignmentProperty, VerticalAlignment.Center);

            var pathFactory = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            pathFactory.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse(geomData));
            pathFactory.SetValue(System.Windows.Shapes.Path.FillProperty, new TemplateBindingExtension(Button.ForegroundProperty));
            pathFactory.SetValue(System.Windows.Shapes.Path.StretchProperty, Stretch.Uniform);

            vbFactory.AppendChild(pathFactory);
            borderFactory.AppendChild(vbFactory);
            tpl.VisualTree = borderFactory;
            btn.Template = tpl;

            btn.MouseEnter += (s, e) =>
            {
                if (tag == "OTHER" && _activeTab == "OTHER") return;
                var p = WindowHelper.BuildThemePalette(_config);
                if (isAccent)
                {
                    btn.Background = p.AccentHoverBrush;
                    btn.BorderBrush = p.AccentLightBrush;
                    btn.Foreground = p.AccentOnTextBrush;
                }
                else
                {
                    btn.Background = p.ControlHoverBgBrush;
                    btn.BorderBrush = p.BorderBrush;
                    btn.Foreground = p.TextBrush;
                }
            };
            btn.MouseLeave += (s, e) => UpdateNavPillsTheme();

            return btn;
        }

        private Button CreateUpdateCaptionButton()
        {
            var btn = new Button
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed
            };
            btn.SetResourceReference(Button.BackgroundProperty, "AccentBrush");
            btn.SetResourceReference(Button.ForegroundProperty, "AccentOnTextBrush");
            WindowChrome.SetIsHitTestVisibleInChrome(btn, true);

            var tpl = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));

            var pathFactory = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            pathFactory.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M12,3 L12,15 M7,10 L12,15 L17,10 M5,19 L19,19"));
            pathFactory.SetValue(System.Windows.Shapes.Path.StrokeProperty, new TemplateBindingExtension(Button.ForegroundProperty));
            pathFactory.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty, 2.0);
            pathFactory.SetValue(System.Windows.Shapes.Path.StrokeStartLineCapProperty, PenLineCap.Round);
            pathFactory.SetValue(System.Windows.Shapes.Path.StrokeEndLineCapProperty, PenLineCap.Round);
            pathFactory.SetValue(System.Windows.Shapes.Path.StrokeLineJoinProperty, PenLineJoin.Round);
            pathFactory.SetValue(System.Windows.Shapes.Path.WidthProperty, 13.0);
            pathFactory.SetValue(System.Windows.Shapes.Path.HeightProperty, 13.0);
            pathFactory.SetValue(System.Windows.Shapes.Path.StretchProperty, Stretch.Uniform);
            pathFactory.SetValue(System.Windows.Shapes.Path.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            pathFactory.SetValue(System.Windows.Shapes.Path.VerticalAlignmentProperty, VerticalAlignment.Center);
            pathFactory.SetValue(System.Windows.Shapes.Path.SnapsToDevicePixelsProperty, true);

            borderFactory.AppendChild(pathFactory);
            tpl.VisualTree = borderFactory;
            btn.Template = tpl;

            btn.MouseEnter += (s, e) => btn.Background = WindowHelper.BuildThemePalette(_config).AccentHoverBrush;
            btn.MouseLeave += (s, e) => btn.SetResourceReference(Button.BackgroundProperty, "AccentBrush");
            btn.Click += (s, e) => ApplyPendingUpdate();
            return btn;
        }

        private void CheckUpdatesInBackground(int attempt = 0)
        {
            if (_config == null || !_config.autoCheckUpdates) return;
            Task.Run(() =>
            {
                var res = UpdateManager.CheckForUpdates();
                if (res != null && res.UpdateAvailable)
                {
                    Dispatcher.Invoke(() =>
                    {
                        _pendingUpdate = res;
                        if (_btnWinUpdate != null)
                        {
                            _btnWinUpdate.ToolTip = I18n.CurrentLanguage == "en"
                                ? string.Format("Update available: ClearCore v{0} — click to download & install", res.LatestVersion)
                                : string.Format("Доступно обновление ClearCore v{0} — нажмите, чтобы скачать и установить", res.LatestVersion);
                            _btnWinUpdate.Visibility = Visibility.Visible;
                        }
                    });
                }
                else if ((res == null || !res.CheckSucceeded) && attempt < 2)
                {
                    int delayMs = attempt == 0 ? 15000 : 60000;
                    Task.Delay(delayMs).ContinueWith(_ => CheckUpdatesInBackground(attempt + 1));
                }
            });
        }

        private void CheckUpdatesManually(Button triggerBtn)
        {
            if (triggerBtn != null) triggerBtn.IsEnabled = false;
            Task.Run(() =>
            {
                var res = UpdateManager.CheckForUpdates();
                Dispatcher.Invoke(() =>
                {
                    if (triggerBtn != null) triggerBtn.IsEnabled = true;
                    if (!IsLoaded) return;
                    bool isEn = I18n.CurrentLanguage == "en";
                    string title = isEn ? "Software Update" : "Обновление программы";
                    if (res != null && res.UpdateAvailable)
                    {
                        _pendingUpdate = res;
                        if (_btnWinUpdate != null)
                        {
                            _btnWinUpdate.ToolTip = isEn
                                ? string.Format("Update available: ClearCore v{0} — click to download & install", res.LatestVersion)
                                : string.Format("Доступно обновление ClearCore v{0} — нажмите, чтобы скачать и установить", res.LatestVersion);
                            _btnWinUpdate.Visibility = Visibility.Visible;
                        }
                        ApplyPendingUpdate();
                    }
                    else if (res != null && res.CheckSucceeded)
                    {
                        ModernInfoDialog.Show(
                            this,
                            title,
                            isEn
                                ? string.Format("You already have the latest version (ClearCore v{0}).", res.CurrentVersion)
                                : string.Format("У вас установлена актуальная версия (ClearCore v{0}).", res.CurrentVersion),
                            _config);
                    }
                    else
                    {
                        string err = res != null && !string.IsNullOrEmpty(res.ErrorMessage) ? res.ErrorMessage : "Network error";
                        ModernInfoDialog.Show(
                            this,
                            title,
                            (isEn ? "Failed to check for updates: " : "Не удалось проверить обновления: ") + err,
                            _config);
                    }
                });
            });
        }

        private void ApplyPendingUpdate()
        {
            if (_pendingUpdate == null || string.IsNullOrEmpty(_pendingUpdate.DownloadUrl)) return;
            bool isEn = I18n.CurrentLanguage == "en";
            string msg = isEn
                ? string.Format("Download and install ClearCore v{0} from GitHub now?\nThe application will restart automatically.", _pendingUpdate.LatestVersion)
                : string.Format("Скачать и установить обновление ClearCore v{0} с GitHub?\nПрограмма перезапустится автоматически.", _pendingUpdate.LatestVersion);
            string title = isEn ? "Update Available" : "Доступно обновление";

            bool confirmed = false;
            try
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Visible;
                var pal = WindowHelper.BuildThemePalette(_config);
                var dlg = new Window
                {
                    Title = title,
                    Width = 490,
                    SizeToContent = SizeToContent.Height,
                    Owner = this,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    ShowInTaskbar = false,
                    FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif")
                };
                WindowHelper.ApplyWindowTheme(dlg, _config);

                var body = new StackPanel { Margin = new Thickness(26, 4, 26, 22) };
                body.Children.Add(new TextBlock
                {
                    Text = msg,
                    FontSize = 14,
                    LineHeight = 21,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = pal.TextBrush,
                    Margin = new Thickness(0, 0, 0, 20)
                });

                var btns = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                var btnCancel = new Button
                {
                    Content = isEn ? "Cancel" : "Отмена",
                    Width = 104,
                    Height = 36,
                    Background = pal.ControlBgBrush,
                    Foreground = pal.TextBrush,
                    BorderBrush = pal.BorderBrush,
                    BorderThickness = new Thickness(1),
                    FontSize = 13.5,
                    Margin = new Thickness(0, 0, 10, 0),
                    Cursor = Cursors.Hand
                };
                WindowHelper.RoundButton(btnCancel, 18);
                btnCancel.Click += (s, e) => { dlg.DialogResult = false; dlg.Close(); };

                var btnOk = new Button
                {
                    Content = isEn ? "Update" : "Обновить",
                    Width = 124,
                    Height = 36,
                    Background = pal.AccentBrush,
                    Foreground = pal.AccentOnTextBrush,
                    BorderBrush = pal.AccentBorderBrush,
                    BorderThickness = new Thickness(1),
                    FontSize = 13.5,
                    FontWeight = FontWeights.SemiBold,
                    Cursor = Cursors.Hand
                };
                WindowHelper.RoundButton(btnOk, 18);
                btnOk.Click += (s, e) => { confirmed = true; dlg.DialogResult = true; dlg.Close(); };

                btns.Children.Add(btnCancel);
                btns.Children.Add(btnOk);
                body.Children.Add(btns);

                WindowHelper.WrapAsGlassModal(dlg, body, title, null, pal, () => { dlg.DialogResult = false; dlg.Close(); });
                dlg.ShowDialog();
            }
            finally
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Collapsed;
            }
            if (!confirmed) return;

            if (_btnWinUpdate != null) _btnWinUpdate.IsEnabled = false;
            string url = _pendingUpdate.DownloadUrl;
            Task.Run(() =>
            {
                string err = UpdateManager.DownloadAndApplyUpdate(url);
                Dispatcher.Invoke(() =>
                {
                    if (string.IsNullOrEmpty(err))
                    {
                        System.Windows.Application.Current.Shutdown();
                    }
                    else
                    {
                        if (_btnWinUpdate != null) _btnWinUpdate.IsEnabled = true;
                        ModernInfoDialog.Show(
                            this,
                            title,
                            (I18n.CurrentLanguage == "en" ? "Update failed: " : "Ошибка обновления: ") + err,
                            _config);
                    }
                });
            });
        }

        private void UpdateMaximizeIcon()
        {
            if (_btnWinMax == null) return;
            string geom = WindowState == WindowState.Maximized
                ? "M2,2 L2,0 L10,0 L10,8 L8,8 M0,2 L8,2 L8,10 L0,10 Z"
                : "M0,0 L10,0 L10,10 L0,10 Z";
            _btnWinMax.Content = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(geom),
                Stroke = _btnWinMax.Foreground,
                StrokeThickness = 1.0,
                Width = 10,
                Height = 10,
                Stretch = Stretch.Uniform,
                SnapsToDevicePixels = true
            };
        }

        private Button CreateCaptionButton(string kind, bool isClose)
        {
            var btn = new Button
            {
                Width = 38,
                Height = 28,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btn.SetResourceReference(Button.ForegroundProperty, "MutedTextBrush");
            WindowChrome.SetIsHitTestVisibleInChrome(btn, true);

            string geom = "M0,5 L10,5";
            if (kind == "MAX") geom = "M0,0 L10,0 L10,10 L0,10 Z";
            else if (kind == "CLOSE") geom = "M0,0 L10,10 M10,0 L0,10";

            var iconPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(geom),
                StrokeThickness = 1.0,
                Width = 10,
                Height = 10,
                Stretch = Stretch.Uniform,
                SnapsToDevicePixels = true
            };
            iconPath.SetResourceReference(System.Windows.Shapes.Path.StrokeProperty, "MutedTextBrush");
            btn.Content = iconPath;

            var tpl = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(16));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(cp);
            tpl.VisualTree = borderFactory;
            btn.Template = tpl;

            Action syncStroke = () =>
            {
                var p = btn.Content as System.Windows.Shapes.Path;
                if (p != null) p.Stroke = btn.Foreground;
            };

            btn.MouseEnter += (s, e) =>
            {
                var pal = WindowHelper.BuildThemePalette(_config);
                if (isClose)
                {
                    btn.Background = pal.DangerHoverBrush;
                    btn.Foreground = pal.DangerOnTextBrush;
                }
                else
                {
                    btn.Background = pal.ControlHoverBgBrush;
                    btn.Foreground = pal.TextBrush;
                }
                syncStroke();
            };
            btn.MouseLeave += (s, e) =>
            {
                btn.Background = Brushes.Transparent;
                btn.SetResourceReference(Button.ForegroundProperty, "MutedTextBrush");
                syncStroke();
            };
            return btn;
        }

        private Button CreateFloatingSettingsButton()
        {
            var gearPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M19.14,12.94 C19.18,12.64 19.2,12.33 19.2,12 C19.2,11.67 19.18,11.36 19.14,11.06 L21.16,9.48 C21.34,9.34 21.39,9.07 21.28,8.87 L19.36,5.55 C19.24,5.35 18.99,5.27 18.77,5.35 L16.38,6.31 C15.88,5.93 15.35,5.61 14.76,5.37 L14.4,2.83 C14.36,2.6 14.16,2.44 13.92,2.44 L10.08,2.44 C9.84,2.44 9.64,2.6 9.6,2.83 L9.24,5.37 C8.65,5.61 8.12,5.94 7.62,6.31 L5.23,5.35 C5.01,5.27 4.76,5.35 4.64,5.55 L2.72,8.87 C2.6,9.08 2.66,9.34 2.84,9.48 L4.86,11.06 C4.82,11.36 4.8,11.68 4.8,12 C4.8,12.32 4.82,12.64 4.86,12.94 L2.84,14.52 C2.66,14.66 2.61,14.93 2.72,15.13 L4.64,18.45 C4.76,18.65 5.01,18.73 5.23,18.65 L7.62,17.69 C8.12,18.07 8.65,18.39 9.24,18.63 L9.6,21.17 C9.64,21.4 9.84,21.56 10.08,21.56 L13.92,21.56 C14.16,21.56 14.36,21.4 14.4,21.17 L14.76,18.63 C15.35,18.39 15.88,18.06 16.38,17.69 L18.77,18.65 C18.99,18.73 19.24,18.65 19.36,18.45 L21.28,15.13 C21.4,14.92 21.34,14.66 21.16,14.52 L19.14,12.94 Z M12,15.6 C10.01,15.6 8.4,13.99 8.4,12 C8.4,10.01 10.01,8.4 12,8.4 C13.99,8.4 15.6,10.01 15.6,12 C15.6,13.99 13.99,15.6 12,15.6 Z"),
                Stretch = Stretch.Uniform,
                Width = 22,
                Height = 22
            };
            // Bind icon fill to button Foreground via Viewbox/Path in ControlTemplate
            var btn = new Button
            {
                Tag = "OTHER",
                Width = 48,
                Height = 48,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 22, 22),
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1),
                ToolTip = I18n.T("TabOtherTip"),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 14,
                    ShadowDepth = 3,
                    Opacity = 0.45
                }
            };

            var tpl = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(24));

            var vbFactory = new FrameworkElementFactory(typeof(Viewbox));
            vbFactory.SetValue(Viewbox.WidthProperty, 22.0);
            vbFactory.SetValue(Viewbox.HeightProperty, 22.0);
            vbFactory.SetValue(Viewbox.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            vbFactory.SetValue(Viewbox.VerticalAlignmentProperty, VerticalAlignment.Center);

            var pathFactory = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            pathFactory.SetValue(System.Windows.Shapes.Path.DataProperty, gearPath.Data);
            pathFactory.SetValue(System.Windows.Shapes.Path.FillProperty, new TemplateBindingExtension(Button.ForegroundProperty));
            pathFactory.SetValue(System.Windows.Shapes.Path.StretchProperty, Stretch.Uniform);

            vbFactory.AppendChild(pathFactory);
            borderFactory.AppendChild(vbFactory);
            tpl.VisualTree = borderFactory;
            btn.Template = tpl;

            btn.Click += (s, e) =>
            {
                SwitchTab(_activeTab == "OTHER" ? "BACKUP" : "OTHER");
            };

            btn.MouseEnter += (s, e) =>
            {
                if (_activeTab == "OTHER") return;
                var pal = WindowHelper.BuildThemePalette(_config);
                btn.Background = pal.ControlHoverBgBrush;
                btn.Foreground = pal.TextBrush;
            };
            btn.MouseLeave += (s, e) =>
            {
                UpdateNavPillsTheme();
            };

            return btn;
        }

        // ==========================================
        // NAVIGATION PILLS CREATOR
        // ==========================================
        private Button CreateNavPill(string locKey, string tag)
        {
            var btn = new Button
            {
                Content = I18n.T(locKey),
                Tag = tag,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(18, 11, 18, 11),
                Margin = new Thickness(4, 3, 4, 3),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = I18n.T(locKey + "Tip")
            };
            btn.SetResourceReference(Button.BackgroundProperty, "SurfaceBgBrush");
            btn.SetResourceReference(Button.ForegroundProperty, "TextBrush");

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(21));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.Click += (s, e) =>
            {
                string target = btn.Tag as string;
                if (target == "BACKUP_NOW")
                {
                    var res = MessageBox.Show(
                        I18n.T("ConfirmBackupNowMsg"),
                        I18n.T("ConfirmBackupNowTitle"),
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    if (res == MessageBoxResult.Yes)
                    {
                        RunBackupAsync();
                    }
                }
                else if (target == "OPEN_STORAGE")
                {
                    string p = BackupEngine.GetStorageRoot(_config);
                    if (!Directory.Exists(p)) Directory.CreateDirectory(p);
                    OpenInExplorer(p);
                }
                else if (target == "RESTORE")
                {
                    OpenRestoreDialog();
                }
                else if (target == "ADD_PROGRAM")
                {
                    OpenAddProgramDialog();
                }
                else if (target == "SCANNER")
                {
                    OpenScannerDialog();
                }
                else
                {
                    SwitchTab(target);
                }
            };

            btn.MouseEnter += (s, e) =>
            {
                string target = btn.Tag as string;
                if (target == _activeTab) return;
                btn.Background = WindowHelper.BuildThemePalette(_config).ControlHoverBgBrush;
            };

            btn.MouseLeave += (s, e) =>
            {
                string target = btn.Tag as string;
                if (target == _activeTab) return;
                btn.SetResourceReference(Button.BackgroundProperty, "SurfaceBgBrush");
            };

            _locButtons.Add(new Tuple<Button, string>(btn, locKey));
            return btn;
        }

        private void SwitchTab(string tab)
        {
            _activeTab = tab;
            UpdateNavPillsTheme();

            if (tab == "BACKUP")
            {
                _backupView.Visibility = Visibility.Visible;
                _otherView.Visibility = Visibility.Collapsed;
                RefreshRootsList();
                RefreshExclusionsList();
                RefreshRedirectsList();
                RefreshCards();
            }
            else if (tab == "OTHER")
            {
                _backupView.Visibility = Visibility.Collapsed;
                _otherView.Visibility = Visibility.Visible;
                RefreshRootsList();
                RefreshExclusionsList();
                RefreshRedirectsList();
                UpdateRcloneStatusUI();
                SwitchSettingsSection(_activeSettingsSection);
            }
            UpdateWallpaperDisplay();
        }

        // ==========================================
        // VIEW 1: BACKUP VIEW (Главный список)
        // ==========================================
        private void BuildBackupView()
        {
            _backupView = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(16, 0, 16, 0)
            };
            _backupView.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Left FAB
            _backupCenterCol = new ColumnDefinition { Width = new GridLength(820) };
            _backupView.ColumnDefinitions.Add(_backupCenterCol);
            _backupView.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Right FABs

            SizeChanged += (s, e) => UpdateBackupLayout(e.NewSize.Width);

            // Left Column: Restore button at bottom-left next to the cards
            var leftFabHost = new Grid
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 16, 22),
                Background = null
            };
            leftFabHost.Children.Add(_tabBtnRestore);
            Grid.SetColumn(leftFabHost, 0);
            _backupView.Children.Add(leftFabHost);

            // Center Column: Filters + Cards
            var centerGrid = new Grid();
            centerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Header / Filters bar
            centerGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Cards

            // Sub-header bar: Filter pills on left, scanner & add buttons on right
            var actionGrid = new Grid 
            { 
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 14, 0, 12) 
            };
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Left: Filters
            actionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Right: Scanner & Add

            // Left: Filters
            var filterPanel = new StackPanel 
            { 
                Orientation = Orientation.Horizontal, 
                HorizontalAlignment = HorizontalAlignment.Left, 
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0)
            };
            Grid.SetColumn(filterPanel, 0);

            _btnFilterAll = CreateFilterPill("FilterAll", "ALL");
            _btnFilterAll.Margin = new Thickness(0);
            _btnFilterAll.ToolTip = I18n.CurrentLanguage == "en" ? "Show all tracked games and programs" : "Показать все отслеживаемые игры и программы";
            _btnFilterGames = CreateFilterPill("FilterGames", "Game");
            _btnFilterGames.ToolTip = I18n.CurrentLanguage == "en" ? "Show games only" : "Показать только игры";
            _btnFilterApps = CreateFilterPill("FilterApps", "App");
            _btnFilterApps.ToolTip = I18n.CurrentLanguage == "en" ? "Show programs only" : "Показать только программы";

            filterPanel.Children.Add(_btnFilterAll);
            filterPanel.Children.Add(_btnFilterGames);
            filterPanel.Children.Add(_btnFilterApps);
            actionGrid.Children.Add(filterPanel);

            // Right: Compact Icon Buttons (Add & Scanner)
            var rightActionsPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            _tabBtnAddProgram = CreateFloatingCircleButton(
                "ADD_PROGRAM",
                "M19,13 L13,13 L13,19 L11,19 L11,13 L5,13 L5,11 L11,11 L11,5 L13,5 L13,11 L19,11 Z",
                I18n.T("TabAddProgramTip"),
                HorizontalAlignment.Right,
                new Thickness(0, 0, 12, 0),
                64,
                false);
            _tabBtnAddProgram.VerticalAlignment = VerticalAlignment.Center;
            _tabBtnAddProgram.Effect = null;
            _tabBtnAddProgram.Click += (s, e) => OpenAddProgramDialog();

            _tabBtnScanner = CreateFloatingCircleButton(
                "SCANNER",
                "M15.5,14 L14.71,14 L14.43,13.73 C15.41,12.59 16,11.11 16,9.5 C16,5.91 13.09,3 9.5,3 C5.91,3 3,5.91 3,9.5 C3,13.09 5.91,16 9.5,16 C11.11,16 12.59,15.41 13.73,14.43 L14,14.71 L14,15.5 L19,20.49 L20.49,19 L15.5,14 Z M9.5,14 C7.01,14 5,11.99 5,9.5 C5,7.01 7.01,5 9.5,5 C11.99,5 14,7.01 14,9.5 C14,11.99 11.99,14 9.5,14 Z",
                I18n.T("TabScannerTip"),
                HorizontalAlignment.Right,
                new Thickness(0),
                64,
                false);
            _tabBtnScanner.VerticalAlignment = VerticalAlignment.Center;
            _tabBtnScanner.Effect = null;
            _tabBtnScanner.Click += (s, e) => OpenScannerDialog();

            rightActionsPanel.Children.Add(_tabBtnAddProgram);
            rightActionsPanel.Children.Add(_tabBtnScanner);
            Grid.SetColumn(rightActionsPanel, 1);
            actionGrid.Children.Add(rightActionsPanel);

            Grid.SetRow(actionGrid, 0);
            centerGrid.Children.Add(actionGrid);

            // Cards list
            _cardsPanel = new StackPanel 
            { 
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, 24) 
            };
            var scroll = new ScrollViewer
            {
                Content = _cardsPanel,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            Grid.SetRow(scroll, 1);
            centerGrid.Children.Add(scroll);

            Grid.SetColumn(centerGrid, 1);
            _backupView.Children.Add(centerGrid);

            // Right Column: Settings, Folder, Backup Now directly to the right of the cards column
            var rightFabHost = new Grid
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(16, 0, 0, 22),
                Background = null
            };
            rightFabHost.Children.Add(_tabBtnOther);
            rightFabHost.Children.Add(_btnOpenStorage);
            rightFabHost.Children.Add(_btnBackupNow);
            Grid.SetColumn(rightFabHost, 2);
            _backupView.Children.Add(rightFabHost);
        }

        // ==========================================
        // VIEW 2: OTHER VIEW (ДРУГИЕ / НАСТРОЙКИ)
        // ==========================================
        private void BuildOtherView()
        {
            _settingsBoxes.Clear();
            _sectionHeaderTexts.Clear();
            _infoButtons.Clear();
            _locInfoButtons.Clear();
            _labels.Clear();
            _checkBoxes.Clear();
            _textBoxes.Clear();
            _comboBoxes.Clear();
            _appearanceRows.Clear();
            _appearanceBadges.Clear();
            _appearanceMutedTexts.Clear();
            _contrastBars.Clear();

            // ==========================================
            // TAB 1 STACK: ОБЩИЕ (GENERAL)
            // ==========================================
            var contentStack = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Margin = new Thickness(0, 4, 14, 24)
            };

            // Language row
            contentStack.Children.Add(CreateSectionHeaderWithInfo("OtherTitle", "InfoSettingsTitle", "InfoSettingsDesc"));

            var langBox = CreateSettingsBox();
            var genGrid = new Grid();
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lblLang = CreateLabel("LanguageLabel");
            lblLang.Margin = new Thickness(0, 0, 14, 0);
            lblLang.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(lblLang, 0);
            genGrid.Children.Add(lblLang);

            _langCombo = new ComboBox
            {
                FontSize = 13.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            _langCombo.Items.Add("Русский язык (100%)");
            _langCombo.Items.Add("English (100%)");
            _langCombo.SelectedIndex = _config.language == "en" ? 1 : 0;
            _langCombo.SelectionChanged += (s, e) =>
            {
                string newLang = _langCombo.SelectedIndex == 1 ? "en" : "ru";
                if (_config.language != newLang)
                {
                    _config.language = newLang;
                    I18n.CurrentLanguage = newLang;
                    BackupEngine.SaveConfig(_config);
                    UpdateLocalization();
                }
            };
            Grid.SetColumn(_langCombo, 1);
            genGrid.Children.Add(_langCombo);
            _comboBoxes.Add(_langCombo);

            langBox.Child = genGrid;
            contentStack.Children.Add(langBox);

            // Section 2: Scanning options
            contentStack.Children.Add(CreateSectionHeaderWithInfo("SectionScanning", "InfoScanningTitle", "InfoScanningDesc"));
            var scanBox = CreateSettingsBox();
            var scanStack = new StackPanel { Orientation = Orientation.Vertical };

            _chkOverrideThreads = CreateCheckBox("OverrideMaxThreads", _config.overrideMaxThreads);
            _chkOverrideThreads.Click += (s, e) => { _config.overrideMaxThreads = _chkOverrideThreads.IsChecked == true; BackupEngine.SaveConfig(_config); };
            scanStack.Children.Add(_chkOverrideThreads);

            _chkExcludeScreenshots = CreateCheckBox("ExcludeScreenshots", _config.excludeStoreScreenshots);
            _chkExcludeScreenshots.Margin = new Thickness(0, 8, 0, 0);
            _chkExcludeScreenshots.Click += (s, e) => { _config.excludeStoreScreenshots = _chkExcludeScreenshots.IsChecked == true; BackupEngine.SaveConfig(_config); };
            scanStack.Children.Add(_chkExcludeScreenshots);

            _chkShowDeselected = CreateCheckBox("ShowDeselected", _config.showDeselectedGames);
            _chkShowDeselected.Margin = new Thickness(0, 8, 0, 0);
            _chkShowDeselected.Click += (s, e) => { _config.showDeselectedGames = _chkShowDeselected.IsChecked == true; BackupEngine.SaveConfig(_config); RefreshCards(); };
            scanStack.Children.Add(_chkShowDeselected);

            _chkShowUnchanged = CreateCheckBox("ShowUnchanged", _config.showUnchangedGames);
            _chkShowUnchanged.Margin = new Thickness(0, 8, 0, 0);
            _chkShowUnchanged.Click += (s, e) => { _config.showUnchangedGames = _chkShowUnchanged.IsChecked == true; BackupEngine.SaveConfig(_config); RefreshCards(); };
            scanStack.Children.Add(_chkShowUnchanged);

            _chkShowUnscanned = CreateCheckBox("ShowUnscanned", _config.showUnscannedGames);
            _chkShowUnscanned.Margin = new Thickness(0, 8, 0, 0);
            _chkShowUnscanned.Click += (s, e) => { _config.showUnscannedGames = _chkShowUnscanned.IsChecked == true; BackupEngine.SaveConfig(_config); RefreshCards(); };
            scanStack.Children.Add(_chkShowUnscanned);

            var cloudLbl = CreateLabel("ExcludeCloudHeader");
            cloudLbl.Margin = new Thickness(0, 14, 0, 6);
            scanStack.Children.Add(cloudLbl);

            var cloudRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            _chkCloudEpic = CreateMiniCheckBox("Epic", _config.cloudExcludeEpic, "CloudExcludeEpicDesc", (c) => _config.cloudExcludeEpic = c);
            _chkCloudGOG = CreateMiniCheckBox("GOG", _config.cloudExcludeGOG, "CloudExcludeGOGDesc", (c) => _config.cloudExcludeGOG = c);
            _chkCloudOrigin = CreateMiniCheckBox("Origin / EA", _config.cloudExcludeOrigin, "CloudExcludeOriginDesc", (c) => _config.cloudExcludeOrigin = c);
            _chkCloudSteam = CreateMiniCheckBox("Steam", _config.cloudExcludeSteam, "CloudExcludeSteamDesc", (c) => _config.cloudExcludeSteam = c);
            _chkCloudUplay = CreateMiniCheckBox("Uplay", _config.cloudExcludeUplay, "CloudExcludeUplayDesc", (c) => _config.cloudExcludeUplay = c);

            cloudRow.Children.Add(_chkCloudEpic);
            cloudRow.Children.Add(_chkCloudGOG);
            cloudRow.Children.Add(_chkCloudOrigin);
            cloudRow.Children.Add(_chkCloudSteam);
            cloudRow.Children.Add(_chkCloudUplay);
            scanStack.Children.Add(cloudRow);

            scanBox.Child = scanStack;
            contentStack.Children.Add(scanBox);

            // Section 3: Backup (Retention, Format, Paths)
            contentStack.Children.Add(CreateSectionHeaderWithInfo("SectionBackup", "InfoBackupTitle", "InfoBackupDesc"));
            var bkpBox = CreateSettingsBox();
            var bkpStack = new StackPanel { Orientation = Orientation.Vertical };

            // Retention row (WrapPanel so the second stepper never clips on narrower panes)
            var retRow = new WrapPanel { Orientation = Orientation.Horizontal };
            var fullStepperGroup = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 18, 4) };
            var lblFull = CreateLabel("RetentionFull");
            lblFull.ToolTip = I18n.T("RetentionFullDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(lblFull, "RetentionFullDesc"));
            fullStepperGroup.Children.Add(lblFull);

            var btnMinusFull = CreateStepperButton("-", () =>
            {
                if (_config.maxZipArchivesToKeep > 1)
                {
                    _config.maxZipArchivesToKeep--;
                    _retentionFullText.Text = _config.maxZipArchivesToKeep.ToString();
                    BackupEngine.SaveConfig(_config);
                }
            });
            btnMinusFull.ToolTip = I18n.T("RetentionFullDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(btnMinusFull, "RetentionFullDesc"));
            fullStepperGroup.Children.Add(btnMinusFull);

            _retentionFullText = new TextBlock
            {
                Text = _config.maxZipArchivesToKeep.ToString(),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0),
                ToolTip = I18n.T("RetentionFullDesc")
            };
            _locToolTips.Add(new Tuple<FrameworkElement, string>(_retentionFullText, "RetentionFullDesc"));
            _retentionFullText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            fullStepperGroup.Children.Add(_retentionFullText);

            var btnPlusFull = CreateStepperButton("+", () =>
            {
                if (_config.maxZipArchivesToKeep < 30)
                {
                    _config.maxZipArchivesToKeep++;
                    _retentionFullText.Text = _config.maxZipArchivesToKeep.ToString();
                    BackupEngine.SaveConfig(_config);
                }
            });
            btnPlusFull.ToolTip = I18n.T("RetentionFullDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(btnPlusFull, "RetentionFullDesc"));
            fullStepperGroup.Children.Add(btnPlusFull);
            retRow.Children.Add(fullStepperGroup);

            var diffStepperGroup = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            var lblDiff = CreateLabel("RetentionDiff");
            lblDiff.ToolTip = I18n.T("RetentionDiffDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(lblDiff, "RetentionDiffDesc"));
            diffStepperGroup.Children.Add(lblDiff);

            var btnMinusDiff = CreateStepperButton("-", () =>
            {
                if (_config.differentialLimit > 0)
                {
                    _config.differentialLimit--;
                    _retentionDiffText.Text = _config.differentialLimit.ToString();
                    BackupEngine.SaveConfig(_config);
                }
            });
            btnMinusDiff.ToolTip = I18n.T("RetentionDiffDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(btnMinusDiff, "RetentionDiffDesc"));
            diffStepperGroup.Children.Add(btnMinusDiff);

            _retentionDiffText = new TextBlock
            {
                Text = _config.differentialLimit.ToString(),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 8, 0),
                ToolTip = I18n.T("RetentionDiffDesc")
            };
            _locToolTips.Add(new Tuple<FrameworkElement, string>(_retentionDiffText, "RetentionDiffDesc"));
            _retentionDiffText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            diffStepperGroup.Children.Add(_retentionDiffText);

            var btnPlusDiff = CreateStepperButton("+", () =>
            {
                if (_config.differentialLimit < 10)
                {
                    _config.differentialLimit++;
                    _retentionDiffText.Text = _config.differentialLimit.ToString();
                    BackupEngine.SaveConfig(_config);
                }
            });
            btnPlusDiff.ToolTip = I18n.T("RetentionDiffDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(btnPlusDiff, "RetentionDiffDesc"));
            diffStepperGroup.Children.Add(btnPlusDiff);
            retRow.Children.Add(diffStepperGroup);

            bkpStack.Children.Add(retRow);

            // Format row
            var fmtRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            var lblFmt = CreateLabel("FormatLabel");
            lblFmt.ToolTip = I18n.T("FormatDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(lblFmt, "FormatDesc"));
            fmtRow.Children.Add(lblFmt);

            _formatCombo = new ComboBox
            {
                FontSize = 13,
                MinWidth = 220,
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = I18n.T("FormatDesc")
            };
            _locToolTips.Add(new Tuple<FrameworkElement, string>(_formatCombo, "FormatDesc"));
            _formatCombo.SetResourceReference(ComboBox.BackgroundProperty, "ControlBgBrush");
            _formatCombo.SetResourceReference(ComboBox.ForegroundProperty, "TextBrush");
            _formatCombo.Items.Add(I18n.T("FormatSimple"));
            _formatCombo.Items.Add(I18n.T("FormatZip"));
            _formatCombo.Items.Add(I18n.T("FormatBoth"));
            if (_config.backupFormat == "simple") _formatCombo.SelectedIndex = 0;
            else if (_config.backupFormat == "zip") _formatCombo.SelectedIndex = 1;
            else _formatCombo.SelectedIndex = 2;

            _formatCombo.SelectionChanged += (s, e) =>
            {
                if (_suppressFormatEvent) return;
                if (_formatCombo.SelectedIndex == 0) _config.backupFormat = "simple";
                else if (_formatCombo.SelectedIndex == 1) _config.backupFormat = "zip";
                else _config.backupFormat = "both";
                _config.createZipArchive = (_config.backupFormat != "simple");
                BackupEngine.SaveConfig(_config);
            };
            fmtRow.Children.Add(_formatCombo);
            _comboBoxes.Add(_formatCombo);
            bkpStack.Children.Add(fmtRow);

            // Checkboxes
            _chkStartup = CreateCheckBox("AutoStartup", _config.autoOnStartup);
            _chkStartup.Margin = new Thickness(0, 12, 0, 0);
            _chkStartup.Click += (s, e) => { HandleAutoTaskToggle(true, _chkStartup.IsChecked == true); };
            bkpStack.Children.Add(_chkStartup);

            _chkShutdown = CreateCheckBox("AutoShutdown", _config.autoOnShutdown);
            _chkShutdown.Margin = new Thickness(0, 8, 0, 0);
            _chkShutdown.Click += (s, e) => { HandleAutoTaskToggle(false, _chkShutdown.IsChecked == true); };
            bkpStack.Children.Add(_chkShutdown);

            _chkOnlyConstructive = CreateCheckBox("OnlyConstructive", _config.onlyConstructive);
            _chkOnlyConstructive.Margin = new Thickness(0, 8, 0, 0);
            _chkOnlyConstructive.Click += (s, e) => { _config.onlyConstructive = _chkOnlyConstructive.IsChecked == true; BackupEngine.SaveConfig(_config); };
            bkpStack.Children.Add(_chkOnlyConstructive);

            _chkLightModsMode = CreateCheckBox("LightModsMode", _config.lightModsMode, "LightModsModeDesc");
            _chkLightModsMode.Margin = new Thickness(0, 8, 0, 0);
            _chkLightModsMode.Click += (s, e) => { _config.lightModsMode = _chkLightModsMode.IsChecked == true; BackupEngine.SaveConfig(_config); };
            bkpStack.Children.Add(_chkLightModsMode);

            var updRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            updRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            updRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _chkAutoUpdates = CreateCheckBox("AutoCheckUpdates", _config.autoCheckUpdates, "AutoCheckUpdatesDesc");
            _chkAutoUpdates.Click += (s, e) => { _config.autoCheckUpdates = _chkAutoUpdates.IsChecked == true; BackupEngine.SaveConfig(_config); };
            Grid.SetColumn(_chkAutoUpdates, 0);
            updRow.Children.Add(_chkAutoUpdates);
            _btnCheckUpdNow = CreateStyledButton(I18n.T("BtnCheckUpdates"), Colors.Transparent, null, 12.5, false);
            _btnCheckUpdNow.Height = 30;
            _btnCheckUpdNow.Padding = new Thickness(12, 4, 12, 4);
            _btnCheckUpdNow.Click += (s, e) => CheckUpdatesManually(_btnCheckUpdNow);
            Grid.SetColumn(_btnCheckUpdNow, 1);
            updRow.Children.Add(_btnCheckUpdNow);
            _locButtons.Add(new Tuple<Button, string>(_btnCheckUpdNow, "BtnCheckUpdates"));
            bkpStack.Children.Add(updRow);

            // Storage Path
            var pathRow = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var lblP = CreateLabel("StoragePathLabel");
            lblP.ToolTip = I18n.T("StoragePathDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(lblP, "StoragePathDesc"));
            Grid.SetColumn(lblP, 0);
            pathRow.Children.Add(lblP);

            _storagePathBox = new TextBox
            {
                Text = _config.backupFolder,
                FontSize = 13,
                Padding = new Thickness(10, 6, 10, 6),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 12, 0),
                ToolTip = BackupEngine.GetStorageRoot(_config) + "\n\n" + I18n.T("StoragePathDesc")
            };
            _storagePathBox.SetResourceReference(TextBox.BackgroundProperty, "ControlBgBrush");
            _storagePathBox.SetResourceReference(TextBox.ForegroundProperty, "TextBrush");
            _storagePathBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
            _storagePathBox.TextChanged += (s, e) =>
            {
                _config.backupFolder = _storagePathBox.Text;
                _storagePathBox.ToolTip = BackupEngine.GetStorageRoot(_config) + "\n\n" + I18n.T("StoragePathDesc");
                ScheduleConfigSave();
            };
            Grid.SetColumn(_storagePathBox, 1);
            pathRow.Children.Add(_storagePathBox);
            _textBoxes.Add(_storagePathBox);

            var btnBrowseP = CreateStyledButton(I18n.T("BtnBrowse"), Colors.Transparent, null, 13.5, false);
            btnBrowseP.Click += (s, e) =>
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    string curStorage = BackupEngine.GetStorageRoot(_config);
                    if (Directory.Exists(curStorage)) fbd.SelectedPath = curStorage;
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string writeErr;
                        if (!BackupEngine.IsDirectoryWritable(fbd.SelectedPath, out writeErr))
                        {
                            ModernAlertDialog.ShowInfo(
                                this,
                                I18n.T("StorageNotWritableTitle"),
                                I18n.T("StorageNotWritableMsg", fbd.SelectedPath, writeErr),
                                _config);
                            return;
                        }
                        _storagePathBox.Text = fbd.SelectedPath;
                    }
                }
            };
            Grid.SetColumn(btnBrowseP, 2);
            pathRow.Children.Add(btnBrowseP);
            _locButtons.Add(new Tuple<Button, string>(btnBrowseP, "BtnBrowse"));
            _btnBrowseStorage = btnBrowseP;

            bkpStack.Children.Add(pathRow);
            bkpBox.Child = bkpStack;
            contentStack.Children.Add(bkpBox);

            // Section 4: Manifest (PCGamingWiki 12 500+ Games)
            contentStack.Children.Add(CreateSectionHeaderWithInfo("SectionManifest", "InfoManifestTitle", "InfoManifestDesc"));
            var manBox = CreateSettingsBox();
            var manStack = new StackPanel { Orientation = Orientation.Vertical };

            var manUrlRow = new Grid();
            manUrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            manUrlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string initialManUrl = !string.IsNullOrWhiteSpace(_config.manifestUrl)
                ? _config.manifestUrl
                : BackupEngine.DEFAULT_MANIFEST_URL;
            _config.manifestUrl = initialManUrl;

            _manifestUrlBox = new TextBox
            {
                Text = initialManUrl,
                FontSize = 13.5,
                Padding = new Thickness(10, 6, 10, 6),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 0),
                ToolTip = initialManUrl
            };
            _manifestUrlBox.SetResourceReference(TextBox.BackgroundProperty, "ControlBgBrush");
            _manifestUrlBox.SetResourceReference(TextBox.ForegroundProperty, "TextBrush");
            _manifestUrlBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
            _manifestUrlBox.TextChanged += (s, e) =>
            {
                string txt = _manifestUrlBox.Text.Trim();
                _config.manifestUrl = !string.IsNullOrEmpty(txt) ? txt : BackupEngine.DEFAULT_MANIFEST_URL;
                _manifestUrlBox.ToolTip = _config.manifestUrl;
                ScheduleConfigSave();
            };
            _manifestUrlBox.LostFocus += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_manifestUrlBox.Text))
                {
                    _manifestUrlBox.Text = BackupEngine.DEFAULT_MANIFEST_URL;
                    _config.manifestUrl = BackupEngine.DEFAULT_MANIFEST_URL;
                    BackupEngine.SaveConfig(_config);
                }
            };
            Grid.SetColumn(_manifestUrlBox, 0);
            manUrlRow.Children.Add(_manifestUrlBox);
            _textBoxes.Add(_manifestUrlBox);

            _btnUpdateManifest = CreateStyledButton("🔄 " + I18n.T("BtnUpdateManifest"), Colors.Transparent, null, 13.5, false);
            _btnUpdateManifest.Click += async (s, e) =>
            {
                _btnUpdateManifest.IsEnabled = false;
                _btnUpdateManifest.Content = I18n.CurrentLanguage == "en" ? "⏳ Updating..." : "⏳ Обновление...";
                bool ok = false;
                await Task.Run(() =>
                {
                    ok = BackupEngine.UpdateManifest(_config);
                });
                _btnUpdateManifest.IsEnabled = true;
                _btnUpdateManifest.Content = "🔄 " + I18n.T("BtnUpdateManifest");
                _manifestCheckedText.Text = I18n.T("ManifestChecked") + " " + _config.manifestLastChecked;
                _manifestUpdatedText.Text = I18n.T("ManifestUpdated") + " " + _config.manifestLastUpdated;
                if (ok)
                {
                    ModernAlertDialog.ShowInfo(
                        this,
                        I18n.CurrentLanguage == "en" ? "Manifest" : "Манифест",
                        I18n.CurrentLanguage == "en" ? "Manifest updated successfully!\nThe 12,500+ game database is up to date." : "Манифест успешно обновлен!\nБаза данных 12 500+ игр актуальна.",
                        _config);
                }
                else
                {
                    ModernAlertDialog.ShowInfo(
                        this,
                        I18n.CurrentLanguage == "en" ? "Update Error" : "Ошибка обновления",
                        (I18n.CurrentLanguage == "en"
                            ? "Failed to update game database. Check your internet connection or manifest URL.\n\n"
                            : "Не удалось обновить базу игр. Проверьте подключение к интернету или ссылку на манифест.\n\n") + I18n.T("ManifestInvalidMsg"),
                        _config);
                }
            };
            Grid.SetColumn(_btnUpdateManifest, 1);
            manUrlRow.Children.Add(_btnUpdateManifest);
            _locButtons.Add(new Tuple<Button, string>(_btnUpdateManifest, "BtnUpdateManifest"));

            manStack.Children.Add(manUrlRow);

            var manInfoRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            _manifestCheckedText = new TextBlock
            {
                Text = I18n.T("ManifestChecked") + " " + _config.manifestLastChecked,
                FontSize = 13,
                Margin = new Thickness(0, 0, 20, 0)
            };
            _manifestCheckedText.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            manInfoRow.Children.Add(_manifestCheckedText);

            _manifestUpdatedText = new TextBlock
            {
                Text = I18n.T("ManifestUpdated") + " " + _config.manifestLastUpdated,
                FontSize = 13
            };
            _manifestUpdatedText.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            manInfoRow.Children.Add(_manifestUpdatedText);
            manStack.Children.Add(manInfoRow);

            manBox.Child = manStack;
            contentStack.Children.Add(manBox);

            // Section 5: Cloud Storage (Rclone)
            contentStack.Children.Add(CreateSectionHeaderWithInfo("SectionCloud", "InfoCloudTitle", "InfoCloudDesc"));
            var cloudBox = CreateSettingsBox();
            var clStack = new StackPanel { Orientation = Orientation.Vertical };

            // Row 1: Rclone executable path + Browse + Download
            var rclRow = new Grid();
            rclRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rclRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rclRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rclRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var lblRcl = CreateLabel("RcloneLabel");
            Grid.SetColumn(lblRcl, 0);
            rclRow.Children.Add(lblRcl);

            string initialRclText = _config.rclonePath ?? "";
            _rclonePathBox = new TextBox
            {
                Text = initialRclText,
                FontSize = 13.5,
                Padding = new Thickness(10, 6, 10, 6),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 10, 0),
                ToolTip = (!string.IsNullOrEmpty(initialRclText) ? initialRclText + "\n\n" : "") + I18n.T("RclonePathDesc")
            };
            _rclonePathBox.SetResourceReference(TextBox.BackgroundProperty, "ControlBgBrush");
            _rclonePathBox.SetResourceReference(TextBox.ForegroundProperty, "TextBrush");
            _rclonePathBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
            _rclonePathBox.TextChanged += (s, e) =>
            {
                _config.rclonePath = _rclonePathBox.Text.Trim();
                _rclonePathBox.ToolTip = (!string.IsNullOrEmpty(_config.rclonePath) ? _config.rclonePath + "\n\n" : "") + I18n.T("RclonePathDesc");
                ScheduleConfigSave();
                if (_rcloneCheckTimer == null)
                {
                    _rcloneCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                    _rcloneCheckTimer.Tick += (ts, te) =>
                    {
                        _rcloneCheckTimer.Stop();
                        UpdateRcloneStatusUI();
                    };
                }
                _rcloneCheckTimer.Stop();
                _rcloneCheckTimer.Start();
            };
            Grid.SetColumn(_rclonePathBox, 1);
            rclRow.Children.Add(_rclonePathBox);
            _textBoxes.Add(_rclonePathBox);

            var btnBrowseRcl = CreateStyledButton(I18n.T("BtnBrowseRclone"), Colors.Transparent, null, 13.5, false);
            btnBrowseRcl.Margin = new Thickness(0, 0, 8, 0);
            btnBrowseRcl.Click += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Title = I18n.CurrentLanguage == "en" ? "Select rclone.exe executable" : "Выберите исполняемый файл rclone.exe";
                    ofd.Filter = I18n.CurrentLanguage == "en" ? "Executables (*.exe)|*.exe|All files (*.*)|*.*" : "Исполняемые файлы (*.exe)|*.exe|Все файлы (*.*)|*.*";
                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        _rclonePathBox.Text = ofd.FileName;
                    }
                }
            };
            Grid.SetColumn(btnBrowseRcl, 2);
            rclRow.Children.Add(btnBrowseRcl);
            _locButtons.Add(new Tuple<Button, string>(btnBrowseRcl, "BtnBrowseRclone"));

            _btnGetRclone = CreateStyledButton(I18n.T("BtnGetRclone"), Colors.Transparent, null, 13.5, false);
            _btnGetRclone.Click += async (s, e) =>
            {
                var choice = MessageBox.Show(
                    I18n.CurrentLanguage == "en"
                        ? "Rclone is an open-source utility for backing up to Google Drive, OneDrive, Yandex, etc.\n\nWould you like to download rclone.exe automatically into the program folder?\n\n• Yes: Download automatically (1 click)\n• No: Open official download website\n• Cancel: Abort"
                        : "Rclone — бесплатная утилита для синхронизации бэкапов с Google Диск, Яндекс.Диск, OneDrive и др.\n\nСкачать rclone.exe автоматически в папку программы?\n\n• Да: Скачать автоматически (в 1 клик)\n• Нет: Открыть официальный сайт rclone.org\n• Отмена: Ничего не делать",
                    I18n.CurrentLanguage == "en" ? "Get Rclone" : "Получить Rclone",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                if (choice == MessageBoxResult.Yes)
                {
                    _btnGetRclone.IsEnabled = false;
                    _btnGetRclone.Content = I18n.CurrentLanguage == "en" ? "⏳ Downloading..." : "⏳ Скачивание...";
                    bool ok = false;
                    string appDirErr;
                    string targetDir = BackupEngine.IsDirectoryWritable(BackupEngine.AppDir, out appDirErr)
                        ? BackupEngine.AppDir
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClearCore");
                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                    string destExe = Path.Combine(targetDir, "rclone.exe");

                    await Task.Run(() =>
                    {
                        string tempZip = Path.Combine(Path.GetTempPath(), "ClearCore_rclone_" + Guid.NewGuid().ToString("N") + ".zip");
                        try
                        {
                            System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072 | (System.Net.SecurityProtocolType)12288;
                            string zipUrl = "https://downloads.rclone.org/rclone-current-windows-amd64.zip";
                            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(zipUrl);
                            req.Method = "GET";
                            req.UserAgent = "ClearCore/2.0";
                            req.Timeout = 60000;
                            req.ReadWriteTimeout = 60000;
                            using (var resp = (System.Net.HttpWebResponse)req.GetResponse())
                            using (var rs = resp.GetResponseStream())
                            using (var fs = File.Create(tempZip))
                            {
                                rs.CopyTo(fs);
                            }

                            using (var archive = System.IO.Compression.ZipFile.OpenRead(tempZip))
                            {
                                foreach (var entry in archive.Entries)
                                {
                                    if (entry.Name.Equals("rclone.exe", StringComparison.OrdinalIgnoreCase))
                                    {
                                        using (var entryStream = entry.Open())
                                        using (var outStream = File.Create(destExe))
                                        {
                                            entryStream.CopyTo(outStream);
                                        }
                                        ok = true;
                                        break;
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            BackupEngine.Log("Ошибка автоскачивания Rclone: " + ex.Message);
                        }
                        finally
                        {
                            try { if (File.Exists(tempZip)) File.Delete(tempZip); }
                            catch (Exception tex) { BackupEngine.Log("Не удалось удалить временный архив rclone: " + tex.Message); }
                        }
                    });
                    _btnGetRclone.IsEnabled = true;
                    _btnGetRclone.Content = I18n.T("BtnGetRclone");
                    if (ok && File.Exists(destExe))
                    {
                        _config.rclonePath = destExe;
                        BackupEngine.SaveConfig(_config);
                        _rclonePathBox.Text = destExe;
                        UpdateRcloneStatusUI();
                        ModernAlertDialog.ShowInfo(
                            this,
                            "Rclone",
                            I18n.CurrentLanguage == "en"
                                ? "Rclone successfully downloaded and ready to use!"
                                : "Rclone успешно скачан и готов к работе!",
                            _config);
                    }
                    else
                    {
                        ModernAlertDialog.ShowInfo(
                            this,
                            "Rclone",
                            I18n.CurrentLanguage == "en"
                                ? "Failed to download Rclone automatically. Opening official website..."
                                : "Не удалось скачать автоматически. Открываем официальный сайт...",
                            _config);
                        try { Process.Start("https://rclone.org/downloads/"); }
                        catch (Exception pex) { BackupEngine.Log("Не удалось открыть сайт rclone.org: " + pex.Message); }
                    }
                }
                else if (choice == MessageBoxResult.No)
                {
                    try { Process.Start("https://rclone.org/downloads/"); }
                    catch (Exception pex) { BackupEngine.Log("Не удалось открыть сайт rclone.org: " + pex.Message); }
                }
            };
            Grid.SetColumn(_btnGetRclone, 3);
            rclRow.Children.Add(_btnGetRclone);
            _locButtons.Add(new Tuple<Button, string>(_btnGetRclone, "BtnGetRclone"));

            clStack.Children.Add(rclRow);

            // Row 2: Status badge
            _rcloneStatusBorder = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 10, 0, 10)
            };
            _rcloneStatusText = new TextBlock
            {
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold
            };
            _rcloneStatusBorder.Child = _rcloneStatusText;
            clStack.Children.Add(_rcloneStatusBorder);

            // Row 3a: Remote dropdown (full width so labels/items never clip)
            var rclRemoteGrid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            rclRemoteGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rclRemoteGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lblRemote = CreateLabel("CloudRemoteLabel");
            lblRemote.ToolTip = I18n.T("CloudRemoteDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(lblRemote, "CloudRemoteDesc"));
            Grid.SetColumn(lblRemote, 0);
            rclRemoteGrid.Children.Add(lblRemote);

            _rcloneRemotesCombo = new ComboBox
            {
                FontSize = 13.5,
                MinWidth = 220,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = I18n.T("CloudRemoteDesc")
            };
            _locToolTips.Add(new Tuple<FrameworkElement, string>(_rcloneRemotesCombo, "CloudRemoteDesc"));
            _rcloneRemotesCombo.SetResourceReference(ComboBox.BackgroundProperty, "ControlBgBrush");
            _rcloneRemotesCombo.SetResourceReference(ComboBox.ForegroundProperty, "TextBrush");
            _rcloneRemotesCombo.SelectionChanged += (s, e) =>
            {
                if (_rcloneRemotesCombo.SelectedItem != null)
                {
                    string sel = _rcloneRemotesCombo.SelectedItem.ToString();
                    _rcloneRemotesCombo.ToolTip = sel + "\n\n" + I18n.T("CloudRemoteDesc");
                    if (!sel.StartsWith("("))
                    {
                        _config.rcloneRemote = sel;
                        BackupEngine.SaveConfig(_config);
                    }
                }
            };
            Grid.SetColumn(_rcloneRemotesCombo, 1);
            rclRemoteGrid.Children.Add(_rcloneRemotesCombo);
            _comboBoxes.Add(_rcloneRemotesCombo);
            clStack.Children.Add(rclRemoteGrid);

            // Row 3b: Rclone Arguments
            var rclArgsGrid = new Grid { Margin = new Thickness(0, 6, 0, 4) };
            rclArgsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rclArgsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var lblArgs = CreateLabel("CloudArgsLabel");
            lblArgs.ToolTip = I18n.T("CloudArgsDesc");
            _locToolTips.Add(new Tuple<FrameworkElement, string>(lblArgs, "CloudArgsDesc"));
            Grid.SetColumn(lblArgs, 0);
            rclArgsGrid.Children.Add(lblArgs);

            string initArgs = _config.rcloneArgs ?? "--fast-list --ignore-checksum";
            _rcloneArgsBox = new TextBox
            {
                Text = initArgs,
                FontSize = 13.5,
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = initArgs + "\n\n" + I18n.T("CloudArgsDesc")
            };
            _rcloneArgsBox.SetResourceReference(TextBox.BackgroundProperty, "ControlBgBrush");
            _rcloneArgsBox.SetResourceReference(TextBox.ForegroundProperty, "TextBrush");
            _rcloneArgsBox.SetResourceReference(TextBox.BorderBrushProperty, "BorderBrush");
            _rcloneArgsBox.TextChanged += (s, e) =>
            {
                _config.rcloneArgs = _rcloneArgsBox.Text.Trim();
                _rcloneArgsBox.ToolTip = _config.rcloneArgs + "\n\n" + I18n.T("CloudArgsDesc");
                ScheduleConfigSave();
            };
            Grid.SetColumn(_rcloneArgsBox, 1);
            rclArgsGrid.Children.Add(_rcloneArgsBox);
            _textBoxes.Add(_rcloneArgsBox);

            clStack.Children.Add(rclArgsGrid);

            // Row 4: Action buttons & Sync Checkbox
            var rclActionRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            _btnSyncCloudNow = CreateStyledButton(I18n.T("BtnSyncCloudNow"), Colors.Transparent, null, 13.5, false);
            _btnSyncCloudNow.Margin = new Thickness(0, 0, 14, 4);
            _btnSyncCloudNow.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_config.rcloneRemote) || _config.rcloneRemote.Trim().StartsWith("("))
                {
                    ModernAlertDialog.ShowInfo(
                        this,
                        I18n.CurrentLanguage == "en" ? "Cloud" : "Облако",
                        I18n.T("RcloneInvalidRemoteMsg"),
                        _config);
                    return;
                }
                _btnSyncCloudNow.IsEnabled = false;
                _btnSyncCloudNow.Content = "⏳ " + (I18n.CurrentLanguage == "ru" ? "Синхронизация..." : "Syncing...");
                bool ok = false;
                await Task.Run(() => { ok = BackupEngine.SyncCloud(_config, msg => BackupEngine.Log(msg)); });
                _btnSyncCloudNow.IsEnabled = true;
                _btnSyncCloudNow.Content = I18n.T("BtnSyncCloudNow");
                if (ok)
                {
                    ModernAlertDialog.ShowInfo(
                        this,
                        I18n.CurrentLanguage == "en" ? "Cloud" : "Облако",
                        I18n.CurrentLanguage == "en" ? "Cloud storage sync completed successfully!" : "Синхронизация с облачным хранилищем успешно завершена!",
                        _config);
                }
                else
                {
                    ModernAlertDialog.ShowInfo(
                        this,
                        I18n.CurrentLanguage == "en" ? "Cloud" : "Облако",
                        I18n.CurrentLanguage == "en" ? "Cloud sync failed. Check rclone settings and backup.log." : "Ошибка синхронизации с облаком. Проверьте настройки rclone и файл backup.log.",
                        _config);
                }
            };
            rclActionRow.Children.Add(_btnSyncCloudNow);
            _locButtons.Add(new Tuple<Button, string>(_btnSyncCloudNow, "BtnSyncCloudNow"));

            _chkSyncCloudOnBackup = CreateCheckBox("ChkSyncCloudOnBackup", _config.syncCloudOnBackup);
            _chkSyncCloudOnBackup.Margin = new Thickness(0, 4, 0, 4);
            _chkSyncCloudOnBackup.VerticalAlignment = VerticalAlignment.Center;
            _chkSyncCloudOnBackup.Click += (s, e) =>
            {
                _config.syncCloudOnBackup = _chkSyncCloudOnBackup.IsChecked == true;
                BackupEngine.SaveConfig(_config);
            };
            rclActionRow.Children.Add(_chkSyncCloudOnBackup);

            clStack.Children.Add(rclActionRow);

            cloudBox.Child = clStack;
            contentStack.Children.Add(cloudBox);
            UpdateRcloneStatusUI();

            // Section 6: Roots (Game Libraries)
            contentStack.Children.Add(CreateSectionHeaderWithInfo("SectionRoots", "InfoRootsTitle", "InfoRootsDesc"));
            var rootsBox = CreateSettingsBox();
            var rootsMain = new StackPanel { Orientation = Orientation.Vertical };

            _rootsStack = new StackPanel { Orientation = Orientation.Vertical };
            rootsMain.Children.Add(_rootsStack);

            var btnAddRoot = CreateStyledButton(I18n.T("BtnAddRoot"), Colors.Transparent, null, 13.5, false);
            btnAddRoot.Margin = new Thickness(0, 12, 0, 0);
            btnAddRoot.HorizontalAlignment = HorizontalAlignment.Left;
            btnAddRoot.Click += (s, e) =>
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    fbd.Description = I18n.CurrentLanguage == "en" ? "Select root game folder (Steam, Epic Games, GOG, etc.):" : "Выберите корневую папку с играми (Steam, Epic Games, GOG и др.):";
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string p = fbd.SelectedPath;
                        if (!_config.roots.Any(r => r.path.Equals(p, StringComparison.OrdinalIgnoreCase)))
                        {
                            string store = "other";
                            string pLower = p.ToLowerInvariant();
                            if (pLower.Contains("steam")) store = "steam";
                            else if (pLower.Contains("windowsapps") || pLower.Contains("xboxgames")) store = "microsoft";
                            else if (pLower.Contains("epic")) store = "epic";
                            else if (pLower.Contains("gog")) store = "gog";
                            else if (pLower.Contains("origin") || pLower.Contains("ea desktop") || pLower.Contains("ea games")) store = "origin";
                            else if (pLower.Contains("ubisoft") || pLower.Contains("uplay")) store = "uplay";

                            _config.roots.Add(new RootFolder { store = store, path = p });
                            BackupEngine.SaveConfig(_config);
                            BackupEngine.SyncScannerConfig(_config);
                            RefreshRootsList();
                        }
                    }
                }
            };
            rootsMain.Children.Add(btnAddRoot);
            _locButtons.Add(new Tuple<Button, string>(btnAddRoot, "BtnAddRoot"));

            rootsBox.Child = rootsMain;
            contentStack.Children.Add(rootsBox);

            // Section 7: Exclusions
            contentStack.Children.Add(CreateSectionHeaderWithInfo("SectionExclusions", "InfoExclusionsTitle", "InfoExclusionsDesc"));
            var exclBox = CreateSettingsBox();
            var exclStack = new StackPanel { Orientation = Orientation.Vertical };

            var lblExP = CreateLabel("ExclusionPaths");
            lblExP.FontWeight = FontWeights.Bold;
            lblExP.Margin = new Thickness(0, 0, 0, 6);
            exclStack.Children.Add(lblExP);

            _exclusionPathsStack = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 10) };
            exclStack.Children.Add(_exclusionPathsStack);

            var exclPathBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            var btnAddExFolder = CreateStyledButton(I18n.T("BtnAddExFolder"), Colors.Transparent, null, 13.5, false);
            btnAddExFolder.Margin = new Thickness(0, 0, 8, 0);
            btnAddExFolder.Click += (s, e) =>
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    fbd.Description = I18n.CurrentLanguage == "en" ? "Select folder to exclude from backup:" : "Выберите папку для исключения из резервной копии:";
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        if (!_config.exclusionPaths.Any(x => string.Equals(x, fbd.SelectedPath, StringComparison.OrdinalIgnoreCase)))
                        {
                            _config.exclusionPaths.Add(fbd.SelectedPath);
                            BackupEngine.SaveConfig(_config);
                            RefreshExclusionsList();
                        }
                    }
                }
            };
            exclPathBtns.Children.Add(btnAddExFolder);
            _locButtons.Add(new Tuple<Button, string>(btnAddExFolder, "BtnAddExFolder"));

            var btnAddExFile = CreateStyledButton(I18n.T("BtnAddExFile"), Colors.Transparent, null, 13.5, false);
            btnAddExFile.Margin = new Thickness(0, 0, 8, 0);
            btnAddExFile.Click += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Title = I18n.CurrentLanguage == "en" ? "Select file to exclude from backup:" : "Выберите файл для исключения из резервной копии:";
                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        if (!_config.exclusionPaths.Any(x => string.Equals(x, ofd.FileName, StringComparison.OrdinalIgnoreCase)))
                        {
                            _config.exclusionPaths.Add(ofd.FileName);
                            BackupEngine.SaveConfig(_config);
                            RefreshExclusionsList();
                        }
                    }
                }
            };
            exclPathBtns.Children.Add(btnAddExFile);
            _locButtons.Add(new Tuple<Button, string>(btnAddExFile, "BtnAddExFile"));

            var btnAddExManual = CreateStyledButton(I18n.T("BtnAddExManual"), Colors.Transparent, null, 13.5, false);
            btnAddExManual.Click += (s, e) =>
            {
                var dlg = new PromptDialog(
                    I18n.CurrentLanguage == "en" ? "Add Path Exclusion" : "Добавить исключение пути",
                    I18n.CurrentLanguage == "en" ? "Enter folder, file path, or mask (e.g. *.log, CrashDumps):" : "Введите путь к папке, файлу или маску (например *.log, CrashDumps):",
                    "", this, AppearanceHelper.ResolveIsLight(_config), _config);
                if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.InputText))
                {
                    string trimmedEx = dlg.InputText.Trim();
                    if (!_config.exclusionPaths.Any(x => string.Equals(x, trimmedEx, StringComparison.OrdinalIgnoreCase)))
                    {
                        _config.exclusionPaths.Add(trimmedEx);
                        BackupEngine.SaveConfig(_config);
                        RefreshExclusionsList();
                    }
                }
            };
            exclPathBtns.Children.Add(btnAddExManual);
            _locButtons.Add(new Tuple<Button, string>(btnAddExManual, "BtnAddExManual"));

            exclStack.Children.Add(exclPathBtns);

            var lblExR = CreateLabel("ExclusionRegistry");
            lblExR.FontWeight = FontWeights.Bold;
            lblExR.Margin = new Thickness(0, 0, 0, 6);
            exclStack.Children.Add(lblExR);

            _exclusionRegistryStack = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 10) };
            exclStack.Children.Add(_exclusionRegistryStack);

            var btnAddExReg = CreateStyledButton(I18n.T("BtnAddExRegistry"), Colors.Transparent, null, 13.5, false);
            btnAddExReg.HorizontalAlignment = HorizontalAlignment.Left;
            btnAddExReg.Click += (s, e) =>
            {
                var dlg = new PromptDialog(
                    I18n.CurrentLanguage == "en" ? "Registry Exclusion" : "Исключение реестра",
                    I18n.CurrentLanguage == "en" ? "Enter Windows registry key (e.g. HKEY_CURRENT_USER\\Software\\GameName\\Temp):" : "Введите ветку реестра Windows (например HKEY_CURRENT_USER\\Software\\GameName\\Temp):",
                    "HKEY_CURRENT_USER\\Software\\", this, AppearanceHelper.ResolveIsLight(_config), _config);
                if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.InputText))
                {
                    string norm = BackupEngine.NormalizeRegistryKey(dlg.InputText);
                    if (!_config.exclusionRegistry.Any(x => string.Equals(x, norm, StringComparison.OrdinalIgnoreCase)))
                    {
                        _config.exclusionRegistry.Add(norm);
                        BackupEngine.SaveConfig(_config);
                        RefreshExclusionsList();
                    }
                }
            };
            exclStack.Children.Add(btnAddExReg);
            _locButtons.Add(new Tuple<Button, string>(btnAddExReg, "BtnAddExRegistry"));

            exclBox.Child = exclStack;
            contentStack.Children.Add(exclBox);

            // Section 8: Redirects
            contentStack.Children.Add(CreateSectionHeaderWithInfo("SectionRedirects", "InfoRedirectsTitle", "InfoRedirectsDesc"));
            var redirBox = CreateSettingsBox();
            var redirStack = new StackPanel { Orientation = Orientation.Vertical };

            _chkRevRedir = CreateCheckBox("ReverseRedirects", _config.reverseRedirectsOnRestore);
            _chkRevRedir.Margin = new Thickness(0, 0, 0, 12);
            _chkRevRedir.Click += (s, e) =>
            {
                _config.reverseRedirectsOnRestore = _chkRevRedir.IsChecked == true;
                BackupEngine.SaveConfig(_config);
                BackupEngine.SyncScannerConfig(_config);
            };
            redirStack.Children.Add(_chkRevRedir);

            _redirectsStack = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 12) };
            redirStack.Children.Add(_redirectsStack);

            var btnAddRedirect = CreateStyledButton(I18n.T("BtnAddRedirect"), Colors.Transparent, null, 13.5, false);
            btnAddRedirect.HorizontalAlignment = HorizontalAlignment.Left;
            btnAddRedirect.Click += (s, e) =>
            {
                var dlg = new AddRedirectDialog(this, AppearanceHelper.ResolveIsLight(_config), _config);
                if (dlg.ShowDialog() == true)
                {
                    bool dup = _config.redirects.Any(r =>
                        string.Equals(r.source, dlg.SourcePath, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(r.target, dlg.TargetPath, StringComparison.OrdinalIgnoreCase));
                    if (!dup)
                    {
                        _config.redirects.Add(new RedirectRule(dlg.SourcePath, dlg.TargetPath));
                        BackupEngine.SaveConfig(_config);
                        RefreshRedirectsList();
                    }
                }
            };
            redirStack.Children.Add(btnAddRedirect);
            _locButtons.Add(new Tuple<Button, string>(btnAddRedirect, "BtnAddRedirect"));

            redirBox.Child = redirStack;
            contentStack.Children.Add(redirBox);

            _generalSectionCards.Clear();
            while (contentStack.Children.Count >= 2)
            {
                var header = contentStack.Children[0];
                var box = contentStack.Children[1];
                contentStack.Children.RemoveAt(0);
                contentStack.Children.RemoveAt(0);
                var secWrap = new StackPanel { Orientation = Orientation.Vertical };
                secWrap.Children.Add(header);
                secWrap.Children.Add(box);
                _generalSectionCards.Add(secWrap);
            }
            _generalLayoutHost = new Grid { Margin = new Thickness(0, 4, 14, 24) };

            _generalSettingsScroll = new ScrollViewer
            {
                Content = _generalLayoutHost,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };

            // ==========================================
            // TAB 2 STACK: ОФОРМЛЕНИЕ (APPEARANCE)
            // ==========================================
            BuildAppearanceSettingsStack();
            _appearanceLayoutHost = new Grid { Margin = new Thickness(0, 2, 14, 24) };
            _appearanceSettingsScroll = new ScrollViewer
            {
                Content = _appearanceLayoutHost,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Visibility = Visibility.Collapsed
            };

            // ==========================================
            // 2-PANE MODAL CONTAINER (SIDEBAR + CONTENT)
            // ==========================================
            _settingsModalCard = new Border
            {
                CornerRadius = new CornerRadius(18),
                BorderThickness = new Thickness(1),
                MaxWidth = 1040,
                Margin = new Thickness(40, 8, 40, 28),
                VerticalAlignment = VerticalAlignment.Stretch,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 28,
                    ShadowDepth = 6,
                    Opacity = 0.5
                }
            };

            var modalGrid = new Grid();
            modalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            modalGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Left Sidebar
            _settingsSidebarBorder = new Border
            {
                CornerRadius = new CornerRadius(18, 0, 0, 18),
                BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(16, 22, 16, 22)
            };
            var sideStack = new StackPanel { Orientation = Orientation.Vertical };

            var sideTitle = new TextBlock
            {
                Text = I18n.T("SettingsTitle"),
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(10, 0, 0, 18)
            };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(sideTitle, "SettingsTitle"));
            _sectionHeaderTexts.Add(sideTitle);
            sideStack.Children.Add(sideTitle);

            _settingsNavGeneral = CreateSettingsSidebarButton("⚙️", "SettingsTabGeneral", "GENERAL");
            _settingsNavGeneral.Click += (s, e) => SwitchSettingsSection("GENERAL");
            sideStack.Children.Add(_settingsNavGeneral);

            _settingsNavAppearance = CreateSettingsSidebarButton("🎨", "SettingsTabAppearance", "APPEARANCE");
            _settingsNavAppearance.Margin = new Thickness(0, 6, 0, 0);
            _settingsNavAppearance.Click += (s, e) => SwitchSettingsSection("APPEARANCE");
            sideStack.Children.Add(_settingsNavAppearance);

            var sideContainer = new Grid();
            sideContainer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            sideContainer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid.SetRow(sideStack, 0);
            sideContainer.Children.Add(sideStack);

            var sideLinksStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 12, 0, 0),
                Background = null
            };
            sideLinksStack.Children.Add(_btnTelegram);
            sideLinksStack.Children.Add(_btnGitHub);
            Grid.SetRow(sideLinksStack, 1);
            sideContainer.Children.Add(sideLinksStack);

            _settingsSidebarBorder.Child = sideContainer;
            Grid.SetColumn(_settingsSidebarBorder, 0);
            modalGrid.Children.Add(_settingsSidebarBorder);

            // Right Content Panel
            var rightGrid = new Grid { Margin = new Thickness(28, 22, 20, 18) };
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var rightHeaderGrid = new Grid { Margin = new Thickness(0, 0, 8, 16) };
            rightHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rightHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var rightTitleStack = new StackPanel { Orientation = Orientation.Vertical };
            _settingsRightTitle = new TextBlock
            {
                Text = I18n.T("SettingsTabGeneral"),
                FontSize = 20,
                FontWeight = FontWeights.Bold
            };
            _sectionHeaderTexts.Add(_settingsRightTitle);
            rightTitleStack.Children.Add(_settingsRightTitle);

            _settingsRightSubtitle = new TextBlock
            {
                Text = I18n.T("GeneralSubtitle"),
                FontSize = 13,
                Margin = new Thickness(0, 3, 0, 0)
            };
            _appearanceMutedTexts.Add(_settingsRightSubtitle);
            rightTitleStack.Children.Add(_settingsRightSubtitle);

            Grid.SetColumn(rightTitleStack, 0);
            rightHeaderGrid.Children.Add(rightTitleStack);

            var btnModalClose = new Button
            {
                Width = 34,
                Height = 34,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Top,
                ToolTip = I18n.CurrentLanguage == "en" ? "Close (Esc)" : "Закрыть (Esc)"
            };
            var closeTpl = new ControlTemplate(typeof(Button));
            var closeBorder = new FrameworkElementFactory(typeof(Border));
            closeBorder.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            closeBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(17));
            var closePath = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            closePath.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M0,0 L10,10 M10,0 L0,10"));
            closePath.SetValue(System.Windows.Shapes.Path.StrokeProperty, new DynamicResourceExtension("MutedTextBrush"));
            closePath.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty, 1.4);
            closePath.SetValue(System.Windows.Shapes.Path.WidthProperty, 11.0);
            closePath.SetValue(System.Windows.Shapes.Path.HeightProperty, 11.0);
            closePath.SetValue(System.Windows.Shapes.Path.StretchProperty, Stretch.Uniform);
            closeBorder.AppendChild(closePath);
            closeTpl.VisualTree = closeBorder;
            btnModalClose.Template = closeTpl;
            btnModalClose.MouseEnter += (s, e) => btnModalClose.Background = TryFindResource("ControlHoverBgBrush") as Brush;
            btnModalClose.MouseLeave += (s, e) => btnModalClose.Background = Brushes.Transparent;
            btnModalClose.Click += (s, e) => SwitchTab("BACKUP");
            Grid.SetColumn(btnModalClose, 1);
            rightHeaderGrid.Children.Add(btnModalClose);

            Grid.SetRow(rightHeaderGrid, 0);
            rightGrid.Children.Add(rightHeaderGrid);

            var rightBodyGrid = new Grid();
            rightBodyGrid.Children.Add(_generalSettingsScroll);
            rightBodyGrid.Children.Add(_appearanceSettingsScroll);
            Grid.SetRow(rightBodyGrid, 1);
            rightGrid.Children.Add(rightBodyGrid);

            Grid.SetColumn(rightGrid, 1);
            modalGrid.Children.Add(rightGrid);

            _settingsModalCard.Child = modalGrid;

            _otherView = new Grid
            {
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed
            };
            _otherView.Children.Add(_settingsModalCard);
            _otherView.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (!IsDescendantOf(e.OriginalSource as DependencyObject, _settingsModalCard))
                {
                    SwitchTab("BACKUP");
                }
            };

            ApplySettingsColumnsLayout(_isSettingsTwoColumnLayout, true);
        }

        private Button CreateSettingsSidebarButton(string icon, string locKey, string tag)
        {
            var btn = new Button
            {
                Tag = tag,
                Height = 42,
                Padding = new Thickness(14, 0, 14, 0),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new TextBlock { Text = icon, FontSize = 15, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
            var lbl = new TextBlock { Text = I18n.T(locKey), FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(lbl, locKey));
            row.Children.Add(lbl);
            btn.Content = row;

            var tpl = new ControlTemplate(typeof(Button));
            var b = new FrameworkElementFactory(typeof(Border));
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            b.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            b.AppendChild(cp);
            tpl.VisualTree = b;
            btn.Template = tpl;
            return btn;
        }

        private void SwitchSettingsSection(string section)
        {
            _activeSettingsSection = section == "APPEARANCE" ? "APPEARANCE" : "GENERAL";
            if (_generalSettingsScroll != null)
                _generalSettingsScroll.Visibility = _activeSettingsSection == "GENERAL" ? Visibility.Visible : Visibility.Collapsed;
            if (_appearanceSettingsScroll != null)
                _appearanceSettingsScroll.Visibility = _activeSettingsSection == "APPEARANCE" ? Visibility.Visible : Visibility.Collapsed;

            if (_settingsRightTitle != null)
                _settingsRightTitle.Text = I18n.T(_activeSettingsSection == "APPEARANCE" ? "SettingsTabAppearance" : "SettingsTabGeneral");
            if (_settingsRightSubtitle != null)
                _settingsRightSubtitle.Text = I18n.T(_activeSettingsSection == "APPEARANCE" ? "AppearanceSubtitle" : "GeneralSubtitle");

            UpdateSettingsSidebarTheme();
        }

        private void UpdateSettingsSidebarTheme()
        {
            var p = WindowHelper.BuildThemePalette(_config);
            Brush activeBg = p.AccentSoftBrush;
            Brush activeFg = p.TextBrush;
            Brush inactiveFg = p.MutedTextBrush;

            if (_settingsNavGeneral != null)
            {
                bool on = _activeSettingsSection == "GENERAL";
                _settingsNavGeneral.Background = on ? activeBg : Brushes.Transparent;
                _settingsNavGeneral.Foreground = on ? activeFg : inactiveFg;
            }
            if (_settingsNavAppearance != null)
            {
                bool on = _activeSettingsSection == "APPEARANCE";
                _settingsNavAppearance.Background = on ? activeBg : Brushes.Transparent;
                _settingsNavAppearance.Foreground = on ? activeFg : inactiveFg;
            }
        }

        private StackPanel BuildAppearanceSettingsStack()
        {
            var stack = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 2, 14, 24) };

            // Section Header: Visual (matched height with Wallpaper header for 2-column alignment)
            var visHeaderDock = new DockPanel { MinHeight = 32, Margin = new Thickness(0, 0, 0, 10) };
            var secVisual = new TextBlock
            {
                Text = I18n.T("AppearanceSectionVisual"),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(secVisual, "AppearanceSectionVisual"));
            _sectionHeaderTexts.Add(secVisual);
            visHeaderDock.Children.Add(secVisual);

            // Visual Settings Card
            var visCard = CreateSettingsBox();
            visCard.CornerRadius = new CornerRadius(14);
            var visStack = new StackPanel { Orientation = Orientation.Vertical };

            // 1. Mode segmented control: Light | Dark | System
            var modeSeg = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _appearanceBadges.Add(modeSeg);
            var modeRow = new StackPanel { Orientation = Orientation.Horizontal };
            _modeLightBtn = CreateSegmentModeBtn("☀️", "ModeLight", "light");
            _modeDarkBtn = CreateSegmentModeBtn("🌙", "ModeDark", "dark");
            _modeSystemBtn = CreateSegmentModeBtn("🖥️", "ModeSystem", "system");
            modeRow.Children.Add(_modeLightBtn);
            modeRow.Children.Add(_modeDarkBtn);
            modeRow.Children.Add(_modeSystemBtn);
            modeSeg.Child = modeRow;
            visStack.Children.Add(CreateAppearanceRow("ModeLabel", modeSeg, true));

            // 2. Theme Preset ComboBox
            _themePresetCombo = new ComboBox { Width = 230, FontSize = 13.5 };
            foreach (var p in AppearanceHelper.GetThemePresets())
                _themePresetCombo.Items.Add(CreateThemePresetComboItem(p.Name, p.AccentHex, p.BackgroundHex, false));
            _themePresetCombo.Items.Add(CreateThemePresetComboItem(I18n.T("ThemeCustom"), _config.accentColor, _config.backgroundColor, true));
            SelectThemePresetInCombo();
            _themePresetCombo.SelectionChanged += (s, e) =>
            {
                if (_suppressAppearanceEvents) return;
                var presets = AppearanceHelper.GetThemePresets();
                if (_themePresetCombo.SelectedIndex >= 0 && _themePresetCombo.SelectedIndex < presets.Count)
                {
                    var p = presets[_themePresetCombo.SelectedIndex];
                    _config.themePreset = p.Name;
                    _config.accentColor = p.AccentHex;
                    _config.backgroundColor = p.BackgroundHex;
                    _config.textColor = p.TextHex;
                    _config.themeMode = p.IsLight ? "light" : "dark";
                    _config.theme = p.IsLight ? "light" : "dark";
                    BackupEngine.SaveConfig(_config);
                    SyncAppearanceControls();
                    ApplyTheme(_config.theme);
                }
                else if (_themePresetCombo.SelectedIndex == presets.Count)
                {
                    _config.themePreset = "Custom";
                    if (!string.IsNullOrEmpty(_config.customAccentColor)) _config.accentColor = _config.customAccentColor;
                    if (!string.IsNullOrEmpty(_config.customBackgroundColor)) _config.backgroundColor = _config.customBackgroundColor;
                    if (!string.IsNullOrEmpty(_config.customTextColor)) _config.textColor = _config.customTextColor;
                    BackupEngine.SaveConfig(_config);
                    SyncAppearanceControls();
                    ApplyTheme(_config.theme);
                }
            };
            _comboBoxes.Add(_themePresetCombo);

            var themeRowBorder = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 12, 0, 12)
            };
            _appearanceRows.Add(themeRowBorder);
            var themeRowGrid = new Grid();
            themeRowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            themeRowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            themeRowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var themeLbl = CreateLabel("ThemePresetLabel");
            themeLbl.FontWeight = FontWeights.SemiBold;
            themeLbl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(themeLbl, 0);
            themeRowGrid.Children.Add(themeLbl);

            _cleanDaylightHintText = new TextBlock
            {
                Text = I18n.T("CleanDaylightContrastHint"),
                FontSize = 12.5,
                FontStyle = FontStyles.Italic,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(12, 0, 12, 0),
                Visibility = string.Equals(_config.themePreset, "Clean Daylight", StringComparison.OrdinalIgnoreCase)
                    ? Visibility.Visible
                    : Visibility.Collapsed
            };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(_cleanDaylightHintText, "CleanDaylightContrastHint"));
            _appearanceMutedTexts.Add(_cleanDaylightHintText);
            Grid.SetColumn(_cleanDaylightHintText, 1);
            themeRowGrid.Children.Add(_cleanDaylightHintText);

            _themePresetCombo.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_themePresetCombo, 2);
            themeRowGrid.Children.Add(_themePresetCombo);

            themeRowBorder.Child = themeRowGrid;
            visStack.Children.Add(themeRowBorder);

            // 3. Accent Color Swatch Pill + Reset
            _accentSwatchBtn = CreateColorSwatchButton(_config.accentColor, (hex) =>
            {
                _config.accentColor = hex;
                _config.customAccentColor = hex;
                _config.themePreset = "Custom";
                BackupEngine.SaveConfig(_config);
                SyncAppearanceControls();
                ApplyTheme(_config.theme);
            });
            var accentResetBtn = CreateResetColorButton(() => ResetAppearanceColor("accent"));
            visStack.Children.Add(CreateAppearanceRow("AccentLabel", WrapColorRowControls(accentResetBtn, _accentSwatchBtn), true));

            // 4. Background Color Swatch Pill + Reset
            _bgSwatchBtn = CreateColorSwatchButton(_config.backgroundColor, (hex) =>
            {
                _config.backgroundColor = hex;
                _config.customBackgroundColor = hex;
                _config.themePreset = "Custom";
                BackupEngine.SaveConfig(_config);
                SyncAppearanceControls();
                ApplyTheme(_config.theme);
            });
            var bgResetBtn = CreateResetColorButton(() => ResetAppearanceColor("background"));
            visStack.Children.Add(CreateAppearanceRow("BackgroundLabel", WrapColorRowControls(bgResetBtn, _bgSwatchBtn), true));

            // 5. Text Color Swatch Pill + Reset
            _textSwatchBtn = CreateColorSwatchButton(_config.textColor, (hex) =>
            {
                _config.textColor = hex;
                _config.customTextColor = hex;
                _config.themePreset = "Custom";
                BackupEngine.SaveConfig(_config);
                SyncAppearanceControls();
                ApplyTheme(_config.theme);
            });
            var textResetBtn = CreateResetColorButton(() => ResetAppearanceColor("text"));
            visStack.Children.Add(CreateAppearanceRow("TextColorLabel", WrapColorRowControls(textResetBtn, _textSwatchBtn), true));

            // 6. Contrast Slider (0..100)
            var contrastPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _contrastSlider = CreateModernSlider(0, 100, _config.contrast, 175);
            _contrastValBadge = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(12, 0, 0, 0), MinWidth = 46 };
            _contrastValText = new TextBlock { Text = _config.contrast.ToString(), FontSize = 13, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center };
            _labels.Add(_contrastValText);
            _contrastValBadge.Child = _contrastValText;
            _appearanceBadges.Add(_contrastValBadge);
            _contrastSlider.ValueChanged += (s, e) =>
            {
                int val = (int)Math.Round(_contrastSlider.Value);
                _contrastValText.Text = val.ToString();
                if (_suppressAppearanceEvents) return;
                _config.contrast = val;
                ScheduleConfigSave();
                ScheduleContrastApply();
            };
            contrastPanel.Children.Add(_contrastSlider);
            contrastPanel.Children.Add(_contrastValBadge);
            visStack.Children.Add(CreateAppearanceRow("ContrastLabel", contrastPanel, true));

            // 7. Glass Mode ComboBox (no BETA badge)
            _glassStyleCombo = new ComboBox { Width = 220, FontSize = 13.5 };
            _glassStyleCombo.Items.Add(I18n.T("GlassOff"));
            _glassStyleCombo.Items.Add(I18n.T("GlassTransparent"));
            _glassStyleCombo.Items.Add(I18n.T("GlassFrosted"));
            _glassStyleCombo.Items.Add(I18n.T("GlassBlurred"));
            _glassStyleCombo.Items.Add(I18n.T("GlassLiquid"));
            _glassStyleCombo.Items.Add(I18n.T("GlassLiquid3D"));
            _glassStyleCombo.SelectedIndex = GlassStyleToIndex(string.IsNullOrEmpty(_config.glassStyle) ? (_config.glassTheme ? "frosted" : "off") : _config.glassStyle);
            _glassStyleCombo.SelectionChanged += (s, e) =>
            {
                if (_suppressAppearanceEvents) return;
                string styleKey = IndexToGlassStyle(_glassStyleCombo.SelectedIndex);
                _config.glassStyle = styleKey;
                _config.glassTheme = styleKey != "off";
                BackupEngine.SaveConfig(_config);
                ApplyTheme(_config.theme);
            };
            _comboBoxes.Add(_glassStyleCombo);
            visStack.Children.Add(CreateAppearanceRow("GlassThemeLabel", _glassStyleCombo, true));

            // 8. Animated Origami Constellation Toggle + Color Swatch
            _constellationSwatchBtn = CreateColorSwatchButton(_config.constellationColor ?? "#A78BFA", (hex) =>
            {
                _config.constellationColor = hex;
                UpdateSwatchAppearance(_constellationSwatchBtn, hex);
                BackupEngine.SaveConfig(_config);
                if (_bgCanvas != null)
                    _bgCanvas.SetAccentColor(AppearanceHelper.ParseHexColor(hex, Color.FromRgb(167, 139, 250)));
            });
            _constellationSwatchBtn.Margin = new Thickness(0, 0, 12, 0);
            _constellationSwatchBtn.IsEnabled = _config.enableBackgroundAnimation;
            _constellationSwatchBtn.Opacity = _config.enableBackgroundAnimation ? 1.0 : 0.4;
            _constellationSwatchBtn.ToolTip = (I18n.CurrentLanguage == "en") ? "Constellation color" : "Цвет созвездий";

            _animBgToggleChk = CreatePillToggleSwitch(_config.enableBackgroundAnimation, (on) =>
            {
                _config.enableBackgroundAnimation = on;
                BackupEngine.SaveConfig(_config);
                if (_bgCanvas != null) _bgCanvas.IsActive = on;
                if (_constellationSwatchBtn != null)
                {
                    _constellationSwatchBtn.IsEnabled = on;
                    _constellationSwatchBtn.Opacity = on ? 1.0 : 0.4;
                }
            });
            var animBgRightPanel = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            animBgRightPanel.Children.Add(_constellationSwatchBtn);
            animBgRightPanel.Children.Add(_animBgToggleChk);
            visStack.Children.Add(CreateAppearanceRow("AnimatedBgLabel", animBgRightPanel, false));

            visCard.Child = visStack;
            var visSection = new StackPanel { Orientation = Orientation.Vertical };
            visSection.Children.Add(visHeaderDock);
            visSection.Children.Add(visCard);

            // ==========================================
            // WALLPAPER SECTION HEADER + BUTTONS
            // ==========================================
            var wpHeaderDock = new DockPanel { MinHeight = 32, Margin = new Thickness(0, 18, 0, 10) };
            _appearanceWallpaperHeader = wpHeaderDock;
            var wpTitleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var wpTitle = new TextBlock { Text = I18n.T("WallpaperTitle"), FontSize = 16, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(wpTitle, "WallpaperTitle"));
            _sectionHeaderTexts.Add(wpTitle);
            wpTitleRow.Children.Add(wpTitle);
            DockPanel.SetDock(wpTitleRow, Dock.Left);
            wpHeaderDock.Children.Add(wpTitleRow);

            var wpBtnsRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _btnChooseWallpaper = CreateMiniButton(string.IsNullOrEmpty(_config.wallpaperPath) ? I18n.T("BtnChooseWallpaper") : I18n.T("BtnReplaceWallpaper"), Colors.Transparent);
            _btnChooseWallpaper.Click += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Title = I18n.CurrentLanguage == "en" ? "Choose Wallpaper Image" : "Выберите изображение для обоев";
                    ofd.Filter = I18n.CurrentLanguage == "en" ? "Images (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp" : "Изображения (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp";
                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        _config.wallpaperPath = ofd.FileName;
                        BackupEngine.SaveConfig(_config);
                        UpdateWallpaperButtonsText();
                        UpdateWallpaperDisplay(true);
                    }
                }
            };
            wpBtnsRow.Children.Add(_btnChooseWallpaper);

            _btnRemoveWallpaper = CreateMiniButton(I18n.T("BtnRemoveWallpaper"), Colors.Transparent);
            _btnRemoveWallpaper.Visibility = string.IsNullOrEmpty(_config.wallpaperPath) ? Visibility.Collapsed : Visibility.Visible;
            _btnRemoveWallpaper.Click += (s, e) =>
            {
                _config.wallpaperPath = "";
                _wallpaperBitmap = null;
                _loadedWallpaperKey = "";
                BackupEngine.SaveConfig(_config);
                UpdateWallpaperButtonsText();
                UpdateWallpaperDisplay(true);
            };
            wpBtnsRow.Children.Add(_btnRemoveWallpaper);
            DockPanel.SetDock(wpBtnsRow, Dock.Right);
            wpHeaderDock.Children.Add(wpBtnsRow);

            // Wallpaper Settings Card
            var wpCard = CreateSettingsBox();
            wpCard.CornerRadius = new CornerRadius(14);
            var wpStack = new StackPanel { Orientation = Orientation.Vertical };

            // Live Previews Grid (Main Screen vs Settings Screen)
            var previewsGrid = new Grid { Margin = new Thickness(0, 2, 0, 14) };
            previewsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            previewsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            previewsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Preview 1: Main Screen
            var prev1Stack = new StackPanel { Orientation = Orientation.Vertical };
            var lblPrevMain = new TextBlock { Text = I18n.T("PreviewMainLabel"), FontSize = 12, Margin = new Thickness(2, 0, 0, 6) };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(lblPrevMain, "PreviewMainLabel"));
            _appearanceMutedTexts.Add(lblPrevMain);
            prev1Stack.Children.Add(lblPrevMain);

            _previewMainBlur = new System.Windows.Media.Effects.BlurEffect { Radius = _config.wallpaperBlur * 0.45 };
            _previewMainImg = new Image { Stretch = Stretch.UniformToFill, Effect = _previewMainBlur };
            _previewMainFade = new Rectangle { IsHitTestVisible = false };
            _previewMainPill = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(18, 0, 18, 12), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Stretch };
            _previewMainText = new TextBlock { Text = I18n.T("PreviewMainPlaceholder"), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(_previewMainText, "PreviewMainPlaceholder"));
            _previewMainPill.Child = _previewMainText;

            var p1Inner = new Grid { ClipToBounds = true };
            p1Inner.Children.Add(_previewMainImg);
            p1Inner.Children.Add(_previewMainFade);
            p1Inner.Children.Add(_previewMainPill);
            _previewMainCard = new Border { Height = 172, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), ClipToBounds = true, Child = p1Inner };
            prev1Stack.Children.Add(_previewMainCard);
            Grid.SetColumn(prev1Stack, 0);
            previewsGrid.Children.Add(prev1Stack);

            // Preview 2: Settings Screen
            var prev2Stack = new StackPanel { Orientation = Orientation.Vertical };
            var lblPrevSet = new TextBlock { Text = I18n.T("PreviewSettingsLabel"), FontSize = 12, Margin = new Thickness(2, 0, 0, 6) };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(lblPrevSet, "PreviewSettingsLabel"));
            _appearanceMutedTexts.Add(lblPrevSet);
            prev2Stack.Children.Add(lblPrevSet);

            _previewSettingsBlur = new System.Windows.Media.Effects.BlurEffect { Radius = _config.wallpaperBlur * 0.45 };
            _previewSettingsImg = new Image { Stretch = Stretch.UniformToFill, Effect = _previewSettingsBlur };
            _previewSettingsFade = new Rectangle { IsHitTestVisible = false };
            _previewSettingsText = new TextBlock { Text = I18n.T("PreviewSettingsOverlayText"), FontSize = 12, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 18, 0) };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(_previewSettingsText, "PreviewSettingsOverlayText"));

            var p2Inner = new Grid { ClipToBounds = true };
            p2Inner.Children.Add(_previewSettingsImg);
            p2Inner.Children.Add(_previewSettingsFade);
            p2Inner.Children.Add(_previewSettingsText);
            _previewSettingsCard = new Border { Height = 172, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), ClipToBounds = true, Child = p2Inner };
            prev2Stack.Children.Add(_previewSettingsCard);
            Grid.SetColumn(prev2Stack, 2);
            previewsGrid.Children.Add(prev2Stack);

            wpStack.Children.Add(previewsGrid);

            // Wallpaper Show On Combo
            _wpShowOnCombo = new ComboBox { Width = 220, FontSize = 13.5 };
            _wpShowOnCombo.Items.Add(I18n.T("ShowOnAll"));
            _wpShowOnCombo.Items.Add(I18n.T("ShowOnMain"));
            _wpShowOnCombo.SelectedIndex = _config.wallpaperShowOn == "main" ? 1 : 0;
            _wpShowOnCombo.SelectionChanged += (s, e) =>
            {
                if (_suppressAppearanceEvents) return;
                _config.wallpaperShowOn = _wpShowOnCombo.SelectedIndex == 1 ? "main" : "all";
                BackupEngine.SaveConfig(_config);
                UpdateWallpaperDisplay();
            };
            _comboBoxes.Add(_wpShowOnCombo);
            wpStack.Children.Add(CreateAppearanceRow("WallpaperShowOnLabel", _wpShowOnCombo, true));

            // Wallpaper Effect Combo
            _wpEffectCombo = new ComboBox { Width = 220, FontSize = 13.5 };
            _wpEffectCombo.Items.Add(I18n.T("EffectNone"));
            _wpEffectCombo.Items.Add(I18n.T("EffectDithering"));
            _wpEffectCombo.Items.Add(I18n.T("EffectAscii"));
            _wpEffectCombo.Items.Add(I18n.T("EffectHalftone"));
            _wpEffectCombo.Items.Add(I18n.T("EffectScanlines"));
            _wpEffectCombo.SelectedIndex = EffectKeyToIndex(_config.wallpaperEffect);
            _wpEffectCombo.SelectionChanged += (s, e) =>
            {
                if (_suppressAppearanceEvents) return;
                _config.wallpaperEffect = IndexToEffectKey(_wpEffectCombo.SelectedIndex);
                BackupEngine.SaveConfig(_config);
                UpdateWallpaperDisplay(true);
            };
            _comboBoxes.Add(_wpEffectCombo);
            wpStack.Children.Add(CreateAppearanceRow("WallpaperEffectLabel", _wpEffectCombo, true));

            // Wallpaper Scaling Combo
            _wpScalingCombo = new ComboBox { Width = 220, FontSize = 13.5 };
            _wpScalingCombo.Items.Add(I18n.T("ScaleFill"));
            _wpScalingCombo.Items.Add(I18n.T("ScaleFit"));
            _wpScalingCombo.Items.Add(I18n.T("ScaleFitWidth"));
            _wpScalingCombo.Items.Add(I18n.T("ScaleFitHeight"));
            _wpScalingCombo.Items.Add(I18n.T("ScaleStretch"));
            _wpScalingCombo.Items.Add(I18n.T("ScaleOriginal"));
            _wpScalingCombo.SelectedIndex = ScalingKeyToIndex(_config.wallpaperScaling);
            _wpScalingCombo.SelectionChanged += (s, e) =>
            {
                if (_suppressAppearanceEvents) return;
                _config.wallpaperScaling = IndexToScalingKey(_wpScalingCombo.SelectedIndex);
                BackupEngine.SaveConfig(_config);
                UpdateWallpaperDisplay();
            };
            _comboBoxes.Add(_wpScalingCombo);
            wpStack.Children.Add(CreateAppearanceRow("WallpaperScalingLabel", _wpScalingCombo, true));

            // Visibility Slider (0..100%)
            var opPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _wpOpacitySlider = CreateModernSlider(0, 100, _config.wallpaperOpacity, 185);
            _wpOpacityValText = new TextBlock { Text = _config.wallpaperOpacity + "%", FontSize = 13, FontWeight = FontWeights.SemiBold, Width = 44, TextAlignment = TextAlignment.Right, Margin = new Thickness(10, 0, 0, 0) };
            _appearanceMutedTexts.Add(_wpOpacityValText);
            _wpOpacitySlider.ValueChanged += (s, e) =>
            {
                int val = (int)Math.Round(_wpOpacitySlider.Value);
                _wpOpacityValText.Text = val + "%";
                if (_suppressAppearanceEvents) return;
                _config.wallpaperOpacity = val;
                ScheduleConfigSave();
                ScheduleWallpaperUpdate();
            };
            opPanel.Children.Add(_wpOpacitySlider);
            opPanel.Children.Add(_wpOpacityValText);
            wpStack.Children.Add(CreateAppearanceRow("WallpaperVisibilityLabel", opPanel, true));

            // Visibility in Settings Slider (0..100%)
            var setOpPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _wpSettingsOpacitySlider = CreateModernSlider(0, 100, _config.wallpaperSettingsOpacity, 185);
            _wpSettingsOpacityValText = new TextBlock { Text = _config.wallpaperSettingsOpacity + "%", FontSize = 13, FontWeight = FontWeights.SemiBold, Width = 44, TextAlignment = TextAlignment.Right, Margin = new Thickness(10, 0, 0, 0) };
            _appearanceMutedTexts.Add(_wpSettingsOpacityValText);
            _wpSettingsOpacitySlider.ValueChanged += (s, e) =>
            {
                int val = (int)Math.Round(_wpSettingsOpacitySlider.Value);
                _wpSettingsOpacityValText.Text = val + "%";
                if (_suppressAppearanceEvents) return;
                _config.wallpaperSettingsOpacity = val;
                ScheduleConfigSave();
                ScheduleWallpaperUpdate();
            };
            setOpPanel.Children.Add(_wpSettingsOpacitySlider);
            setOpPanel.Children.Add(_wpSettingsOpacityValText);
            wpStack.Children.Add(CreateAppearanceRow("WallpaperSettingsVisibilityLabel", setOpPanel, true));

            // Blur Slider (0..30px)
            var blurPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _wpBlurSlider = CreateModernSlider(0, 30, _config.wallpaperBlur, 185);
            _wpBlurValText = new TextBlock { Text = _config.wallpaperBlur + "px", FontSize = 13, FontWeight = FontWeights.SemiBold, Width = 44, TextAlignment = TextAlignment.Right, Margin = new Thickness(10, 0, 0, 0) };
            _appearanceMutedTexts.Add(_wpBlurValText);
            _wpBlurSlider.ValueChanged += (s, e) =>
            {
                int val = (int)Math.Round(_wpBlurSlider.Value);
                _wpBlurValText.Text = val + "px";
                if (_suppressAppearanceEvents) return;
                _config.wallpaperBlur = val;
                ScheduleConfigSave();
                ScheduleWallpaperUpdate();
            };
            blurPanel.Children.Add(_wpBlurSlider);
            blurPanel.Children.Add(_wpBlurValText);
            wpStack.Children.Add(CreateAppearanceRow("WallpaperBlurLabel", blurPanel, true));

            // Smooth Fade to Background Toggle
            _wpFadeToggleChk = CreatePillToggleSwitch(_config.wallpaperSmoothFade, (on) =>
            {
                _config.wallpaperSmoothFade = on;
                BackupEngine.SaveConfig(_config);
                UpdateWallpaperDisplay();
            });
            wpStack.Children.Add(CreateAppearanceRow("WallpaperSmoothFadeLabel", _wpFadeToggleChk, false));

            wpCard.Child = wpStack;

            var wpSection = new StackPanel { Orientation = Orientation.Vertical };
            wpSection.Children.Add(wpHeaderDock);
            wpSection.Children.Add(wpCard);

            _appearanceSectionCards.Clear();
            _appearanceSectionCards.Add(visSection);
            _appearanceSectionCards.Add(wpSection);

            return stack;
        }

        private Button CreateSegmentModeBtn(string icon, string locKey, string modeVal)
        {
            var btn = new Button
            {
                Tag = modeVal,
                Height = 30,
                Padding = new Thickness(11, 0, 11, 0),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = icon, FontSize = 12, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            var tb = new TextBlock { Text = I18n.T(locKey), FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(tb, locKey));
            sp.Children.Add(tb);
            btn.Content = sp;

            var tpl = new ControlTemplate(typeof(Button));
            var b = new FrameworkElementFactory(typeof(Border));
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            b.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            b.AppendChild(cp);
            tpl.VisualTree = b;
            btn.Template = tpl;

            btn.Click += (s, e) =>
            {
                _config.themeMode = modeVal;
                _config.theme = AppearanceHelper.ResolveIsLight(_config) ? "light" : "dark";
                if (_config.themePreset != "Custom")
                {
                    if (_config.theme == "light" && _config.backgroundColor == "#0F1117")
                    {
                        _config.themePreset = "Clean Daylight";
                        _config.accentColor = "#4F46E5";
                        _config.backgroundColor = "#F1F5F9";
                        _config.textColor = "#0F172A";
                    }
                    else if (_config.theme == "dark" && _config.backgroundColor == "#F1F5F9")
                    {
                        _config.themePreset = "ClearCore Midnight";
                        _config.accentColor = "#818CF8";
                        _config.backgroundColor = "#0F1117";
                        _config.textColor = "#F1F5F9";
                    }
                }
                BackupEngine.SaveConfig(_config);
                SyncAppearanceControls();
                ApplyTheme(_config.theme);
            };
            return btn;
        }

        private Button CreateColorSwatchButton(string initialHex, Action<string> onPicked)
        {
            var btn = new Button
            {
                Height = 32,
                MinWidth = 104,
                Padding = new Thickness(12, 0, 12, 0),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Tag = initialHex
            };
            var tb = new TextBlock { Text = initialHex, FontSize = 12.5, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Consolas, Segoe UI") };
            btn.Content = tb;

            var tpl = new ControlTemplate(typeof(Button));
            var b = new FrameworkElementFactory(typeof(Border));
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(16));
            b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            b.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            b.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            b.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            b.AppendChild(cp);
            tpl.VisualTree = b;
            btn.Template = tpl;

            btn.Click += (s, e) =>
            {
                Color cur = AppearanceHelper.ParseHexColor(btn.Tag as string, Colors.White);
                Color? picked = ModernColorPickerWindow.PickColor(this, cur, _config);
                if (picked.HasValue)
                {
                    Color c = picked.Value;
                    string hex = string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
                    btn.Tag = hex;
                    tb.Text = hex;
                    onPicked(hex);
                }
            };
            return btn;
        }

        private ComboBoxItem CreateThemePresetComboItem(string label, string accentHex, string bgHex, bool isCustomSlot)
        {
            Color accCol = AppearanceHelper.ParseHexColor(accentHex, Color.FromRgb(129, 140, 248));
            Color bgCol = AppearanceHelper.ParseHexColor(bgHex, Color.FromRgb(15, 17, 23));
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var badge = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = new SolidColorBrush(bgCol),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, accCol.R, accCol.G, accCol.B)),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var aaTxt = new TextBlock
            {
                Text = "Aa",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(accCol),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = aaTxt;
            var nameTxt = new TextBlock
            {
                Text = label,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (isCustomSlot) _themeCustomNameText = nameTxt;
            row.Children.Add(badge);
            row.Children.Add(nameTxt);
            return new ComboBoxItem { Content = row };
        }

        private Button CreateResetColorButton(Action onReset)
        {
            var tb = new TextBlock
            {
                Text = I18n.T("BtnResetColor"),
                FontSize = 12.5,
                FontWeight = FontWeights.Medium
            };
            _locTextBlocks.Add(new Tuple<TextBlock, string>(tb, "BtnResetColor"));
            _appearanceMutedTexts.Add(tb);

            var btn = new Button
            {
                Content = tb,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(6, 4, 6, 4),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                VerticalAlignment = VerticalAlignment.Center
            };
            var tpl = new ControlTemplate(typeof(Button));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            tpl.VisualTree = cp;
            btn.Template = tpl;
            btn.Click += (s, e) => onReset();
            return btn;
        }

        private static StackPanel WrapColorRowControls(Button resetBtn, Button swatchBtn)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            resetBtn.Margin = new Thickness(0, 0, 10, 0);
            sp.Children.Add(resetBtn);
            sp.Children.Add(swatchBtn);
            return sp;
        }

        private void ResetAppearanceColor(string which)
        {
            bool isLight = AppearanceHelper.ResolveIsLight(_config);
            string defAccent = isLight ? "#4F46E5" : "#818CF8";
            string defBg = isLight ? "#F1F5F9" : "#0F1117";
            string defText = isLight ? "#0F172A" : "#F1F5F9";

            var presets = AppearanceHelper.GetThemePresets();
            var matched = presets.Find(p => p.Name.Equals(_config.themePreset ?? "", StringComparison.OrdinalIgnoreCase));
            if (matched != null)
            {
                defAccent = matched.AccentHex;
                defBg = matched.BackgroundHex;
                defText = matched.TextHex;
            }

            if (which == "accent")
            {
                _config.accentColor = defAccent;
                _config.customAccentColor = defAccent;
            }
            else if (which == "background")
            {
                _config.backgroundColor = defBg;
                _config.customBackgroundColor = defBg;
            }
            else if (which == "text")
            {
                _config.textColor = defText;
                _config.customTextColor = defText;
            }

            BackupEngine.SaveConfig(_config);
            SyncAppearanceControls();
            ApplyTheme(_config.theme);
        }

        private static int GlassStyleToIndex(string key)
        {
            if (key == "transparent") return 1;
            if (key == "frosted") return 2;
            if (key == "blurred") return 3;
            if (key == "liquid") return 4;
            if (key == "liquid3d") return 5;
            return 0;
        }

        private static string IndexToGlassStyle(int idx)
        {
            if (idx == 1) return "transparent";
            if (idx == 2) return "frosted";
            if (idx == 3) return "blurred";
            if (idx == 4) return "liquid";
            if (idx == 5) return "liquid3d";
            return "off";
        }

        private static int ScalingKeyToIndex(string key)
        {
            if (key == "fit") return 1;
            if (key == "fit_width") return 2;
            if (key == "fit_height") return 3;
            if (key == "stretch") return 4;
            if (key == "original") return 5;
            return 0;
        }

        private static string IndexToScalingKey(int idx)
        {
            if (idx == 1) return "fit";
            if (idx == 2) return "fit_width";
            if (idx == 3) return "fit_height";
            if (idx == 4) return "stretch";
            if (idx == 5) return "original";
            return "fill";
        }

        private CheckBox CreatePillToggleSwitch(bool initialVal, Action<bool> onToggled)
        {
            var chk = new CheckBox
            {
                IsChecked = initialVal,
                Cursor = Cursors.Hand,
                FocusVisualStyle = null
            };

            var tpl = new ControlTemplate(typeof(CheckBox));
            var track = new FrameworkElementFactory(typeof(Border));
            track.Name = "SwitchTrack";
            track.SetValue(Border.WidthProperty, 44.0);
            track.SetValue(Border.HeightProperty, 24.0);
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            track.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("TrackBrush"));
            track.SetValue(Border.PaddingProperty, new Thickness(3));

            var thumb = new FrameworkElementFactory(typeof(Border));
            thumb.Name = "SwitchThumb";
            thumb.SetValue(Border.WidthProperty, 18.0);
            thumb.SetValue(Border.HeightProperty, 18.0);
            thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            thumb.SetValue(Border.BackgroundProperty, new DynamicResourceExtension("TextBrush"));
            thumb.SetValue(Border.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            track.AppendChild(thumb);

            var triggerOn = new Trigger { Property = CheckBox.IsCheckedProperty, Value = true };
            triggerOn.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentBrush"), "SwitchTrack"));
            triggerOn.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("AccentOnTextBrush"), "SwitchThumb"));
            triggerOn.Setters.Add(new Setter(Border.HorizontalAlignmentProperty, HorizontalAlignment.Right, "SwitchThumb"));
            tpl.Triggers.Add(triggerOn);

            tpl.VisualTree = track;
            chk.Template = tpl;
            chk.Click += (s, e) => onToggled(chk.IsChecked == true);
            return chk;
        }

        private Slider CreateModernSlider(double min, double max, double val, double width)
        {
            var sl = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = val,
                Width = width,
                IsSnapToTickEnabled = true,
                TickFrequency = 1,
                IsMoveToPointEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };

            string sliderXaml = @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
                 TargetType='{x:Type Slider}'>
    <Grid VerticalAlignment='Center' Height='22' Background='Transparent'>
        <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton>
                <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                    <RepeatButton.Template>
                        <ControlTemplate TargetType='RepeatButton'>
                            <Border Height='22' Background='Transparent'>
                                <Border Height='4' CornerRadius='2' Background='{DynamicResource AccentBrush}' VerticalAlignment='Center'/>
                            </Border>
                        </ControlTemplate>
                    </RepeatButton.Template>
                </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
                <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
                    <RepeatButton.Template>
                        <ControlTemplate TargetType='RepeatButton'>
                            <Border Height='22' Background='Transparent'>
                                <Border Height='4' CornerRadius='2' Background='{DynamicResource TrackBrush}' VerticalAlignment='Center'/>
                            </Border>
                        </ControlTemplate>
                    </RepeatButton.Template>
                </RepeatButton>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
                <Thumb>
                    <Thumb.Template>
                        <ControlTemplate TargetType='Thumb'>
                            <Ellipse Width='16' Height='16' Fill='{DynamicResource TextBrush}' Stroke='{DynamicResource AccentBrush}' StrokeThickness='2'/>
                        </ControlTemplate>
                    </Thumb.Template>
                </Thumb>
            </Track.Thumb>
        </Track>
    </Grid>
</ControlTemplate>";
            try { sl.Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(sliderXaml); } catch { }

            Action<System.Windows.Input.MouseEventArgs> seekToMouse = (me) =>
            {
                double w = sl.ActualWidth;
                if (w <= 0) return;
                double ratio = Math.Max(0.0, Math.Min(1.0, me.GetPosition(sl).X / w));
                double next = Math.Round(min + ratio * (max - min));
                if (Math.Abs(sl.Value - next) > 0.01)
                    sl.Value = next;
            };
            sl.PreviewMouseLeftButtonDown += (s, e) =>
            {
                seekToMouse(e);
                sl.CaptureMouse();
                e.Handled = true;
            };
            sl.PreviewMouseMove += (s, e) =>
            {
                if (sl.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
                    seekToMouse(e);
            };
            sl.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (sl.IsMouseCaptured)
                {
                    sl.ReleaseMouseCapture();
                    e.Handled = true;
                }
            };
            return sl;
        }

        private Border CreateAppearanceRow(string locKey, UIElement control, bool bottomBorder)
        {
            var row = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, bottomBorder ? 1 : 0),
                Padding = new Thickness(0, 15, 0, 15)
            };
            if (bottomBorder) _appearanceRows.Add(row);
            var dock = new DockPanel();
            var lbl = CreateLabel(locKey);
            lbl.FontWeight = FontWeights.SemiBold;
            lbl.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(lbl, Dock.Left);
            dock.Children.Add(lbl);

            var rightWrap = new Grid { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            rightWrap.Children.Add(control);
            dock.Children.Add(rightWrap);

            row.Child = dock;
            return row;
        }

        private Border CreateAppearanceRowWithBadge(string locKey, string badgeLocKey, UIElement control, bool bottomBorder)
        {
            var row = new Border
            {
                BorderThickness = new Thickness(0, 0, 0, bottomBorder ? 1 : 0),
                Padding = new Thickness(0, 15, 0, 15)
            };
            if (bottomBorder) _appearanceRows.Add(row);
            var dock = new DockPanel();
            var leftStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var lbl = CreateLabel(locKey);
            lbl.FontWeight = FontWeights.SemiBold;
            lbl.VerticalAlignment = VerticalAlignment.Center;
            leftStack.Children.Add(lbl);

            var badge = CreateAccentTagBadge(badgeLocKey);
            badge.Margin = new Thickness(8, 0, 0, 0);
            leftStack.Children.Add(badge);

            DockPanel.SetDock(leftStack, Dock.Left);
            dock.Children.Add(leftStack);

            var rightWrap = new Grid { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            rightWrap.Children.Add(control);
            dock.Children.Add(rightWrap);

            row.Child = dock;
            return row;
        }

        private Border CreateAccentTagBadge(string locKey)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 2, 8, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            b.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
            var tb = new TextBlock
            {
                Text = I18n.T(locKey),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "AccentLightBrush");
            _locTextBlocks.Add(new Tuple<TextBlock, string>(tb, locKey));
            b.Child = tb;
            return b;
        }

        private static int EffectKeyToIndex(string key)
        {
            if (key == "dithering") return 1;
            if (key == "ascii") return 2;
            if (key == "halftone") return 3;
            if (key == "scanlines") return 4;
            return 0;
        }

        private static string IndexToEffectKey(int idx)
        {
            if (idx == 1) return "dithering";
            if (idx == 2) return "ascii";
            if (idx == 3) return "halftone";
            if (idx == 4) return "scanlines";
            return "none";
        }

        private void SelectThemePresetInCombo()
        {
            if (_themePresetCombo == null) return;
            var presets = AppearanceHelper.GetThemePresets();
            int idx = presets.FindIndex(p => p.Name.Equals(_config.themePreset ?? "", StringComparison.OrdinalIgnoreCase));
            _themePresetCombo.SelectedIndex = idx >= 0 ? idx : presets.Count;
        }

        private void SyncAppearanceControls()
        {
            _suppressAppearanceEvents = true;
            try
            {
                SelectThemePresetInCombo();
                if (_cleanDaylightHintText != null)
                {
                    _cleanDaylightHintText.Visibility = string.Equals(_config.themePreset, "Clean Daylight", StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }
                UpdateSwatchAppearance(_accentSwatchBtn, _config.accentColor);
                UpdateSwatchAppearance(_bgSwatchBtn, _config.backgroundColor);
                UpdateSwatchAppearance(_textSwatchBtn, _config.textColor);
                if (_contrastSlider != null) _contrastSlider.Value = _config.contrast;
                if (_contrastValText != null) _contrastValText.Text = _config.contrast.ToString();
                if (_glassStyleCombo != null)
                {
                    string gs = string.IsNullOrEmpty(_config.glassStyle) ? (_config.glassTheme ? "frosted" : "off") : _config.glassStyle;
                    _glassStyleCombo.SelectedIndex = GlassStyleToIndex(gs);
                }
                if (_wpScalingCombo != null)
                    _wpScalingCombo.SelectedIndex = ScalingKeyToIndex(_config.wallpaperScaling);
                if (_animBgToggleChk != null) _animBgToggleChk.IsChecked = _config.enableBackgroundAnimation;
                UpdateSwatchAppearance(_constellationSwatchBtn, _config.constellationColor ?? "#A78BFA");
                if (_constellationSwatchBtn != null)
                {
                    _constellationSwatchBtn.IsEnabled = _config.enableBackgroundAnimation;
                    _constellationSwatchBtn.Opacity = _config.enableBackgroundAnimation ? 1.0 : 0.4;
                }
            }
            finally { _suppressAppearanceEvents = false; }
        }

        private static void UpdateSwatchAppearance(Button btn, string hex)
        {
            if (btn == null) return;
            btn.Tag = hex;
            var tb = btn.Content as TextBlock;
            if (tb != null) tb.Text = hex;
            Color c = AppearanceHelper.ParseHexColor(hex, Color.FromRgb(129, 140, 248));
            double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
            btn.Background = new SolidColorBrush(c);
            btn.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255));
            btn.Foreground = lum > 0.6 ? new SolidColorBrush(Color.FromRgb(15, 23, 42)) : Brushes.White;
        }

        private void UpdateWallpaperButtonsText()
        {
            if (_btnChooseWallpaper != null)
                _btnChooseWallpaper.Content = string.IsNullOrEmpty(_config.wallpaperPath) ? I18n.T("BtnChooseWallpaper") : I18n.T("BtnReplaceWallpaper");
            if (_btnRemoveWallpaper != null)
            {
                _btnRemoveWallpaper.Content = I18n.T("BtnRemoveWallpaper");
                _btnRemoveWallpaper.Visibility = string.IsNullOrEmpty(_config.wallpaperPath) ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private void UpdateWallpaperDisplay(bool forceReloadBitmap = false)
        {
            string key = (_config.wallpaperPath ?? "") + "|" + (_config.wallpaperEffect ?? "none");
            if (forceReloadBitmap || _loadedWallpaperKey != key)
            {
                _loadedWallpaperKey = key;
                int mySeq = ++_wallpaperLoadSeq;
                string wpPath = _config.wallpaperPath;
                string wpEffect = _config.wallpaperEffect ?? "none";

                if (string.IsNullOrWhiteSpace(wpPath) || !File.Exists(wpPath))
                {
                    _wallpaperBitmap = null;
                    if (_wallpaperImage != null) _wallpaperImage.Source = null;
                    if (_previewMainImg != null) _previewMainImg.Source = null;
                    if (_previewSettingsImg != null) _previewSettingsImg.Source = null;
                }
                else
                {
                    Task.Run(() =>
                    {
                        var bmp = AppearanceHelper.BuildWallpaperSource(wpPath, wpEffect);
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (mySeq != _wallpaperLoadSeq) return;
                            _wallpaperBitmap = bmp;
                            if (_wallpaperImage != null) _wallpaperImage.Source = bmp;
                            if (_previewMainImg != null) _previewMainImg.Source = bmp;
                            if (_previewSettingsImg != null) _previewSettingsImg.Source = bmp;
                            ApplyWallpaperScalingAll();
                        }));
                    });
                }
            }

            ApplyWallpaperScalingAll();
            bool hasWp = !string.IsNullOrWhiteSpace(_config.wallpaperPath) && File.Exists(_config.wallpaperPath);
            double mainOpacity = hasWp ? (_config.wallpaperOpacity / 100.0) : 0.0;
            double settingsOpacity = hasWp ? (_config.wallpaperSettingsOpacity / 100.0) : 0.0;
            bool inSettings = _activeTab == "OTHER";
            double activeOpacity = inSettings
                ? (_config.wallpaperShowOn == "main" ? 0.0 : settingsOpacity)
                : mainOpacity;

            if (_wallpaperImage != null)
                _wallpaperImage.Opacity = activeOpacity;
            double glassBlur = WindowHelper.BuildThemePalette(_config).GlassBackdropBlurRadius;
            if (_wallpaperBlurEffect != null) _wallpaperBlurEffect.Radius = _config.wallpaperBlur + glassBlur;
            if (_bgCanvas != null && _bgBackdropBlurEffect != null)
            {
                _bgBackdropBlurEffect.Radius = glassBlur;
                _bgCanvas.Effect = glassBlur > 0.1 ? _bgBackdropBlurEffect : null;
            }
            if (_previewMainImg != null) _previewMainImg.Opacity = mainOpacity;
            if (_previewSettingsImg != null) _previewSettingsImg.Opacity = _config.wallpaperShowOn == "main" ? 0.0 : settingsOpacity;
            if (_previewMainBlur != null) _previewMainBlur.Radius = _config.wallpaperBlur * 0.45 + glassBlur * 0.35;
            if (_previewSettingsBlur != null) _previewSettingsBlur.Radius = _config.wallpaperBlur * 0.45 + glassBlur * 0.35;

            Color bgCol = AppearanceHelper.ParseHexColor(_config.backgroundColor, Color.FromRgb(15, 17, 23));
            if (_wallpaperFadeRect != null)
            {
                if (_config.wallpaperSmoothFade && hasWp && activeOpacity > 0.01)
                {
                    var grad = new LinearGradientBrush(Color.FromArgb(0, bgCol.R, bgCol.G, bgCol.B), Color.FromArgb(245, bgCol.R, bgCol.G, bgCol.B), 90);
                    _wallpaperFadeRect.Fill = grad;
                    _wallpaperFadeRect.Visibility = Visibility.Visible;
                }
                else
                {
                    _wallpaperFadeRect.Visibility = Visibility.Collapsed;
                }
            }
            if (_previewMainFade != null && _previewSettingsFade != null)
            {
                var pGrad = new LinearGradientBrush(Color.FromArgb(0, bgCol.R, bgCol.G, bgCol.B), Color.FromArgb(235, bgCol.R, bgCol.G, bgCol.B), 90);
                Visibility pVis = (_config.wallpaperSmoothFade && hasWp) ? Visibility.Visible : Visibility.Collapsed;
                _previewMainFade.Fill = pGrad;
                _previewMainFade.Visibility = pVis;
                _previewSettingsFade.Fill = pGrad;
                _previewSettingsFade.Visibility = pVis;
            }
        }

        private void ApplyWallpaperScalingAll()
        {
            string mode = _config != null ? (_config.wallpaperScaling ?? "fill") : "fill";
            double mainW = (_wallpaperLayer != null && _wallpaperLayer.ActualWidth > 1) ? _wallpaperLayer.ActualWidth : ActualWidth;
            double mainH = (_wallpaperLayer != null && _wallpaperLayer.ActualHeight > 1) ? _wallpaperLayer.ActualHeight : ActualHeight;
            ApplySingleWallpaperScaling(_wallpaperImage, _wallpaperBitmap, mode, mainW, mainH);

            double pMainW = (_previewMainCard != null && _previewMainCard.ActualWidth > 1) ? _previewMainCard.ActualWidth : 280;
            double pMainH = (_previewMainCard != null && _previewMainCard.ActualHeight > 1) ? _previewMainCard.ActualHeight : 140;
            ApplySingleWallpaperScaling(_previewMainImg, _wallpaperBitmap, mode, pMainW, pMainH);

            double pSetW = (_previewSettingsCard != null && _previewSettingsCard.ActualWidth > 1) ? _previewSettingsCard.ActualWidth : 280;
            double pSetH = (_previewSettingsCard != null && _previewSettingsCard.ActualHeight > 1) ? _previewSettingsCard.ActualHeight : 140;
            ApplySingleWallpaperScaling(_previewSettingsImg, _wallpaperBitmap, mode, pSetW, pSetH);
        }

        private static void ApplySingleWallpaperScaling(Image img, System.Windows.Media.Imaging.BitmapSource bmp, string mode, double containerW, double containerH)
        {
            if (img == null) return;
            if (mode == "fit")
            {
                img.Stretch = Stretch.Uniform;
                img.Width = double.NaN;
                img.Height = double.NaN;
            }
            else if (mode == "stretch")
            {
                img.Stretch = Stretch.Fill;
                img.Width = double.NaN;
                img.Height = double.NaN;
            }
            else if (mode == "original")
            {
                img.Stretch = Stretch.None;
                img.Width = double.NaN;
                img.Height = double.NaN;
            }
            else if (mode == "fit_width" && bmp != null && bmp.PixelWidth > 0 && containerW > 1)
            {
                img.Stretch = Stretch.Fill;
                img.Width = containerW;
                img.Height = containerW * ((double)bmp.PixelHeight / bmp.PixelWidth);
            }
            else if (mode == "fit_height" && bmp != null && bmp.PixelHeight > 0 && containerH > 1)
            {
                img.Stretch = Stretch.Fill;
                img.Height = containerH;
                img.Width = containerH * ((double)bmp.PixelWidth / bmp.PixelHeight);
            }
            else
            {
                img.Stretch = Stretch.UniformToFill;
                img.Width = double.NaN;
                img.Height = double.NaN;
            }
        }

        private static bool IsDescendantOf(DependencyObject node, DependencyObject ancestor)
        {
            while (node != null)
            {
                if (node == ancestor) return true;
                node = VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node);
            }
            return false;
        }

        private Button CreateNeutralSettingsDeleteButton(string toolTip)
        {
            var btn = new Button
            {
                Content = "✕",
                ToolTip = toolTip,
                Width = 34,
                Height = 34,
                FontSize = 13,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            btn.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush");
            btn.SetResourceReference(Button.BorderBrushProperty, "BorderBrush");
            btn.SetResourceReference(Button.ForegroundProperty, "MutedTextBrush");
            WindowHelper.RoundButton(btn, 10);
            btn.MouseEnter += (s, e) =>
            {
                btn.SetResourceReference(Button.BackgroundProperty, "ControlHoverBgBrush");
                btn.SetResourceReference(Button.ForegroundProperty, "TextBrush");
            };
            btn.MouseLeave += (s, e) =>
            {
                btn.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush");
                btn.SetResourceReference(Button.ForegroundProperty, "MutedTextBrush");
            };
            return btn;
        }

        private void RefreshRootsList()
        {
            if (_rootsStack == null) return;
            foreach (var oldTb in _rootTextBoxes) _textBoxes.Remove(oldTb);
            foreach (var oldCb in _rootComboBoxes) _comboBoxes.Remove(oldCb);
            _rootTextBoxes.Clear();
            _rootComboBoxes.Clear();
            _rootsStack.Children.Clear();

            var p = WindowHelper.BuildThemePalette(_config);

            foreach (var root in _config.roots)
            {
                var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(155) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                string expRoot = BackupEngine.ExpandPortablePath(root.path ?? "");
                bool rootExists = !string.IsNullOrWhiteSpace(expRoot) && Directory.Exists(expRoot);

                var txtPath = new TextBox
                {
                    Text = root.path,
                    FontSize = 13,
                    Background = p.ControlBgBrush,
                    Foreground = p.TextBrush,
                    BorderBrush = p.BorderBrush,
                    Padding = new Thickness(8, 5, 8, 5),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0),
                    ToolTip = rootExists ? root.path : (root.path + "\n\n" + I18n.T("RootMissingTip"))
                };
                var capturedRootForTxt = root;
                txtPath.TextChanged += (s, e) =>
                {
                    capturedRootForTxt.path = txtPath.Text;
                    string ex = BackupEngine.ExpandPortablePath(txtPath.Text ?? "");
                    bool exOk = !string.IsNullOrWhiteSpace(ex) && Directory.Exists(ex);
                    txtPath.ToolTip = exOk ? txtPath.Text : (txtPath.Text + "\n\n" + I18n.T("RootMissingTip"));
                    ScheduleConfigSave();
                };
                Grid.SetColumn(txtPath, 0);
                row.Children.Add(txtPath);
                _textBoxes.Add(txtPath);
                _rootTextBoxes.Add(txtPath);

                var comboStore = new ComboBox
                {
                    Background = p.ControlBgBrush,
                    Foreground = p.TextBrush,
                    FontSize = 12.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                };
                comboStore.Items.Add("Microsoft");
                comboStore.Items.Add("Steam");
                comboStore.Items.Add("Epic Games");
                comboStore.Items.Add("GOG");
                comboStore.Items.Add("EA / Origin");
                comboStore.Items.Add("Ubisoft / Uplay");
                comboStore.Items.Add(I18n.CurrentLanguage == "en" ? "Other" : "Другое");

                string st = (root.store ?? "").ToLowerInvariant();
                if (st == "microsoft") comboStore.SelectedIndex = 0;
                else if (st == "steam") comboStore.SelectedIndex = 1;
                else if (st == "epic") comboStore.SelectedIndex = 2;
                else if (st == "gog") comboStore.SelectedIndex = 3;
                else if (st == "origin") comboStore.SelectedIndex = 4;
                else if (st == "uplay") comboStore.SelectedIndex = 5;
                else comboStore.SelectedIndex = 6;

                var capturedRootForCombo = root;
                comboStore.SelectionChanged += (s, e) =>
                {
                    if (comboStore.SelectedIndex == 0) capturedRootForCombo.store = "microsoft";
                    else if (comboStore.SelectedIndex == 1) capturedRootForCombo.store = "steam";
                    else if (comboStore.SelectedIndex == 2) capturedRootForCombo.store = "epic";
                    else if (comboStore.SelectedIndex == 3) capturedRootForCombo.store = "gog";
                    else if (comboStore.SelectedIndex == 4) capturedRootForCombo.store = "origin";
                    else if (comboStore.SelectedIndex == 5) capturedRootForCombo.store = "uplay";
                    else capturedRootForCombo.store = "other";
                    BackupEngine.SaveConfig(_config);
                };
                Grid.SetColumn(comboStore, 1);
                row.Children.Add(comboStore);
                _comboBoxes.Add(comboStore);
                _rootComboBoxes.Add(comboStore);

                var btnDelete = CreateNeutralSettingsDeleteButton(I18n.CurrentLanguage == "en" ? "Remove this path" : "Удалить этот путь");
                var capturedRootForDel = root;
                btnDelete.Click += (s, e) =>
                {
                    _config.roots.Remove(capturedRootForDel);
                    BackupEngine.SaveConfig(_config);
                    RefreshRootsList();
                };
                Grid.SetColumn(btnDelete, 2);
                row.Children.Add(btnDelete);

                _rootsStack.Children.Add(row);
            }
        }

        private void UpdateRcloneStatusUI()
        {
            if (_rcloneStatusBorder == null || _rcloneStatusText == null) return;
            int seq = Interlocked.Increment(ref _rcloneCheckSeq);
            var cfgSnapshot = _config;

            Task.Run(() =>
            {
                string rclPath = null;
                string ver = null;
                List<string> remotes = null;
                try
                {
                    rclPath = BackupEngine.FindRclonePath(cfgSnapshot);
                    if (!string.IsNullOrEmpty(rclPath) && File.Exists(rclPath))
                    {
                        ver = BackupEngine.GetRcloneVersion(rclPath);
                        remotes = BackupEngine.GetRcloneRemotes(rclPath);
                    }
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка проверки статуса Rclone: " + ex.Message);
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (seq != _rcloneCheckSeq || _rcloneStatusBorder == null || _rcloneStatusText == null) return;
                        var p = WindowHelper.BuildThemePalette(_config);

                        if (!string.IsNullOrEmpty(rclPath) && File.Exists(rclPath))
                        {
                            string verDisplay = !string.IsNullOrEmpty(ver) ? ver : (I18n.CurrentLanguage == "en" ? "available" : "доступен");
                            _rcloneStatusText.Text = string.Format(I18n.T("RcloneFound"), verDisplay);
                            _rcloneStatusText.Foreground = p.AccentLightBrush;
                            _rcloneStatusBorder.Background = p.AccentSoftBrush;
                            _rcloneStatusBorder.BorderBrush = p.AccentBorderBrush;
                            _rcloneStatusBorder.BorderThickness = new Thickness(1);

                            if (_btnSyncCloudNow != null) _btnSyncCloudNow.IsEnabled = true;

                            if (_rcloneRemotesCombo != null)
                            {
                                _rcloneRemotesCombo.Items.Clear();
                                if (remotes != null && remotes.Count > 0)
                                {
                                    foreach (var rem in remotes) _rcloneRemotesCombo.Items.Add(rem);
                                    if (!string.IsNullOrEmpty(_config.rcloneRemote) && _rcloneRemotesCombo.Items.Contains(_config.rcloneRemote))
                                        _rcloneRemotesCombo.SelectedItem = _config.rcloneRemote;
                                    else
                                        _rcloneRemotesCombo.SelectedIndex = 0;
                                }
                                else
                                {
                                    _rcloneRemotesCombo.Items.Add(I18n.CurrentLanguage == "en" ? "(no remotes configured)" : "(нет настроенных remotes)");
                                    _rcloneRemotesCombo.SelectedIndex = 0;
                                }
                            }
                        }
                        else
                        {
                            _rcloneStatusText.Text = I18n.T("RcloneNotFound");
                            _rcloneStatusText.SetResourceReference(TextBlock.ForegroundProperty, "SubtleTextBrush");
                            _rcloneStatusBorder.CornerRadius = new CornerRadius(10);
                            _rcloneStatusBorder.SetResourceReference(Border.BackgroundProperty, "ControlBgBrush");
                            _rcloneStatusBorder.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                            _rcloneStatusBorder.BorderThickness = new Thickness(1);

                            if (_btnSyncCloudNow != null) _btnSyncCloudNow.IsEnabled = false;
                            if (_rcloneRemotesCombo != null)
                            {
                                _rcloneRemotesCombo.Items.Clear();
                                _rcloneRemotesCombo.Items.Add(I18n.CurrentLanguage == "en" ? "(rclone unavailable)" : "(rclone недоступен)");
                                _rcloneRemotesCombo.SelectedIndex = 0;
                            }
                        }
                    }));
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка обновления UI статуса Rclone: " + ex.Message);
                }
            });
        }

        private void RefreshExclusionsList()
        {
            if (_exclusionPathsStack == null || _exclusionRegistryStack == null) return;
            _exclusionPathsStack.Children.Clear();
            _exclusionRegistryStack.Children.Clear();

            var p = WindowHelper.BuildThemePalette(_config);

            // 1. Paths exclusions
            if (_config.exclusionPaths == null || _config.exclusionPaths.Count == 0)
            {
                _exclusionPathsStack.Children.Add(new TextBlock
                {
                    Text = I18n.T("NoExclusions"),
                    FontSize = 14,
                    Foreground = p.MutedTextBrush,
                    Margin = new Thickness(4, 4, 0, 8)
                });
            }
            else
            {
                foreach (var path in _config.exclusionPaths.ToList())
                {
                    var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var pBorder = new Border
                    {
                        Background = p.ControlBgBrush,
                        BorderBrush = p.BorderBrush,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(10, 6, 10, 6),
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    var pText = new TextBlock
                    {
                        Text = "📁  " + path,
                        FontSize = 13.5,
                        Foreground = p.TextBrush,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        ToolTip = path
                    };
                    pBorder.Child = pText;
                    Grid.SetColumn(pBorder, 0);
                    row.Children.Add(pBorder);

                    var btnDel = CreateNeutralSettingsDeleteButton(I18n.CurrentLanguage == "en" ? "Remove exclusion" : "Удалить исключение");
                    string captured = path;
                    btnDel.Click += (s, e) =>
                    {
                        _config.exclusionPaths.Remove(captured);
                        BackupEngine.SaveConfig(_config);
                        BackupEngine.SyncScannerConfig(_config);
                        RefreshExclusionsList();
                    };
                    Grid.SetColumn(btnDel, 1);
                    row.Children.Add(btnDel);

                    _exclusionPathsStack.Children.Add(row);
                }
            }

            // 2. Registry exclusions
            if (_config.exclusionRegistry == null || _config.exclusionRegistry.Count == 0)
            {
                _exclusionRegistryStack.Children.Add(new TextBlock
                {
                    Text = I18n.T("NoExclusions"),
                    FontSize = 14,
                    Foreground = p.MutedTextBrush,
                    Margin = new Thickness(4, 4, 0, 8)
                });
            }
            else
            {
                foreach (var reg in _config.exclusionRegistry.ToList())
                {
                    var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var rBorder = new Border
                    {
                        Background = p.ControlBgBrush,
                        BorderBrush = p.BorderBrush,
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(4),
                        Padding = new Thickness(10, 6, 10, 6),
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    var rText = new TextBlock
                    {
                        Text = "🔑  " + reg,
                        FontSize = 13.5,
                        Foreground = p.TextBrush,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        ToolTip = reg
                    };
                    rBorder.Child = rText;
                    Grid.SetColumn(rBorder, 0);
                    row.Children.Add(rBorder);

                    var btnDel = CreateNeutralSettingsDeleteButton(I18n.CurrentLanguage == "en" ? "Remove exclusion" : "Удалить исключение");
                    string capturedReg = reg;
                    btnDel.Click += (s, e) =>
                    {
                        _config.exclusionRegistry.Remove(capturedReg);
                        BackupEngine.SaveConfig(_config);
                        BackupEngine.SyncScannerConfig(_config);
                        RefreshExclusionsList();
                    };
                    Grid.SetColumn(btnDel, 1);
                    row.Children.Add(btnDel);

                    _exclusionRegistryStack.Children.Add(row);
                }
            }
        }

        private void RefreshRedirectsList()
        {
            if (_redirectsStack == null) return;
            _redirectsStack.Children.Clear();

            var p = WindowHelper.BuildThemePalette(_config);

            if (_config.redirects == null || _config.redirects.Count == 0)
            {
                _redirectsStack.Children.Add(new TextBlock
                {
                    Text = I18n.T("NoRedirects"),
                    FontSize = 14,
                    Foreground = p.MutedTextBrush,
                    Margin = new Thickness(4, 4, 0, 8)
                });
                return;
            }

            foreach (var rule in _config.redirects.ToList())
            {
                var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var srcBorder = new Border
                {
                    Background = p.ControlBgBrush,
                    BorderBrush = p.BorderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(10, 6, 10, 6)
                };
                srcBorder.Child = new TextBlock
                {
                    Text = I18n.T("RedirectSource") + " " + rule.source,
                    FontSize = 12.5,
                    Foreground = p.TextBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = rule.source
                };
                Grid.SetColumn(srcBorder, 0);
                row.Children.Add(srcBorder);

                var arrow = new TextBlock
                {
                    Text = "➔",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = p.AccentLightBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(10, 0, 10, 0)
                };
                Grid.SetColumn(arrow, 1);
                row.Children.Add(arrow);

                var dstBorder = new Border
                {
                    Background = p.ControlBgBrush,
                    BorderBrush = p.BorderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(10, 6, 10, 6),
                    Margin = new Thickness(0, 0, 10, 0)
                };
                dstBorder.Child = new TextBlock
                {
                    Text = I18n.T("RedirectTarget") + " " + rule.target,
                    FontSize = 12.5,
                    Foreground = p.TextBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = rule.target
                };
                Grid.SetColumn(dstBorder, 2);
                row.Children.Add(dstBorder);

                var btnDel = CreateNeutralSettingsDeleteButton(I18n.CurrentLanguage == "en" ? "Remove rule" : "Удалить правило");
                var capturedRule = rule;
                btnDel.Click += (s, e) =>
                {
                    _config.redirects.Remove(capturedRule);
                    BackupEngine.SaveConfig(_config);
                    BackupEngine.SyncScannerConfig(_config);
                    RefreshRedirectsList();
                };
                Grid.SetColumn(btnDel, 3);
                row.Children.Add(btnDel);

                _redirectsStack.Children.Add(row);
            }
        }

        // ==========================================
        // LOCALIZATION & HELPERS
        // ==========================================
        private void UpdateLocalization()
        {
            Title = I18n.T("AppTitle");
            if (_lastBackupText != null) _lastBackupText.Text = I18n.T("LastBackupLabel") + " " + (_config.lastBackupTime ?? I18n.T("NeverBackedUp"));
            if (_itemsCountText != null) _itemsCountText.Text = I18n.T("TotalItemsLabel", _config.items.Count, _config.items.Count(x => x.enabled));

            if (_btnBackupNow != null) _btnBackupNow.ToolTip = I18n.T("BtnBackupNowTip");
            if (_btnOpenStorage != null) _btnOpenStorage.ToolTip = I18n.T("BtnOpenStorageTip");
            if (_tabBtnRestore != null) _tabBtnRestore.ToolTip = I18n.T("TabRestoreTip");
            if (_tabBtnAddProgram != null) _tabBtnAddProgram.ToolTip = I18n.T("TabAddProgramTip");
            if (_tabBtnScanner != null) _tabBtnScanner.ToolTip = I18n.T("TabScannerTip");
            if (_tabBtnOther != null) _tabBtnOther.ToolTip = I18n.T("TabOtherTip");
            if (_btnTelegram != null) _btnTelegram.ToolTip = I18n.T("BtnTelegramTip");
            if (_btnGitHub != null) _btnGitHub.ToolTip = I18n.T("BtnGitHubTip");

            foreach (var pair in _locTextBlocks)
            {
                pair.Item1.Text = I18n.T(pair.Item2);
            }
            foreach (var triple in _locCheckBoxes)
            {
                if (!string.IsNullOrEmpty(triple.Item2))
                {
                    triple.Item1.Content = I18n.T(triple.Item2);
                }
                if (!string.IsNullOrEmpty(triple.Item3))
                {
                    triple.Item1.ToolTip = I18n.T(triple.Item3);
                }
            }
            foreach (var pair in _locButtons)
            {
                if (pair.Item2 == "BtnUpdateManifest")
                    pair.Item1.Content = "🔄 " + I18n.T(pair.Item2);
                else
                    pair.Item1.Content = I18n.T(pair.Item2);
            }

            foreach (var item in _locInfoButtons)
            {
                item.Item1.ToolTip = I18n.T(item.Item3);
            }
            foreach (var tipPair in _locToolTips)
            {
                tipPair.Item1.ToolTip = I18n.T(tipPair.Item2);
            }
            if (_storagePathBox != null)
                _storagePathBox.ToolTip = BackupEngine.GetStorageRoot(_config) + "\n\n" + I18n.T("StoragePathDesc");
            if (_rclonePathBox != null)
                _rclonePathBox.ToolTip = (!string.IsNullOrEmpty(_rclonePathBox.Text) ? _rclonePathBox.Text + "\n\n" : "") + I18n.T("RclonePathDesc");
            if (_rcloneArgsBox != null)
                _rcloneArgsBox.ToolTip = (!string.IsNullOrEmpty(_rcloneArgsBox.Text) ? _rcloneArgsBox.Text + "\n\n" : "") + I18n.T("CloudArgsDesc");

            _btnFilterAll.Content = I18n.T("FilterAll");
            _btnFilterGames.Content = I18n.T("FilterGames");
            _btnFilterApps.Content = I18n.T("FilterApps");
            bool isEn = I18n.CurrentLanguage == "en";
            if (_btnFilterAll != null) _btnFilterAll.ToolTip = isEn ? "Show all tracked games and programs" : "Показать все отслеживаемые игры и программы";
            if (_btnFilterGames != null) _btnFilterGames.ToolTip = isEn ? "Show games only" : "Показать только игры";
            if (_btnFilterApps != null) _btnFilterApps.ToolTip = isEn ? "Show programs only" : "Показать только программы";
            if (_btnWinMin != null) _btnWinMin.ToolTip = isEn ? "Minimize" : "Свернуть";
            if (_btnWinMax != null) _btnWinMax.ToolTip = isEn ? "Maximize / Restore" : "Развернуть / Восстановить";
            if (_btnWinClose != null) _btnWinClose.ToolTip = isEn ? "Close" : "Закрыть";
            if (_constellationSwatchBtn != null) _constellationSwatchBtn.ToolTip = isEn ? "Constellation color" : "Цвет созвездий";
            if (_btnWinUpdate != null && _pendingUpdate != null)
                _btnWinUpdate.ToolTip = isEn
                    ? string.Format("Update available: ClearCore v{0} — click to download & install", _pendingUpdate.LatestVersion)
                    : string.Format("Доступно обновление ClearCore v{0} — нажмите, чтобы скачать и установить", _pendingUpdate.LatestVersion);

            if (_formatCombo != null && _formatCombo.Items.Count == 3)
            {
                int fmtIdx = _formatCombo.SelectedIndex;
                _suppressFormatEvent = true;
                _formatCombo.Items[0] = I18n.T("FormatSimple");
                _formatCombo.Items[1] = I18n.T("FormatZip");
                _formatCombo.Items[2] = I18n.T("FormatBoth");
                _formatCombo.SelectedIndex = fmtIdx;
                _suppressFormatEvent = false;
            }

            if (_settingsRightTitle != null)
                _settingsRightTitle.Text = I18n.T(_activeSettingsSection == "APPEARANCE" ? "SettingsTabAppearance" : "SettingsTabGeneral");
            if (_settingsRightSubtitle != null)
                _settingsRightSubtitle.Text = I18n.T(_activeSettingsSection == "APPEARANCE" ? "AppearanceSubtitle" : "GeneralSubtitle");
            if (_themeCustomNameText != null)
                _themeCustomNameText.Text = I18n.T("ThemeCustom");
            if (_glassStyleCombo != null && _glassStyleCombo.Items.Count == 6)
            {
                int idx = _glassStyleCombo.SelectedIndex;
                _suppressAppearanceEvents = true;
                _glassStyleCombo.Items[0] = I18n.T("GlassOff");
                _glassStyleCombo.Items[1] = I18n.T("GlassTransparent");
                _glassStyleCombo.Items[2] = I18n.T("GlassFrosted");
                _glassStyleCombo.Items[3] = I18n.T("GlassBlurred");
                _glassStyleCombo.Items[4] = I18n.T("GlassLiquid");
                _glassStyleCombo.Items[5] = I18n.T("GlassLiquid3D");
                _glassStyleCombo.SelectedIndex = idx;
                _suppressAppearanceEvents = false;
            }
            if (_wpShowOnCombo != null && _wpShowOnCombo.Items.Count == 2)
            {
                int idx = _wpShowOnCombo.SelectedIndex;
                _suppressAppearanceEvents = true;
                _wpShowOnCombo.Items[0] = I18n.T("ShowOnAll");
                _wpShowOnCombo.Items[1] = I18n.T("ShowOnMain");
                _wpShowOnCombo.SelectedIndex = idx;
                _suppressAppearanceEvents = false;
            }
            if (_wpEffectCombo != null && _wpEffectCombo.Items.Count == 5)
            {
                int idx = _wpEffectCombo.SelectedIndex;
                _suppressAppearanceEvents = true;
                _wpEffectCombo.Items[0] = I18n.T("EffectNone");
                _wpEffectCombo.Items[1] = I18n.T("EffectDithering");
                _wpEffectCombo.Items[2] = I18n.T("EffectAscii");
                _wpEffectCombo.Items[3] = I18n.T("EffectHalftone");
                _wpEffectCombo.Items[4] = I18n.T("EffectScanlines");
                _wpEffectCombo.SelectedIndex = idx;
                _suppressAppearanceEvents = false;
            }
            if (_wpScalingCombo != null && _wpScalingCombo.Items.Count == 6)
            {
                int idx = _wpScalingCombo.SelectedIndex;
                _suppressAppearanceEvents = true;
                _wpScalingCombo.Items[0] = I18n.T("ScaleFill");
                _wpScalingCombo.Items[1] = I18n.T("ScaleFit");
                _wpScalingCombo.Items[2] = I18n.T("ScaleFitWidth");
                _wpScalingCombo.Items[3] = I18n.T("ScaleFitHeight");
                _wpScalingCombo.Items[4] = I18n.T("ScaleStretch");
                _wpScalingCombo.Items[5] = I18n.T("ScaleOriginal");
                _wpScalingCombo.SelectedIndex = idx;
                _suppressAppearanceEvents = false;
            }
            UpdateWallpaperButtonsText();

            if (_manifestCheckedText != null) _manifestCheckedText.Text = I18n.T("ManifestChecked") + " " + _config.manifestLastChecked;
            if (_manifestUpdatedText != null) _manifestUpdatedText.Text = I18n.T("ManifestUpdated") + " " + _config.manifestLastUpdated;

            RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
            RefreshCards();
            UpdateRcloneStatusUI();
        }

        private static Grid BuildAppLogoVisual(bool isLight)
        {
            var grid = new Grid
            {
                Width = 44,
                Height = 44,
                VerticalAlignment = VerticalAlignment.Center
            };

            var img = new Image
            {
                Source = WindowHelper.GetAppIcon(),
                Width = 44,
                Height = 44,
                Stretch = Stretch.Uniform
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            grid.Children.Add(img);

            return grid;
        }

        private static void UpdateAppLogoTheme(Grid logoGrid, bool isLight)
        {
        }

        private static UIElement BuildInfoIconVisual(WindowHelper.ThemePalette pal, bool isHovered)
        {
            var viewbox = new Viewbox
            {
                Width = 17,
                Height = 17,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M11 17h2v-6h-2v6zm1-15C6.48 2 2 6.48 2 12s4.48 10 10 10 10-4.48 10-10S17.52 2 12 2zm0 18c-4.41 0-8-3.59-8-8s3.59-8 8-8 8 3.59 8 8-3.59 8-8 8zM11 9h2V7h-2v2z"),
                Fill = isHovered ? pal.AccentLightBrush : pal.MutedTextBrush
            };
            viewbox.Child = path;
            return viewbox;
        }

        private void UpdateInfoButtonAppearance(Button btn, bool isLight, bool isHovered)
        {
            var pal = WindowHelper.BuildThemePalette(_config);
            btn.Background = isHovered ? pal.AccentSoftBrush : Brushes.Transparent;
            btn.Content = BuildInfoIconVisual(pal, isHovered);
        }

        private Button CreateInfoIconButton(string infoTitleLocKey, string infoDescLocKey)
        {
            bool isLight = _config.theme == "light";

            var btn = new Button
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(10, 0, 0, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = I18n.T(infoDescLocKey),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FocusVisualStyle = null
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(0));

            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);

            template.VisualTree = borderFactory;
            btn.Template = template;

            UpdateInfoButtonAppearance(btn, isLight, false);

            btn.MouseEnter += (s, e) => UpdateInfoButtonAppearance(btn, _config.theme == "light", true);
            btn.MouseLeave += (s, e) => UpdateInfoButtonAppearance(btn, _config.theme == "light", false);

            btn.Click += (s, e) =>
            {
                ModernInfoDialog.Show(this, I18n.T(infoTitleLocKey), I18n.T(infoDescLocKey), _config);
            };

            return btn;
        }

        private FrameworkElement CreateSectionHeaderWithInfo(string titleLocKey, string infoTitleLocKey, string infoDescLocKey)
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 8)
            };

            bool isLight = _config.theme == "light";

            var tb = new TextBlock
            {
                Text = I18n.T(titleLocKey),
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            _locTextBlocks.Add(new Tuple<TextBlock, string>(tb, titleLocKey));
            _sectionHeaderTexts.Add(tb);
            panel.Children.Add(tb);

            var infoBtn = CreateInfoIconButton(infoTitleLocKey, infoDescLocKey);
            _infoButtons.Add(infoBtn);
            _locInfoButtons.Add(new Tuple<Button, string, string>(infoBtn, infoTitleLocKey, infoDescLocKey));

            panel.Children.Add(infoBtn);
            return panel;
        }

        private TextBlock CreateLabel(string locKey)
        {
            var tb = new TextBlock
            {
                Text = I18n.T(locKey),
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            _locTextBlocks.Add(new Tuple<TextBlock, string>(tb, locKey));
            _labels.Add(tb);
            return tb;
        }

        private Border CreateSettingsBox()
        {
            var box = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20, 15, 20, 15),
                Margin = new Thickness(0, 0, 0, 12)
            };
            box.SetResourceReference(Border.BackgroundProperty, "SurfaceBgBrush");
            box.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            _settingsBoxes.Add(box);
            return box;
        }

        private CheckBox CreateCheckBox(string locKey, bool isChecked, string tooltipLocKey = null)
        {
            string tipKey = string.IsNullOrEmpty(tooltipLocKey) ? (locKey + "Desc") : tooltipLocKey;
            var chk = new CheckBox
            {
                Content = I18n.T(locKey),
                ToolTip = I18n.T(tipKey),
                IsChecked = isChecked,
                FontSize = 14,
                Cursor = Cursors.Hand,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            chk.SetResourceReference(CheckBox.ForegroundProperty, "TextBrush");
            _locCheckBoxes.Add(new Tuple<CheckBox, string, string>(chk, locKey, tipKey));
            _checkBoxes.Add(chk);
            return chk;
        }

        private CheckBox CreateMiniCheckBox(string label, bool isChecked, string tooltipLocKey, Action<bool> onChange)
        {
            var chk = new CheckBox
            {
                Content = label,
                ToolTip = I18n.T(tooltipLocKey),
                IsChecked = isChecked,
                FontSize = 13.5,
                Margin = new Thickness(0, 0, 18, 0),
                Cursor = Cursors.Hand,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            chk.SetResourceReference(CheckBox.ForegroundProperty, "TextBrush");
            chk.Click += (s, e) =>
            {
                onChange(chk.IsChecked == true);
                BackupEngine.SaveConfig(_config);
                BackupEngine.SyncScannerConfig(_config);
            };
            _locCheckBoxes.Add(new Tuple<CheckBox, string, string>(chk, null, tooltipLocKey));
            _checkBoxes.Add(chk);
            return chk;
        }

        private Button CreateStepperButton(string text, Action onClick)
        {
            var btn = new Button
            {
                Content = text,
                Width = 32,
                Height = 32,
                BorderThickness = new Thickness(1),
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Margin = new Thickness(8, 0, 0, 0)
            };
            btn.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush");
            btn.SetResourceReference(Button.ForegroundProperty, "TextBrush");
            btn.SetResourceReference(Button.BorderBrushProperty, "BorderBrush");

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(16));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));

            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.MouseEnter += (s, e) => { btn.SetResourceReference(Button.BackgroundProperty, "ControlHoverBgBrush"); };
            btn.MouseLeave += (s, e) => { btn.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush"); };

            btn.Click += (s, e) => onClick();
            return btn;
        }

        private Button CreateMiniButton(string text, Color bg)
        {
            var btn = new Button
            {
                Content = text,
                BorderThickness = new Thickness(1),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(16, 8, 16, 8),
                Margin = new Thickness(8, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btn.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush");
            btn.SetResourceReference(Button.ForegroundProperty, "TextBrush");
            btn.SetResourceReference(Button.BorderBrushProperty, "BorderBrush");
            var tpl = new ControlTemplate(typeof(Button));
            var bf = new FrameworkElementFactory(typeof(Border));
            bf.SetValue(Border.CornerRadiusProperty, new CornerRadius(16));
            bf.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bf.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            bf.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            bf.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bf.AppendChild(cp);
            tpl.VisualTree = bf;
            btn.Template = tpl;
            btn.MouseEnter += (s, e) => { btn.SetResourceReference(Button.BackgroundProperty, "ControlHoverBgBrush"); };
            btn.MouseLeave += (s, e) => { btn.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush"); };
            return btn;
        }

        private Button CreateStyledButton(string text, Color bg, Brush fg, double fontSize, bool isBold)
        {
            var btn = new Button
            {
                Content = text,
                BorderThickness = new Thickness(1),
                FontSize = fontSize > 0 ? fontSize : 14.5,
                FontWeight = isBold ? FontWeights.Bold : FontWeights.SemiBold,
                Padding = new Thickness(22, 11, 22, 11),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btn.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush");
            btn.SetResourceReference(Button.ForegroundProperty, "TextBrush");
            btn.SetResourceReference(Button.BorderBrushProperty, "BorderBrush");

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(18));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.MouseEnter += (s, e) => { btn.SetResourceReference(Button.BackgroundProperty, "ControlHoverBgBrush"); };
            btn.MouseLeave += (s, e) => { btn.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush"); };

            return btn;
        }

        private Button CreateFilterPill(string locKey, string filterKey)
        {
            var p = WindowHelper.BuildThemePalette(_config);
            bool isSelected = _currentFilter == filterKey;

            var btn = new Button
            {
                Content = I18n.T(locKey),
                Tag = filterKey,
                Background = isSelected ? p.AccentBrush : p.SurfaceBgBrush,
                Foreground = isSelected ? p.AccentOnTextBrush : p.MutedTextBrush,
                BorderBrush = isSelected ? p.AccentBorderBrush : p.BorderBrush,
                BorderThickness = new Thickness(1),
                Height = 64,
                FontSize = 15.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(28, 0, 28, 0),
                Margin = new Thickness(8, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(32));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.Click += (s, e) =>
            {
                _currentFilter = filterKey;
                RefreshRootsList();
                RefreshExclusionsList();
                RefreshRedirectsList();
                RefreshCards();
                UpdateFilterButtonsTheme();
            };

            return btn;
        }

        private Brush GetCardSurfaceBrush(bool isLight, bool forModal = false)
        {
            var p = WindowHelper.BuildThemePalette(_config);
            return forModal ? p.ModalBgBrush : p.SurfaceBgBrush;
        }

        private Brush GetCardBorderBrush(bool isLight)
        {
            return WindowHelper.BuildThemePalette(_config).BorderBrush;
        }

        private void UpdateNavPillsTheme()
        {
            if (_tabBtnOther == null) return;
            var p = WindowHelper.BuildThemePalette(_config);

            _tabBtnOther.Background = _activeTab == "OTHER" ? p.AccentBrush : p.SurfaceBgBrush;
            _tabBtnOther.BorderBrush = _activeTab == "OTHER" ? p.AccentBorderBrush : p.BorderBrush;
            _tabBtnOther.Foreground = _activeTab == "OTHER" ? p.AccentOnTextBrush : p.MutedTextBrush;

            foreach (var btn in new[] { _btnBackupNow, _btnOpenStorage, _tabBtnRestore, _tabBtnScanner, _tabBtnAddProgram })
            {
                if (btn == null) continue;
                btn.Background = p.SurfaceBgBrush;
                btn.BorderBrush = p.BorderBrush;
                btn.Foreground = p.MutedTextBrush;
            }
        }

        private void UpdateFilterButtonsTheme()
        {
            if (_btnFilterAll == null || _btnFilterGames == null || _btnFilterApps == null) return;
            var p = WindowHelper.BuildThemePalette(_config);

            Action<Button, bool> stylePill = (b, selected) =>
            {
                b.Background = selected ? p.AccentBrush : p.SurfaceBgBrush;
                b.BorderBrush = selected ? p.AccentBorderBrush : p.BorderBrush;
                b.Foreground = selected ? p.AccentOnTextBrush : p.MutedTextBrush;
            };
            stylePill(_btnFilterAll, _currentFilter == "ALL");
            stylePill(_btnFilterGames, _currentFilter == "Game");
            stylePill(_btnFilterApps, _currentFilter == "App");
        }

        private void ApplyTheme(string theme)
        {
            var p = WindowHelper.ApplyWindowTheme(this, _config);
            bool isLight = p.IsLight;
            _config.theme = isLight ? "light" : "dark";

            foreach (var cb in new[] { _btnWinMin, _btnWinMax, _btnWinClose })
            {
                if (cb == null) continue;
                cb.Foreground = p.MutedTextBrush;
                var path = cb.Content as System.Windows.Shapes.Path;
                if (path != null) path.Stroke = p.MutedTextBrush;
            }

            if (_bgCanvas != null)
            {
                _bgCanvas.SetTheme(isLight);
                _bgCanvas.SetAccentColor(AppearanceHelper.ParseHexColor(_config.constellationColor, Color.FromRgb(167, 139, 250)));
            }

            if (_headerBorder != null)
            {
                _headerBorder.Background = Brushes.Transparent;
            }
            if (_lastBackupText != null) _lastBackupText.Foreground = p.SubtleTextBrush;
            if (_itemsCountText != null) _itemsCountText.Foreground = p.MutedTextBrush;

            UpdateNavPillsTheme();
            UpdateFilterButtonsTheme();

            if (_settingsModalCard != null)
            {
                _settingsModalCard.Background = p.GlassModalBrush;
                _settingsModalCard.BorderBrush = p.GlassBorderBrush;
                _settingsModalCard.BorderThickness = p.GlassBorderThickness;
                var modalShadow = _settingsModalCard.Effect as System.Windows.Media.Effects.DropShadowEffect;
                if (modalShadow != null)
                {
                    bool is3D = p.GlassStyle == "liquid3d";
                    modalShadow.BlurRadius = is3D ? 38 : 28;
                    modalShadow.ShadowDepth = is3D ? 10 : 6;
                    modalShadow.Opacity = is3D ? 0.65 : 0.50;
                }
            }
            if (_settingsSidebarBorder != null)
            {
                _settingsSidebarBorder.Background = p.GlassSidebarBrush;
                _settingsSidebarBorder.BorderBrush = p.GlassBorderBrush;
            }
            UpdateSettingsSidebarTheme();

            foreach (var row in _appearanceRows) row.BorderBrush = p.BorderBrush;
            foreach (var badge in _appearanceBadges)
            {
                badge.Background = p.ControlBgBrush;
                badge.BorderBrush = p.BorderBrush;
            }
            foreach (var mt in _appearanceMutedTexts) mt.Foreground = p.MutedTextBrush;

            string curMode = string.IsNullOrEmpty(_config.themeMode) ? _config.theme : _config.themeMode;
            foreach (var mBtn in new[] { _modeLightBtn, _modeDarkBtn, _modeSystemBtn })
            {
                if (mBtn == null) continue;
                bool active = (mBtn.Tag as string) == curMode;
                mBtn.Background = active ? p.AccentSoftBrush : Brushes.Transparent;
                mBtn.Foreground = active ? p.TextBrush : p.MutedTextBrush;
            }

            if (_previewMainCard != null)
            {
                _previewMainCard.Background = p.WindowBgBrush;
                _previewMainCard.BorderBrush = p.BorderBrush;
            }
            if (_previewSettingsCard != null)
            {
                _previewSettingsCard.Background = p.WindowBgBrush;
                _previewSettingsCard.BorderBrush = p.BorderBrush;
            }
            if (_previewMainPill != null)
            {
                _previewMainPill.Background = p.GlassSurfaceBrush;
                _previewMainPill.BorderBrush = p.GlassBorderBrush;
                _previewMainPill.BorderThickness = p.GlassBorderThickness;
            }
            if (_previewMainText != null) _previewMainText.Foreground = p.TextBrush;
            if (_previewSettingsText != null) _previewSettingsText.Foreground = p.TextBrush;

            foreach (var box in _settingsBoxes)
            {
                box.Background = p.GlassSurfaceBrush;
                box.BorderBrush = p.GlassBorderBrush;
                box.BorderThickness = p.GlassBorderThickness;
            }

            foreach (var tb in _sectionHeaderTexts) tb.Foreground = p.TextBrush;
            foreach (var btn in _infoButtons) UpdateInfoButtonAppearance(btn, isLight, false);
            foreach (var lbl in _labels) lbl.Foreground = p.TextBrush;
            foreach (var chk in _checkBoxes) chk.Foreground = p.TextBrush;

            foreach (var tb in _textBoxes)
            {
                tb.Background = p.ControlBgBrush;
                tb.Foreground = p.TextBrush;
                tb.BorderBrush = p.BorderBrush;
            }

            foreach (var cb in _comboBoxes)
            {
                cb.Background = p.ControlBgBrush;
                cb.Foreground = p.TextBrush;
            }

            if (_retentionFullText != null) _retentionFullText.Foreground = p.TextBrush;
            if (_retentionDiffText != null) _retentionDiffText.Foreground = p.TextBrush;
            if (_manifestCheckedText != null) _manifestCheckedText.Foreground = p.MutedTextBrush;
            if (_manifestUpdatedText != null) _manifestUpdatedText.Foreground = p.MutedTextBrush;

            if (_btnBrowseStorage != null)
            {
                _btnBrowseStorage.Background = p.ControlBgBrush;
                _btnBrowseStorage.BorderBrush = p.BorderBrush;
                _btnBrowseStorage.Foreground = p.TextBrush;
            }

            RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
            RefreshCards();
            UpdateRcloneStatusUI();
            UpdateWallpaperDisplay();
        }

        private void UpdateBackupLayout(double windowWidth)
        {
            if (_backupCenterCol == null) return;
            double avail = windowWidth - 32 - 64 - 16 - 16 - 64;
            bool useTwoCols = (WindowState == WindowState.Maximized && avail >= 980) || avail >= 1140;
            double targetWidth = useTwoCols
                ? Math.Max(980, Math.Min(1480, avail))
                : Math.Max(360, Math.Min(820, avail));
            _backupCenterCol.Width = new GridLength(targetWidth);

            if (useTwoCols != _isTwoColumnLayout)
            {
                _isTwoColumnLayout = useTwoCols;
                RefreshCards();
            }

            if (_settingsModalCard != null)
            {
                _settingsModalCard.MaxWidth = useTwoCols ? 1620 : 1040;
                _settingsModalCard.MaxHeight = double.PositiveInfinity;
                _settingsModalCard.VerticalAlignment = VerticalAlignment.Stretch;
                _settingsModalCard.Margin = useTwoCols
                    ? new Thickness(28, 8, 28, 28)
                    : new Thickness(40, 8, 40, 28);
            }
            ApplySettingsColumnsLayout(useTwoCols, false);
        }

        private void ApplySettingsColumnsLayout(bool twoCols, bool force)
        {
            if (!force && twoCols == _isSettingsTwoColumnLayout &&
                _generalLayoutHost != null && _generalLayoutHost.Children.Count > 0)
                return;

            _isSettingsTwoColumnLayout = twoCols;
            if (_appearanceWallpaperHeader != null)
                _appearanceWallpaperHeader.Margin = twoCols ? new Thickness(0, 0, 0, 10) : new Thickness(0, 18, 0, 10);

            ReflowSectionHost(_generalLayoutHost, _generalSectionCards, twoCols);
            ReflowSectionHost(_appearanceLayoutHost, _appearanceSectionCards, twoCols);
        }

        private static void ReflowSectionHost(Grid host, List<FrameworkElement> cards, bool twoCols)
        {
            if (host == null || cards == null) return;
            foreach (var card in cards)
            {
                var p = VisualTreeHelper.GetParent(card) as Panel;
                if (p != null) p.Children.Remove(card);
            }
            host.Children.Clear();
            host.ColumnDefinitions.Clear();

            if (twoCols && cards.Count >= 2)
            {
                host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
                host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var leftCol = new StackPanel { Orientation = Orientation.Vertical };
                var rightCol = new StackPanel { Orientation = Orientation.Vertical };

                int mid = (cards.Count + 1) / 2;
                for (int i = 0; i < cards.Count; i++)
                {
                    SetTopHeaderMargin(cards[i], (i == 0 || i == mid) ? new Thickness(0, 2, 0, 8) : new Thickness(0, 16, 0, 8));
                    if (i < mid) leftCol.Children.Add(cards[i]);
                    else rightCol.Children.Add(cards[i]);
                }

                Grid.SetColumn(leftCol, 0);
                Grid.SetColumn(rightCol, 2);
                host.Children.Add(leftCol);
                host.Children.Add(rightCol);
            }
            else
            {
                var singleCol = new StackPanel { Orientation = Orientation.Vertical };
                for (int i = 0; i < cards.Count; i++)
                {
                    SetTopHeaderMargin(cards[i], i == 0 ? new Thickness(0, 2, 0, 8) : new Thickness(0, 16, 0, 8));
                    singleCol.Children.Add(cards[i]);
                }
                host.Children.Add(singleCol);
            }
        }

        private static void SetTopHeaderMargin(FrameworkElement sectionCard, Thickness margin)
        {
            var sp = sectionCard as StackPanel;
            if (sp != null && sp.Children.Count > 0)
            {
                var header = sp.Children[0] as StackPanel;
                if (header != null)
                    header.Margin = margin;
            }
        }

        // ==========================================
        // REFRESH CARDS
        // ==========================================
        private void RefreshCards()
        {
            _cardsPanel.Children.Clear();

            var categoryItems = _config.items
                .Where(x => _currentFilter == "ALL" || x.type == _currentFilter)
                .ToList();

            var filtered = categoryItems
                .Where(x =>
                {
                    if (!_config.showDeselectedGames && !x.enabled)
                        return false;

                    DateTime lastDt;
                    bool hasBackupTime = DateTime.TryParseExact(
                        x.lastBackup ?? "",
                        "yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeLocal,
                        out lastDt);

                    if (!_config.showUnscannedGames && !hasBackupTime)
                        return false;

                    if (!_config.showUnchangedGames && hasBackupTime && !BackupEngine.HasItemChangedSince(x, _config, lastDt))
                        return false;

                    return true;
                })
                .OrderBy(x => x.name ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x => x.type ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int hiddenCount = categoryItems.Count - filtered.Count;
            var p = WindowHelper.BuildThemePalette(_config);

            if (filtered.Count == 0)
            {
                bool hiddenByFilter = categoryItems.Count > 0;
                var emptyBorder = new Border
                {
                    Background = p.SurfaceBgBrush,
                    BorderBrush = p.BorderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(30, 45, 30, 45),
                    Margin = new Thickness(0, 20, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                var emptyStack = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center };
                emptyStack.Children.Add(new TextBlock
                {
                    Text = hiddenByFilter ? I18n.T("FilteredEmptyTitle") : I18n.T("EmptyTitle"),
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    Foreground = p.TextBrush,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                emptyStack.Children.Add(new TextBlock
                {
                    Text = hiddenByFilter ? I18n.T("FilteredEmptySubtitle") : I18n.T("EmptySubtitle"),
                    FontSize = 15.5,
                    LineHeight = 23,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = p.SubtleTextBrush,
                    TextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 12, 0, 0)
                });
                emptyBorder.Child = emptyStack;
                _cardsPanel.Children.Add(emptyBorder);
            }
            else if (_isTwoColumnLayout)
            {
                var columnsGrid = new Grid
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                columnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                columnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
                columnsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var leftCol = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
                var rightCol = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };

                int mid = (filtered.Count + 1) / 2;
                for (int i = 0; i < filtered.Count; i++)
                {
                    var card = CreateItemCard(filtered[i]);
                    if (i < mid)
                        leftCol.Children.Add(card);
                    else
                        rightCol.Children.Add(card);
                }

                Grid.SetColumn(leftCol, 0);
                Grid.SetColumn(rightCol, 2);
                columnsGrid.Children.Add(leftCol);
                columnsGrid.Children.Add(rightCol);
                _cardsPanel.Children.Add(columnsGrid);
            }
            else
            {
                foreach (var item in filtered)
                {
                    var card = CreateItemCard(item);
                    _cardsPanel.Children.Add(card);
                }
            }

            int enabledCount = _config.items.Count(x => x.enabled);
            _itemsCountText.Text = I18n.T("TotalItemsLabel", _config.items.Count, enabledCount) +
                (hiddenCount > 0 ? I18n.T("ItemsHiddenSuffix", hiddenCount) : "");
        }

        private Border CreateItemCard(BackupItem item)
        {
            var p = WindowHelper.BuildThemePalette(_config);

            var cardBorder = new Border
            {
                Background = p.GlassSurfaceBrush,
                BorderBrush = p.GlassBorderBrush,
                BorderThickness = p.GlassBorderThickness,
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(20, 16, 20, 16),
                Margin = new Thickness(0, 0, 0, 12),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Checkbox
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Type badge
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Info
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); // Actions

            // Checkbox
            var chk = new CheckBox
            {
                IsChecked = item.enabled,
                ToolTip = I18n.T("CardChkDesc"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 18, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                LayoutTransform = new ScaleTransform(1.25, 1.25)
            };
            chk.Click += (s, e) =>
            {
                item.enabled = chk.IsChecked == true;
                BackupEngine.SaveConfig(_config);
                int enabledCount = _config.items.Count(x => x.enabled);
                _itemsCountText.Text = I18n.T("TotalItemsLabel", _config.items.Count, enabledCount);
            };
            grid.Children.Add(chk);

            // Type Badge
            bool isGame = item.type == "Game";
            var typeBadge = new Border
            {
                Background = isGame ? p.AccentSoftBrush : p.ControlBgBrush,
                BorderBrush = isGame ? p.AccentBorderBrush : p.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 18, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = isGame ? I18n.T("CardGameBadge") : I18n.T("CardAppBadge"),
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = isGame ? p.AccentLightBrush : p.SubtleTextBrush
                }
            };
            Grid.SetColumn(typeBadge, 1);
            grid.Children.Add(typeBadge);

            // Info Panel
            var infoPanel = new StackPanel { Orientation = Orientation.Vertical, VerticalAlignment = VerticalAlignment.Center };
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            titleRow.Children.Add(new TextBlock
            {
                Text = item.name,
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Foreground = p.TextBrush,
                VerticalAlignment = VerticalAlignment.Center
            });

            var chevronPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M2,4 L6,8 L10,4"),
                Stroke = p.MutedTextBrush,
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 10,
                Height = 10,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var btnExpand = new Button
            {
                Content = chevronPath,
                Width = 26,
                Height = 26,
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = I18n.CurrentLanguage == "en" ? "Show details" : "Показать подробности"
            };
            WindowHelper.RoundButton(btnExpand, 8);
            btnExpand.MouseEnter += (s, e) => { btnExpand.SetResourceReference(Button.BackgroundProperty, "ControlHoverBgBrush"); chevronPath.Stroke = p.TextBrush; };
            btnExpand.MouseLeave += (s, e) => { btnExpand.Background = Brushes.Transparent; chevronPath.Stroke = p.MutedTextBrush; };

            var detailsPanel = new StackPanel
            {
                Orientation = Orientation.Vertical,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 6, 0, 0)
            };

            btnExpand.Click += (s, e) =>
            {
                bool expand = detailsPanel.Visibility == Visibility.Collapsed;
                detailsPanel.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
                chevronPath.Data = Geometry.Parse(expand ? "M2,8 L6,4 L10,8" : "M2,4 L6,8 L10,4");
            };

            bool hasDetails = item.lastSize > 0
                || !string.IsNullOrEmpty(item.description)
                || (item.paths != null && item.paths.Count > 0)
                || (item.registryKeys != null && item.registryKeys.Count > 0);
            if (hasDetails)
            {
                titleRow.Children.Add(btnExpand);
            }

            infoPanel.Children.Add(titleRow);

            if (item.lastSize > 0)
            {
                detailsPanel.Children.Add(new TextBlock
                {
                    Text = string.Format(I18n.CurrentLanguage == "en" ? "Size: {0:F2} KB" : "Размер: {0:F2} KB", item.lastSize / 1024.0),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = p.AccentLightBrush,
                    Margin = new Thickness(0, 0, 0, 2)
                });
            }

            if (!string.IsNullOrEmpty(item.description))
            {
                detailsPanel.Children.Add(new TextBlock
                {
                    Text = item.description,
                    FontSize = 13,
                    Foreground = p.SubtleTextBrush,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }

            // Path preview
            if (item.paths != null && item.paths.Count > 0)
            {
                string pathPreview = string.Join("; ", item.paths.ToArray());
                if (pathPreview.Length > 75) pathPreview = pathPreview.Substring(0, 72) + "...";

                detailsPanel.Children.Add(new TextBlock
                {
                    Text = "📁 " + pathPreview,
                    FontSize = 11.5,
                    Foreground = p.AccentLightBrush,
                    Margin = new Thickness(0, 4, 0, 0),
                    ToolTip = string.Join(Environment.NewLine, item.paths.ToArray())
                });
            }

            // Registry keys preview
            if (item.registryKeys != null && item.registryKeys.Count > 0)
            {
                string regPreview = string.Join("; ", item.registryKeys.ToArray());
                if (regPreview.Length > 75) regPreview = regPreview.Substring(0, 72) + "...";

                detailsPanel.Children.Add(new TextBlock
                {
                    Text = "🔑 " + regPreview,
                    FontSize = 11.5,
                    Foreground = p.MutedTextBrush,
                    Margin = new Thickness(0, 3, 0, 0),
                    ToolTip = string.Join(Environment.NewLine, item.registryKeys.ToArray())
                });
            }

            infoPanel.Children.Add(detailsPanel);

            Grid.SetColumn(infoPanel, 2);
            grid.Children.Add(infoPanel);

            // Actions panel
            var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // Open Backup Folder Button
            var btnBackupFolder = new Button
            {
                Content = "📦",
                ToolTip = I18n.T("CardOpenBackupTip"),
                Background = p.AccentSoftBrush,
                Foreground = p.AccentLightBrush,
                BorderBrush = p.AccentBorderBrush,
                FontSize = 16.5,
                Padding = new Thickness(14, 9, 14, 9),
                Margin = new Thickness(0, 0, 10, 0),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            WindowHelper.RoundButton(btnBackupFolder, 12);
            btnBackupFolder.Click += (s, e) =>
            {
                string storageRoot = BackupEngine.GetStorageRoot(_config);
                string safeName = BackupEngine.SanitizeFileName(item.name);
                string bDir = Path.Combine(storageRoot, item.type + "s", safeName);
                if (!Directory.Exists(bDir)) Directory.CreateDirectory(bDir);
                OpenInExplorer(bDir);
            };
            actions.Children.Add(btnBackupFolder);

            // Open Source Folder Button
            var btnOpen = new Button
            {
                Content = "📂",
                ToolTip = I18n.T("CardOpenLiveTip"),
                Background = p.ControlBgBrush,
                Foreground = p.TextBrush,
                BorderBrush = p.BorderBrush,
                FontSize = 16.5,
                Padding = new Thickness(14, 9, 14, 9),
                Margin = new Thickness(0, 0, 10, 0),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            WindowHelper.RoundButton(btnOpen, 12);
            btnOpen.Click += (s, e) =>
            {
                if (item.paths != null && item.paths.Count > 0)
                {
                    string target = item.paths.FirstOrDefault(pPath =>
                    {
                        string exp = Environment.ExpandEnvironmentVariables(pPath);
                        return Directory.Exists(exp) || File.Exists(exp);
                    }) ?? item.paths[0];

                    OpenInExplorer(target);
                }
                else
                {
                    MessageBox.Show(I18n.T("CardOnlyRegistryNote"), I18n.CurrentLanguage == "en" ? "Information" : "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            };
            actions.Children.Add(btnOpen);

            // Delete item Button
            var btnDelete = new Button
            {
                Content = "🗑",
                ToolTip = I18n.T("CardDeleteTip"),
                FontSize = 16.5,
                Padding = new Thickness(14, 9, 14, 9),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btnDelete.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush");
            btnDelete.SetResourceReference(Button.BorderBrushProperty, "BorderBrush");
            btnDelete.SetResourceReference(Button.ForegroundProperty, "MutedTextBrush");
            WindowHelper.RoundButton(btnDelete, 12);
            btnDelete.MouseEnter += (s, e) =>
            {
                btnDelete.SetResourceReference(Button.BackgroundProperty, "ControlHoverBgBrush");
                btnDelete.SetResourceReference(Button.ForegroundProperty, "TextBrush");
            };
            btnDelete.MouseLeave += (s, e) =>
            {
                btnDelete.SetResourceReference(Button.BackgroundProperty, "ControlBgBrush");
                btnDelete.SetResourceReference(Button.ForegroundProperty, "MutedTextBrush");
            };
            btnDelete.Click += (s, e) =>
            {
                var res = MessageBox.Show(I18n.T("CardDeleteConfirm", item.name), I18n.T("CardDeleteTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (res == MessageBoxResult.Yes)
                {
                    _config.items.Remove(item);
                    BackupEngine.SaveConfig(_config);
                    try
                    {
                        string storageRoot = BackupEngine.GetStorageRoot(_config);
                        string safeName = BackupEngine.SanitizeFileName(item.name);
                        string itemBackupDir = Path.Combine(storageRoot, item.type + "s", safeName);
                        if (Directory.Exists(itemBackupDir))
                        {
                            Directory.Delete(itemBackupDir, true);
                        }
                    }
                    catch { }
                    RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
            RefreshCards();
                }
            };
            actions.Children.Add(btnDelete);

            Grid.SetColumn(actions, 3);
            grid.Children.Add(actions);

            cardBorder.Child = grid;
            return cardBorder;
        }

        private void OpenInExplorer(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string expanded = Environment.ExpandEnvironmentVariables(path.Trim());

            try
            {
                if (File.Exists(expanded))
                {
                    // Open folder with file highlighted
                    Process.Start("explorer.exe", string.Format("/select,\"{0}\"", expanded));
                    return;
                }

                if (Directory.Exists(expanded))
                {
                    // Open folder directly via ShellExecute (immune to spaces, commas, special characters)
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = expanded,
                        UseShellExecute = true
                    });
                    return;
                }

                // If path doesn't exist yet, check parent directory
                string parent = Path.GetDirectoryName(expanded);
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = parent,
                        UseShellExecute = true
                    });
                    return;
                }

                MessageBox.Show((I18n.CurrentLanguage == "en" ? "Folder does not exist yet:\n" : "Папка еще не создана на диске:\n") + expanded, 
                    I18n.CurrentLanguage == "en" ? "Information" : "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show((I18n.CurrentLanguage == "en" ? "Failed to open folder:\n" : "Не удалось открыть проводник:\n") + ex.Message, 
                    I18n.CurrentLanguage == "en" ? "Error" : "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool ConfirmAdminElevationIfNeeded(IEnumerable<BackupItem> items, bool includeSystemPaths)
        {
            if (!BackupEngine.RequiresAdminForItems(items, includeSystemPaths) || BackupEngine.IsRunningAsAdministrator())
                return true;

            bool isEn = I18n.CurrentLanguage == "en";
            var res = MessageBox.Show(
                isEn
                    ? "Selected items touch system registry keys (HKEY_LOCAL_MACHINE) or protected system folders (ProgramData / Program Files).\n\n• Yes — Restart ClearCore as Administrator\n• No — Continue without Administrator rights\n• Cancel — Abort"
                    : "Выбранные элементы затрагивают системные ветки реестра (HKEY_LOCAL_MACHINE) или защищённые папки (ProgramData / Program Files).\n\n• Да — Перезапустить ClearCore от имени администратора\n• Нет — Продолжить без прав администратора\n• Отмена — Прервать",
                isEn ? "Administrator Rights Recommended" : "Требуются права администратора",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Warning);

            if (res == MessageBoxResult.Cancel) return false;
            if (res == MessageBoxResult.Yes)
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = Process.GetCurrentProcess().MainModule.FileName,
                        UseShellExecute = true,
                        Verb = "runas"
                    };
                    Process.Start(psi);
                    System.Windows.Application.Current.Shutdown();
                    return false;
                }
                catch { return false; }
            }
            return true;
        }

        private void RunBackupAsync()
        {
            string storageRoot = BackupEngine.GetStorageRoot(_config);
            string writeErr;
            if (!BackupEngine.IsDirectoryWritable(storageRoot, out writeErr))
            {
                ModernAlertDialog.ShowInfo(
                    this,
                    I18n.T("StorageNotWritableTitle"),
                    I18n.T("StorageNotWritableMsg", storageRoot, writeErr),
                    _config);
                return;
            }

            var enabledItems = _config != null && _config.items != null ? _config.items.Where(x => x.enabled) : null;
            if (!ConfirmAdminElevationIfNeeded(enabledItems, false)) return;

            if (_statsBox != null) _statsBox.Visibility = Visibility.Visible;
            _progressBar.Visibility = Visibility.Visible;
            _progressBar.Value = 0;
            _actionStatusText.Text = "  •  " + I18n.T("StatusBackingUp");

            var dispatcher = Dispatcher.CurrentDispatcher;

            Action worker = () =>
            {
                BackupEngine.PerformBackup(_config, (msg, pct) =>
                {
                    dispatcher.Invoke(new Action(() =>
                    {
                        _actionStatusText.Text = "  •  " + msg;
                        _progressBar.Value = pct;
                    }));
                });

                dispatcher.Invoke(new Action(() =>
                {
                    _progressBar.Visibility = Visibility.Collapsed;
                    _lastBackupText.Text = I18n.T("LastBackupLabel") + " " + _config.lastBackupTime;
                    _actionStatusText.Text = "  •  " + I18n.T("StatusDone");
                    RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
                    RefreshCards();
                    ModernAlertDialog.ShowInfo(
                        this,
                        I18n.CurrentLanguage == "en" ? "Success" : "Успех",
                        I18n.CurrentLanguage == "en"
                            ? "Backup completed successfully!\nAll files, registry keys and instructions were saved to " + _config.backupFolder
                            : "Резервное копирование успешно завершено!\nВсе файлы, реестры и инструкции сохранены в " + _config.backupFolder,
                        _config);
                    if (_statsBox != null) _statsBox.Visibility = Visibility.Collapsed;
                }));
            };

            worker.BeginInvoke(null, null);
        }

        private void SyncShutdownHook(bool enabled)
        {
            if (enabled)
            {
                ShutdownBlocker.EnsureEarlyShutdownOrder();

                if (!_shutdownHookAttached)
                {
                    try
                    {
                        Microsoft.Win32.SystemEvents.SessionEnding += OnSystemSessionEnding;
                        _shutdownHookAttached = true;
                        BackupEngine.Log("Подписка на завершение сеанса Windows (SystemEvents.SessionEnding) активирована.");
                    }
                    catch (Exception ex)
                    {
                        BackupEngine.Log("Ошибка подписки на SystemEvents.SessionEnding: " + ex.Message);
                    }
                }

                if (_hwndSource == null)
                {
                    try
                    {
                        IntPtr hwnd = new WindowInteropHelper(this).Handle;
                        if (hwnd != IntPtr.Zero)
                        {
                            _hwndSource = HwndSource.FromHwnd(hwnd);
                            if (_hwndSource != null)
                            {
                                _hwndSource.AddHook(WndProcShutdownHook);
                                BackupEngine.Log("Хук WM_QUERYENDSESSION/WM_ENDSESSION подключён к главному окну.");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        BackupEngine.Log("Ошибка подключения хука WM_QUERYENDSESSION: " + ex.Message);
                    }
                }
            }
            else
            {
                if (_shutdownHookAttached)
                {
                    try
                    {
                        Microsoft.Win32.SystemEvents.SessionEnding -= OnSystemSessionEnding;
                        _shutdownHookAttached = false;
                        BackupEngine.Log("Подписка на завершение сеанса Windows (SystemEvents.SessionEnding) отключена.");
                    }
                    catch (Exception ex)
                    {
                        BackupEngine.Log("Ошибка отписки от SystemEvents.SessionEnding: " + ex.Message);
                    }
                }

                if (_hwndSource != null)
                {
                    try
                    {
                        _hwndSource.RemoveHook(WndProcShutdownHook);
                        _hwndSource = null;
                        BackupEngine.Log("Хук WM_QUERYENDSESSION/WM_ENDSESSION отключён.");
                    }
                    catch (Exception ex)
                    {
                        BackupEngine.Log("Ошибка отключения хука WM_QUERYENDSESSION: " + ex.Message);
                    }
                }
            }
        }

        private IntPtr WndProcShutdownHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_QUERYENDSESSION = 0x0011;
            const int WM_ENDSESSION = 0x0016;

            if (msg == WM_QUERYENDSESSION)
            {
                RunShutdownBackupOnce(hwnd, "WM_QUERYENDSESSION");
                handled = true;
                return new IntPtr(1);
            }
            if (msg == WM_ENDSESSION && wParam != IntPtr.Zero)
            {
                RunShutdownBackupOnce(hwnd, "WM_ENDSESSION");
            }
            return IntPtr.Zero;
        }

        private void OnSystemSessionEnding(object sender, Microsoft.Win32.SessionEndingEventArgs e)
        {
            IntPtr hwnd = IntPtr.Zero;
            try
            {
                if (Dispatcher.CheckAccess())
                {
                    hwnd = new WindowInteropHelper(this).Handle;
                }
                else
                {
                    hwnd = (IntPtr)Dispatcher.Invoke(new Func<IntPtr>(() => new WindowInteropHelper(this).Handle));
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Не удалось получить HWND окна в SessionEnding: " + ex.Message);
            }

            RunShutdownBackupOnce(hwnd, "SystemEvents.SessionEnding (" + (e != null ? e.Reason.ToString() : "Unknown") + ")");
        }

        private void RunShutdownBackupOnce(IntPtr hwnd, string source)
        {
            try
            {
                var cfgNow = BackupEngine.LoadConfig();
                if (cfgNow == null || !cfgNow.autoOnShutdown)
                {
                    BackupEngine.Log(string.Format("Автобэкап при выключении отменён ({0}): опция autoOnShutdown=false в config.json.", source));
                    return;
                }

                if ((DateTime.UtcNow - _lastShutdownBackupUtc).TotalSeconds < 60)
                {
                    BackupEngine.Log(string.Format("Повторный сигнал выключения пропущен ({0}): бэкап уже выполнялся недавно.", source));
                    return;
                }

                if (Interlocked.CompareExchange(ref _shutdownBackupRunning, 1, 0) != 0)
                {
                    BackupEngine.Log(string.Format("Повторный сигнал выключения пропущен ({0}): бэкап уже выполняется.", source));
                    return;
                }

                try
                {
                    _lastShutdownBackupUtc = DateTime.UtcNow;
                    BackupEngine.Log(string.Format("Запуск автобэкапа перед выключением ПК ({0})...", source));
                    using (new ShutdownBlocker(hwnd, I18n.T("ShutdownBlockReason")))
                    {
                        BackupEngine.SyncScannerConfig(cfgNow);
                        BackupEngine.PerformBackup(cfgNow);
                    }
                    BackupEngine.Log(string.Format("Автобэкап перед выключением ПК завершён ({0}).", source));
                }
                finally
                {
                    Interlocked.Exchange(ref _shutdownBackupRunning, 0);
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log(string.Format("Ошибка автобэкапа перед выключением ПК ({0}): {1}", source, ex));
            }
        }

        private void ReconcileAutoTasksOnStartup()
        {
            if (_taskSyncInProgress || _config == null) return;
            _taskSyncInProgress = true;
            SetAutoTaskCheckboxesEnabled(false);

            var cfgSnapshot = CloneTaskSyncConfig(_config);
            Task.Run(() =>
            {
                ScheduleManager.TaskSyncResult res = null;
                try
                {
                    res = ScheduleManager.UpdateTasks(cfgSnapshot);
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка проверки задач при старте: " + ex.Message);
                    res = new ScheduleManager.TaskSyncResult();
                    res.Success = false;
                    res.Errors.Add(ex.Message);
                    var st = ScheduleManager.InspectSystemState();
                    res.EffectiveStartupEnabled = st.HasAnyStartupTrigger;
                    res.EffectiveShutdownEnabled = st.HasAnyShutdownTrigger;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        HandleStartupReconcileResult(cfgSnapshot, res);
                    }));
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка передачи результата проверки задач в UI: " + ex.Message);
                    _taskSyncInProgress = false;
                }
            });
        }

        private void HandleStartupReconcileResult(AppConfig cfgSnapshot, ScheduleManager.TaskSyncResult res)
        {
            if (!res.Success && res.AccessDenied && IsLoaded && IsVisible)
            {
                bool confirm = ModernAlertDialog.ShowConfirm(
                    this,
                    I18n.T("TaskAdminRequiredTitle"),
                    I18n.T("TaskAdminRequiredPrompt"),
                    _config);

                if (confirm)
                {
                    Task.Run(() =>
                    {
                        ScheduleManager.TaskSyncResult elevRes = ScheduleManager.UpdateTasksElevated(cfgSnapshot);
                        try
                        {
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                FinalizeStartupReconcile(elevRes);
                            }));
                        }
                        catch (Exception ex)
                        {
                            BackupEngine.Log("Ошибка передачи результата elevated-синхронизации в UI: " + ex.Message);
                            _taskSyncInProgress = false;
                        }
                    });
                    return;
                }
            }

            FinalizeStartupReconcile(res);
        }

        private void FinalizeStartupReconcile(ScheduleManager.TaskSyncResult res)
        {
            try
            {
                if (_config == null || res == null) return;

                bool changed = (_config.autoOnStartup != res.EffectiveStartupEnabled) ||
                               (_config.autoOnShutdown != res.EffectiveShutdownEnabled);

                _config.autoOnStartup = res.EffectiveStartupEnabled;
                _config.autoOnShutdown = res.EffectiveShutdownEnabled;

                if (_chkStartup != null) _chkStartup.IsChecked = _config.autoOnStartup;
                if (_chkShutdown != null) _chkShutdown.IsChecked = _config.autoOnShutdown;
                SyncShutdownHook(_config.autoOnShutdown);

                if (changed)
                {
                    BackupEngine.SaveConfig(_config);
                    BackupEngine.Log(string.Format(
                        "Синхронизация состояния задач с ОС при старте: autoOnStartup={0}, autoOnShutdown={1}.",
                        _config.autoOnStartup, _config.autoOnShutdown));
                }

                if (!res.Success && IsLoaded && IsVisible)
                {
                    string details = res.Errors.Count > 0 ? string.Join("\n", res.Errors) : "Unknown Task Scheduler error";
                    ModernAlertDialog.ShowInfo(
                        this,
                        I18n.T("TaskErrorTitle"),
                        I18n.T("TaskDesyncFailedMsg", details),
                        _config);
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Ошибка завершения синхронизации задач при старте: " + ex.Message);
            }
            finally
            {
                _taskSyncInProgress = false;
                SetAutoTaskCheckboxesEnabled(true);
            }
        }

        private void HandleAutoTaskToggle(bool isStartup, bool desiredState)
        {
            if (_config == null) return;
            if (_taskSyncInProgress)
            {
                if (_chkStartup != null) _chkStartup.IsChecked = _config.autoOnStartup;
                if (_chkShutdown != null) _chkShutdown.IsChecked = _config.autoOnShutdown;
                return;
            }

            _taskSyncInProgress = true;
            SetAutoTaskCheckboxesEnabled(false);

            var candidate = CloneTaskSyncConfig(_config);
            if (isStartup) candidate.autoOnStartup = desiredState;
            else candidate.autoOnShutdown = desiredState;

            Task.Run(() =>
            {
                ScheduleManager.TaskSyncResult res = null;
                try
                {
                    res = ScheduleManager.UpdateTasks(candidate);
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка изменения задачи автобэкапа: " + ex.Message);
                    res = new ScheduleManager.TaskSyncResult();
                    res.Success = false;
                    res.Errors.Add(ex.Message);
                    var st = ScheduleManager.InspectSystemState();
                    res.EffectiveStartupEnabled = st.HasAnyStartupTrigger;
                    res.EffectiveShutdownEnabled = st.HasAnyShutdownTrigger;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        HandleToggleSyncResult(candidate, isStartup, desiredState, res);
                    }));
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка возврата результата переключения автобэкапа в UI: " + ex.Message);
                    _taskSyncInProgress = false;
                }
            });
        }

        private void HandleToggleSyncResult(AppConfig candidate, bool isStartup, bool desiredState, ScheduleManager.TaskSyncResult res)
        {
            if (!res.Success && res.AccessDenied && IsLoaded && IsVisible)
            {
                bool confirm = ModernAlertDialog.ShowConfirm(
                    this,
                    I18n.T("TaskAdminRequiredTitle"),
                    I18n.T("TaskAdminRequiredPrompt"),
                    _config);

                if (confirm)
                {
                    Task.Run(() =>
                    {
                        ScheduleManager.TaskSyncResult elevRes = ScheduleManager.UpdateTasksElevated(candidate);
                        try
                        {
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                FinalizeToggleSyncResult(isStartup, desiredState, elevRes);
                            }));
                        }
                        catch (Exception ex)
                        {
                            BackupEngine.Log("Ошибка возврата elevated-результата переключения автобэкапа в UI: " + ex.Message);
                            _taskSyncInProgress = false;
                        }
                    });
                    return;
                }
            }

            FinalizeToggleSyncResult(isStartup, desiredState, res);
        }

        private void FinalizeToggleSyncResult(bool isStartup, bool desiredState, ScheduleManager.TaskSyncResult res)
        {
            try
            {
                if (_config == null || res == null) return;

                _config.autoOnStartup = res.EffectiveStartupEnabled;
                _config.autoOnShutdown = res.EffectiveShutdownEnabled;

                if (_chkStartup != null) _chkStartup.IsChecked = _config.autoOnStartup;
                if (_chkShutdown != null) _chkShutdown.IsChecked = _config.autoOnShutdown;
                SyncShutdownHook(_config.autoOnShutdown);
                BackupEngine.SaveConfig(_config);

                bool actualTarget = isStartup ? _config.autoOnStartup : _config.autoOnShutdown;
                if (actualTarget != desiredState || !res.Success)
                {
                    string details = res.Errors.Count > 0 ? string.Join("\n", res.Errors) : "Task Scheduler synchronization mismatch.";
                    if (IsLoaded && IsVisible)
                    {
                        ModernAlertDialog.ShowInfo(
                            this,
                            I18n.T("TaskErrorTitle"),
                            I18n.T("TaskSyncFailedMsg", details),
                            _config);
                    }
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Ошибка применения результата переключения автобэкапа: " + ex.Message);
            }
            finally
            {
                _taskSyncInProgress = false;
                SetAutoTaskCheckboxesEnabled(true);
            }
        }

        private void SetAutoTaskCheckboxesEnabled(bool enabled)
        {
            if (_chkStartup != null) _chkStartup.IsEnabled = enabled;
            if (_chkShutdown != null) _chkShutdown.IsEnabled = enabled;
        }

        private static AppConfig CloneTaskSyncConfig(AppConfig src)
        {
            var copy = new AppConfig();
            if (src != null)
            {
                copy.autoOnStartup = src.autoOnStartup;
                copy.autoOnShutdown = src.autoOnShutdown;
                copy.language = src.language;
            }
            return copy;
        }

        private void OpenRestoreDialog()
        {
            try
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Visible;
                var win = new RestoreWindow(_config);
                win.Owner = this;
                win.ShowDialog();
                RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
            RefreshCards();
            }
            finally
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void OpenAddDialog()
        {
            try
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Visible;
                var win = new AddItemWindow(_config);
                win.Owner = this;
                if (win.ShowDialog() == true)
                {
                    RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
            RefreshCards();
                }
            }
            finally
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void OpenAddProgramDialog()
        {
            try
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Visible;
                var win = new AddProgramWindow(_config);
                win.Owner = this;
                if (win.ShowDialog() == true)
                {
                    RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
            RefreshCards();
                }
            }
            finally
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void OpenScannerDialog()
        {
            try
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Visible;
                var win = new ScannerWindow(_config, (addedCount) =>
                {
                    RefreshRootsList();
            RefreshExclusionsList();
            RefreshRedirectsList();
            RefreshCards();
                    MessageBox.Show(
                        I18n.CurrentLanguage == "en"
                            ? string.Format("Successfully added {0} new games with saves!\n\nThey now appear in your main list. Click the lightning button to back them up.", addedCount)
                            : string.Format("Успешно добавлено {0} новых игр с сохранениями!\n\nОни появились в главном списке. Нажмите «Создать бэкап», чтобы сохранить их.", addedCount),
                        I18n.CurrentLanguage == "en" ? "Game Scanner • Success" : "Сканер игр • Успех",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                });
                win.Owner = this;
                win.ShowDialog();
            }
            finally
            {
                if (_modalOverlay != null) _modalOverlay.Visibility = Visibility.Collapsed;
            }
        }
    }

    // ==========================================
    // ADD ITEM WINDOW
    // ==========================================
    public class AddItemWindow : Window
    {
        private AppConfig _config;
        private TextBox _nameBox;
        private ComboBox _typeCombo;
        private TextBox _descBox;
        private TextBox _pathsBox;
        private TextBox _registryBox;

        public AddItemWindow(AppConfig cfg)
        {
            _config = cfg ?? new AppConfig();
            var pal = WindowHelper.ApplyWindowTheme(this, _config);

            bool isEn = I18n.CurrentLanguage == "en";
            Title = isEn ? "Add Game or Program" : "Добавить игру или программу";
            Width = 690;
            Height = 840;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif");
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            var panel = new StackPanel { Margin = new Thickness(24) };

            // ==========================================
            // БЛОК АВТОПОИСКА НАСТРОЕК ПРОГРАММЫ
            // ==========================================
            var autoCard = new Border
            {
                Background = pal.AccentSoftBrush,
                BorderBrush = pal.AccentBorderBrush,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 18),
                AllowDrop = true
            };

            var autoStack = new StackPanel();

            var autoTitle = new TextBlock
            {
                Text = isEn ? "🎯 Auto-detect program data by shortcut (.lnk) or .exe" : "🎯 Автопоиск данных программы по ярлыку (.lnk) или .exe",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = pal.TextBrush,
                Margin = new Thickness(0, 0, 0, 4)
            };
            autoStack.Children.Add(autoTitle);

            var autoSubtitle = new TextBlock
            {
                Text = isEn
                    ? "Drag & drop a desktop shortcut or .exe file here — ClearCore will detect the name, AppData folders, and registry keys:"
                    : "Перетащите сюда ярлык с рабочего стола или файл .exe — программа сама определит название, папки в AppData и ветки реестра:",
                FontSize = 12,
                Foreground = pal.MutedTextBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            autoStack.Children.Add(autoSubtitle);

            var btnAutoDetect = new Button
            {
                Content = isEn ? "🚀 Choose shortcut (.lnk) or .exe to auto-detect" : "🚀 Выбрать ярлык (.lnk) или .exe для автопоиска данных",
                Height = 38,
                Background = pal.ControlBgBrush,
                Foreground = pal.AccentLightBrush,
                BorderBrush = pal.AccentBorderBrush,
                BorderThickness = new Thickness(1),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand,
                Padding = new Thickness(16, 0, 16, 0)
            };

            WindowHelper.RoundButton(btnAutoDetect, 14);

            var autoStatus = new TextBlock
            {
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.AccentLightBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };

            Action<string> runDetect = (filePath) =>
            {
                try
                {
                    var res = BackupEngine.DetectProgramData(filePath);
                    if (res != null)
                    {
                        if (!string.IsNullOrEmpty(res.SuggestedName)) _nameBox.Text = res.SuggestedName;
                        if (res.SuggestedType == "App") _typeCombo.SelectedIndex = 1;
                        else if (res.SuggestedType == "Game") _typeCombo.SelectedIndex = 0;

                        if (!string.IsNullOrEmpty(res.SuggestedDescription))
                            _descBox.Text = res.SuggestedDescription;

                        if (res.Paths != null && res.Paths.Count > 0)
                        {
                            _pathsBox.Text = string.Join(Environment.NewLine, res.Paths);
                        }

                        if (res.RegistryKeys != null && res.RegistryKeys.Count > 0)
                        {
                            _registryBox.Text = string.Join(Environment.NewLine, res.RegistryKeys);
                        }

                        autoStatus.Text = res.StatusMessage;
                        autoStatus.Visibility = Visibility.Visible;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show((isEn ? "Auto-detection error: " : "Ошибка автопоиска: ") + ex.Message, isEn ? "Error" : "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };

            btnAutoDetect.Click += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = isEn ? "Shortcuts & Programs (*.lnk;*.exe)|*.lnk;*.exe|All files (*.*)|*.*" : "Ярлыки и программы (*.lnk;*.exe)|*.lnk;*.exe|Все файлы (*.*)|*.*";
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    if (Directory.Exists(desktop)) ofd.InitialDirectory = desktop;

                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        runDetect(ofd.FileName);
                    }
                }
            };

            autoCard.Drop += (s, e) =>
            {
                if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                {
                    var files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
                    if (files != null && files.Length > 0)
                    {
                        runDetect(files[0]);
                    }
                }
            };
            autoCard.DragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                    e.Effects = System.Windows.DragDropEffects.Copy;
                else
                    e.Effects = System.Windows.DragDropEffects.None;
                e.Handled = true;
            };

            this.AllowDrop = true;
            this.Drop += (s, e) =>
            {
                if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                {
                    var files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
                    if (files != null && files.Length > 0)
                    {
                        runDetect(files[0]);
                    }
                }
            };
            this.DragOver += (s, e) =>
            {
                if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                    e.Effects = System.Windows.DragDropEffects.Copy;
                else
                    e.Effects = System.Windows.DragDropEffects.None;
                e.Handled = true;
            };

            autoStack.Children.Add(btnAutoDetect);
            autoStack.Children.Add(autoStatus);
            autoCard.Child = autoStack;
            panel.Children.Add(autoCard);

            panel.Children.Add(new TextBlock { Text = isEn ? "Game or program name:" : "Название игры или программы:", FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5), Foreground = pal.TextBrush });
            _nameBox = new TextBox { Background = pal.ControlBgBrush, Foreground = pal.TextBrush, BorderBrush = pal.BorderBrush, FontSize = 13.5, Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 12) };
            panel.Children.Add(_nameBox);

            panel.Children.Add(new TextBlock { Text = isEn ? "Type:" : "Тип:", FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5), Foreground = pal.TextBrush });
            _typeCombo = new ComboBox { Background = pal.ControlBgBrush, Foreground = pal.TextBrush, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 12) };
            _typeCombo.Items.Add(isEn ? "Game" : "Game (Игра)");
            _typeCombo.Items.Add(isEn ? "App" : "App (Программа)");
            _typeCombo.SelectedIndex = 0; // Default to Game in custom adder
            panel.Children.Add(_typeCombo);

            panel.Children.Add(new TextBlock { Text = isEn ? "Description (optional):" : "Описание (необязательно):", FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5), Foreground = pal.TextBrush });
            _descBox = new TextBox { Background = pal.ControlBgBrush, Foreground = pal.TextBrush, BorderBrush = pal.BorderBrush, FontSize = 13.5, Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 12) };
            panel.Children.Add(_descBox);

            panel.Children.Add(new TextBlock { Text = isEn ? "📁 Paths to saves or data folders (one path per line):" : "📁 Пути к сохранениям или папкам данных (каждый путь с новой строки):", FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5), Foreground = pal.TextBrush });

            // Accent Callout Tip Box
            var tipBorder = new Border
            {
                BorderBrush = pal.AccentBrush,
                BorderThickness = new Thickness(3.5, 0, 0, 0),
                Background = pal.AccentSoftBrush,
                CornerRadius = new CornerRadius(0, 6, 6, 0),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 6, 0, 12)
            };
            var tipStack = new StackPanel { Orientation = Orientation.Vertical };
            var tipHeader = new TextBlock
            {
                Text = isEn ? "TIP FOR PROGRAMS" : "СОВЕТ ДЛЯ ПРОГРАММ",
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = pal.AccentLightBrush,
                Margin = new Thickness(0, 0, 0, 4)
            };
            tipStack.Children.Add(tipHeader);
            var tipText = new TextBlock
            {
                Text = isEn
                    ? "For programs, specify settings folders (in AppData, Documents, or registry).\nUse the auto-detect button above — ClearCore will find and fill them automatically!"
                    : "Для программ указывайте папки настроек (в AppData, Документах или реестре).\nИспользуйте кнопку автопоиска выше — программа сама найдёт и подставит их!",
                FontSize = 12.5,
                Foreground = pal.SubtleTextBrush,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18
            };
            tipStack.Children.Add(tipText);
            tipBorder.Child = tipStack;
            panel.Children.Add(tipBorder);

            Action updateTip = () =>
            {
                bool isApp = _typeCombo.SelectedIndex == 1;
                autoCard.Visibility = isApp ? Visibility.Visible : Visibility.Collapsed;
                if (isApp)
                {
                    tipHeader.Text = isEn ? "TIP FOR PROGRAMS" : "СОВЕТ ДЛЯ ПРОГРАММ";
                    tipText.Text = isEn
                        ? "For programs, specify settings folders (in AppData, Documents, or registry).\nUse the auto-detect button above — ClearCore will find and fill them automatically!"
                        : "Для программ указывайте папки настроек (в AppData, Документах или реестре).\nИспользуйте кнопку автопоиска выше — программа сама найдёт и подставит их!";
                }
                else
                {
                    tipHeader.Text = isEn ? "TIP FOR GAMES" : "СОВЕТ ДЛЯ ИГР";
                    tipText.Text = isEn
                        ? "Specify the saves/configs folder only, not the entire game installation (20–50 GB).\nTo automatically find saves for Steam and standalone games, use Game Scanner."
                        : "Указывайте папку с самими сейвами или конфигами, а не всю установленную игру (на 20–50 ГБ).\nДля автоматического поиска сохранений торрент- и Steam-игр используйте «1. Сканер игр».";
                }
            };
            _typeCombo.SelectionChanged += (s, e) => updateTip();
            updateTip();

            _pathsBox = new TextBox { Background = pal.ControlBgBrush, Foreground = pal.TextBrush, BorderBrush = pal.BorderBrush, FontSize = 13, Height = 80, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 8) };
            panel.Children.Add(_pathsBox);

            var pathButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            var btnAddFolder = new Button { Content = isEn ? "📁 Browse folder..." : "📁 Выбрать папку...", Background = pal.ControlBgBrush, Foreground = pal.TextBrush, BorderBrush = pal.BorderBrush, Padding = new Thickness(14, 6, 14, 6), BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
            WindowHelper.RoundButton(btnAddFolder, 14);
            btnAddFolder.Click += (s, e) =>
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        if (!string.IsNullOrEmpty(_pathsBox.Text)) _pathsBox.Text += Environment.NewLine;
                        _pathsBox.Text += fbd.SelectedPath;
                    }
                }
            };
            pathButtons.Children.Add(btnAddFolder);

            var btnAddFile = new Button { Content = isEn ? "📄 Browse file..." : "📄 Выбрать файл...", Background = pal.ControlBgBrush, Foreground = pal.TextBrush, BorderBrush = pal.BorderBrush, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(10, 0, 0, 0), BorderThickness = new Thickness(1), Cursor = System.Windows.Input.Cursors.Hand };
            WindowHelper.RoundButton(btnAddFile, 14);
            btnAddFile.Click += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        if (!string.IsNullOrEmpty(_pathsBox.Text)) _pathsBox.Text += Environment.NewLine;
                        _pathsBox.Text += ofd.FileName;
                    }
                }
            };
            pathButtons.Children.Add(btnAddFile);
            panel.Children.Add(pathButtons);

            panel.Children.Add(new TextBlock { Text = isEn ? "🔑 Registry keys (optional, e.g. HKEY_CURRENT_USER\\Software\\...):" : "🔑 Ветки реестра (необязательно, например HKEY_CURRENT_USER\\Software\\...):", FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5), Foreground = pal.TextBrush });
            _registryBox = new TextBox { Background = pal.ControlBgBrush, Foreground = pal.TextBrush, BorderBrush = pal.BorderBrush, FontSize = 13, Height = 60, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 20) };
            panel.Children.Add(_registryBox);

            var btnSave = new Button
            {
                Content = isEn ? "Save" : "Сохранить",
                Background = pal.AccentBrush,
                Foreground = pal.AccentOnTextBrush,
                BorderBrush = pal.AccentBorderBrush,
                BorderThickness = new Thickness(1),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(24, 10, 24, 10),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            WindowHelper.RoundButton(btnSave, 18);
            btnSave.Click += (s, e) =>
            {
                string name = (_nameBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(name))
                {
                    MessageBox.Show(isEn ? "Please enter a name!" : "Введите название!", isEn ? "Attention" : "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var paths = (_pathsBox.Text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => !string.IsNullOrEmpty(x)).ToList();
                var reg = (_registryBox.Text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => !string.IsNullOrEmpty(x)).ToList();

                // Проверка: не указал ли пользователь корневую папку игры с .exe
                foreach (var p in paths)
                {
                    try
                    {
                        string exp = Environment.ExpandEnvironmentVariables(p);
                        if (Directory.Exists(exp))
                        {
                            var di = new DirectoryInfo(exp);
                            var exes = di.GetFiles("*.exe", SearchOption.TopDirectoryOnly);
                            if (exes.Length > 0)
                            {
                                var res = MessageBox.Show(
                                    isEn
                                        ? string.Format("Attention!\nFolder «{0}» contains game executable files ({1}).\n\nIt looks like you selected the game installation folder instead of saves.\nBacking up the entire game can take tens of gigabytes.\n\nAre you sure you want to add this folder?", di.Name, exes[0].Name)
                                        : string.Format("Внимание!\nПапка «{0}» содержит исполняемые файлы игры ({1}).\n\nПохоже, вы указали папку установки самой игры, а не сохранения.\nРезервное копирование всей игры может занять десятки гигабайт.\n\nВы уверены, что хотите добавить именно эту папку?", di.Name, exes[0].Name),
                                    isEn ? "Game Folder Warning" : "Предупреждение о папке игры",
                                    MessageBoxButton.YesNo,
                                    MessageBoxImage.Warning);
                                if (res == MessageBoxResult.No)
                                {
                                    return;
                                }
                                break;
                            }
                        }
                    }
                    catch { }
                }

                var item = new BackupItem
                {
                    id = BackupEngine.SanitizeFileName(name).ToLower().Replace(' ', '_'),
                    name = name,
                    type = _typeCombo.SelectedIndex == 0 ? "Game" : "App",
                    description = _descBox.Text ?? "",
                    paths = paths,
                    registryKeys = reg,
                    enabled = true,
                    lastBackup = isEn ? "Pending backup" : "Ожидает бэкапа",
                    lastSize = 0
                };

                _config.items.Add(item);
                BackupEngine.SaveConfig(_config);
                DialogResult = true;
                Close();
            };
            panel.Children.Add(btnSave);

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = panel
            };
            WindowHelper.WrapAsGlassModal(this, scroll, Title, null, pal);
        }
    }

    // ==========================================
    // RESTORE WINDOW
    // ==========================================
    public class RestoreWindow : Window
    {
        private AppConfig _config;
        private List<CheckBox> _itemCheckboxes = new List<CheckBox>();

        public RestoreWindow(AppConfig cfg)
        {
            _config = cfg ?? new AppConfig();
            var pal = WindowHelper.ApplyWindowTheme(this, _config);

            Title = I18n.CurrentLanguage == "en" ? "Restore Backups" : "Восстановление резервных копий";
            Width = 760;
            Height = 650;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif");
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            var mainGrid = new Grid { Margin = new Thickness(26, 8, 26, 22) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var stack = new StackPanel();
            foreach (var it in _config.items)
            {
                var chk = new CheckBox
                {
                    Content = string.Format("{0} ({1})", it.name, it.type == "Game" ? (I18n.CurrentLanguage == "en" ? "Game" : "Игра") : (I18n.CurrentLanguage == "en" ? "App" : "Программа")),
                    ToolTip = I18n.T("RestoreItemChkDesc"),
                    IsChecked = true,
                    Tag = it.id,
                    FontSize = 14,
                    Foreground = pal.TextBrush,
                    Margin = new Thickness(0, 6, 0, 6),
                    Cursor = System.Windows.Input.Cursors.Hand
                };
                _itemCheckboxes.Add(chk);
                stack.Children.Add(chk);
            }

            var scroll = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(scroll, 0);
            mainGrid.Children.Add(scroll);

            var bottomBar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            var btnRestore = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "🔄 Restore Selected" : "🔄 Восстановить выбранные",
                Background = pal.AccentBrush,
                Foreground = pal.AccentOnTextBrush,
                BorderBrush = pal.AccentBorderBrush,
                BorderThickness = new Thickness(1),
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(26, 12, 26, 12),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            var rTpl = new ControlTemplate(typeof(Button));
            var rBorder = new FrameworkElementFactory(typeof(Border));
            rBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(22));
            rBorder.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            rBorder.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            rBorder.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            rBorder.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var rCp = new FrameworkElementFactory(typeof(ContentPresenter));
            rCp.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
            rCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            rBorder.AppendChild(rCp);
            rTpl.VisualTree = rBorder;
            btnRestore.Template = rTpl;
            btnRestore.Click += async (s, e) =>
            {
                var selectedIds = _itemCheckboxes.Where(x => x.IsChecked == true).Select(x => x.Tag as string).ToList();
                if (selectedIds.Count == 0)
                {
                    ModernAlertDialog.ShowInfo(this, I18n.CurrentLanguage == "en" ? "Notice" : "Внимание", I18n.CurrentLanguage == "en" ? "Select at least one item!" : "Выберите хотя бы один элемент!", _config);
                    return;
                }

                var selectedItems = _config != null && _config.items != null
                    ? _config.items.Where(x => selectedIds.Contains(x.id))
                    : null;
                if (BackupEngine.RequiresAdminForItems(selectedItems, true) && !BackupEngine.IsRunningAsAdministrator())
                {
                    bool isEn = I18n.CurrentLanguage == "en";
                    var warn = MessageBox.Show(
                        isEn
                            ? "Some selected items restore to system registry keys (HKEY_LOCAL_MACHINE) or protected system folders (ProgramData / Program Files).\n\n• Yes — Restart ClearCore as Administrator\n• No — Continue without Administrator rights\n• Cancel — Abort"
                            : "Некоторые выбранные элементы восстанавливаются в системные ветки реестра (HKEY_LOCAL_MACHINE) или защищённые папки (ProgramData / Program Files).\n\n• Да — Перезапустить ClearCore от имени администратора\n• Нет — Продолжить без прав администратора\n• Отмена — Прервать",
                        isEn ? "Administrator Rights Required" : "Нужны права администратора",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Warning);
                    if (warn == MessageBoxResult.Cancel) return;
                    if (warn == MessageBoxResult.Yes)
                    {
                        try
                        {
                            var psi = new ProcessStartInfo
                            {
                                FileName = Process.GetCurrentProcess().MainModule.FileName,
                                UseShellExecute = true,
                                Verb = "runas"
                            };
                            Process.Start(psi);
                            System.Windows.Application.Current.Shutdown();
                        }
                        catch (Exception ex) { BackupEngine.Log("Ошибка перезапуска от имени администратора: " + ex.Message); }
                        return;
                    }
                }

                btnRestore.IsEnabled = false;
                btnRestore.Content = I18n.CurrentLanguage == "en" ? "Restoring..." : "Восстановление...";

                await Task.Run(() => BackupEngine.PerformRestore(_config, selectedIds));

                if (!IsLoaded) return;
                ModernAlertDialog.ShowInfo(
                    this,
                    I18n.CurrentLanguage == "en" ? "Success" : "Успех",
                    I18n.CurrentLanguage == "en" ? "Restore completed successfully!" : "Восстановление успешно завершено!",
                    _config);
                Close();
            };
            bottomBar.Children.Add(btnRestore);

            var btnCancel = new Button { Content = I18n.CurrentLanguage == "en" ? "Cancel" : "Отмена", Background = pal.ControlBgBrush, Foreground = pal.TextBrush, BorderBrush = pal.BorderBrush, BorderThickness = new Thickness(1), FontSize = 14.5, FontWeight = FontWeights.SemiBold, Padding = new Thickness(24, 12, 24, 12), Margin = new Thickness(10, 0, 0, 0), Cursor = System.Windows.Input.Cursors.Hand };
            var cTpl = new ControlTemplate(typeof(Button));
            var cBorder = new FrameworkElementFactory(typeof(Border));
            cBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(22));
            cBorder.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            cBorder.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            cBorder.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            cBorder.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cCp = new FrameworkElementFactory(typeof(ContentPresenter));
            cCp.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
            cCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cBorder.AppendChild(cCp);
            cTpl.VisualTree = cBorder;
            btnCancel.Template = cTpl;
            btnCancel.Click += (s, e) => Close();
            bottomBar.Children.Add(btnCancel);

            Grid.SetRow(bottomBar, 1);
            mainGrid.Children.Add(bottomBar);

            WindowHelper.WrapAsGlassModal(
                this,
                mainGrid,
                I18n.CurrentLanguage == "en" ? "Restore Backups" : "Восстановление резервных копий",
                I18n.CurrentLanguage == "en"
                    ? "Select games and programs — saved files and registry keys will return to their original locations."
                    : "Выберите игры и программы — файлы сохранений и ветки реестра вернутся на исходные места.",
                pal);
        }
    }

    // ==========================================
    // PROMPT DIALOG
    // ==========================================
    public class PromptDialog : Window
    {
        public string InputText { get; private set; }
        private TextBox _inputBox;

        public PromptDialog(string title, string prompt, string defaultVal = "", Window owner = null, bool isLight = false, AppConfig cfg = null)
        {
            if (cfg == null) cfg = new AppConfig { theme = isLight ? "light" : "dark", themeMode = isLight ? "light" : "dark" };
            var pal = WindowHelper.ApplyWindowTheme(this, cfg);
            Title = title;
            Width = 580;
            Height = 290;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Owner = owner;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif");

            var mainGrid = new Grid { Margin = new Thickness(26, 6, 26, 22) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var lbl = new TextBlock
            {
                Text = prompt,
                FontSize = 13,
                Foreground = pal.SubtleTextBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            };
            Grid.SetRow(lbl, 0);
            mainGrid.Children.Add(lbl);

            _inputBox = new TextBox
            {
                Text = defaultVal,
                FontSize = 13.5,
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 16)
            };
            Grid.SetRow(_inputBox, 1);
            mainGrid.Children.Add(_inputBox);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetRow(btns, 2);

            var btnOk = new Button
            {
                Content = "OK",
                Width = 104,
                Height = 36,
                Background = pal.AccentBrush,
                Foreground = pal.AccentOnTextBrush,
                BorderBrush = pal.AccentBorderBrush,
                BorderThickness = new Thickness(1),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            WindowHelper.RoundButton(btnOk, 18);
            btnOk.Click += (s, e) =>
            {
                InputText = (_inputBox.Text ?? "").Trim();
                DialogResult = true;
            };

            var btnCancel = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "Cancel" : "Отмена",
                Width = 100,
                Height = 36,
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            WindowHelper.RoundButton(btnCancel, 18);
            btnCancel.Click += (s, e) => DialogResult = false;

            btns.Children.Add(btnOk);
            btns.Children.Add(btnCancel);
            mainGrid.Children.Add(btns);

            WindowHelper.WrapAsGlassModal(this, mainGrid, title, null, pal, () => { DialogResult = false; Close(); });
            Loaded += (s, e) => { _inputBox.Focus(); _inputBox.SelectAll(); };
        }
    }

    // ==========================================
    // ADD REDIRECT DIALOG
    // ==========================================
    public class AddRedirectDialog : Window
    {
        public string SourcePath { get; private set; }
        public string TargetPath { get; private set; }

        private TextBox _sourceBox;
        private TextBox _targetBox;

        public AddRedirectDialog(Window owner = null, bool isLight = false, AppConfig cfg = null)
        {
            if (cfg == null) cfg = new AppConfig { theme = isLight ? "light" : "dark", themeMode = isLight ? "light" : "dark" };
            var pal = WindowHelper.ApplyWindowTheme(this, cfg);
            Title = I18n.CurrentLanguage == "en" ? "Add Path Redirection" : "Добавить перенаправление путей";
            Width = 650;
            Height = 375;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Owner = owner;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif");

            var mainGrid = new Grid { Margin = new Thickness(26, 6, 26, 22) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Source
            var srcPanel = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 16) };
            srcPanel.Children.Add(new TextBlock
            {
                Text = I18n.CurrentLanguage == "en" ? "Source path (From):" : "Исходный путь (Откуда):",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.SubtleTextBrush,
                Margin = new Thickness(0, 0, 0, 6)
            });
            var srcRow = new Grid();
            srcRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            srcRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _sourceBox = new TextBox
            {
                FontSize = 13,
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(_sourceBox, 0);
            srcRow.Children.Add(_sourceBox);

            var btnBrowseSrc = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "📁 Browse..." : "📁 Обзор...",
                Padding = new Thickness(12, 6, 12, 6),
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            WindowHelper.RoundButton(btnBrowseSrc, 14);
            btnBrowseSrc.Click += (s, e) =>
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    fbd.Description = I18n.CurrentLanguage == "en" ? "Select source folder to redirect:" : "Выберите исходную папку для перенаправления:";
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        _sourceBox.Text = fbd.SelectedPath;
                }
            };
            Grid.SetColumn(btnBrowseSrc, 1);
            srcRow.Children.Add(btnBrowseSrc);
            srcPanel.Children.Add(srcRow);
            Grid.SetRow(srcPanel, 0);
            mainGrid.Children.Add(srcPanel);

            // Target
            var dstPanel = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 0, 0, 20) };
            dstPanel.Children.Add(new TextBlock
            {
                Text = I18n.CurrentLanguage == "en" ? "Target path (Replace with):" : "Целевой путь (Куда подменять):",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = pal.SubtleTextBrush,
                Margin = new Thickness(0, 0, 0, 6)
            });
            var dstRow = new Grid();
            dstRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dstRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _targetBox = new TextBox
            {
                FontSize = 13,
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(_targetBox, 0);
            dstRow.Children.Add(_targetBox);

            var btnBrowseDst = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "📁 Browse..." : "📁 Обзор...",
                Padding = new Thickness(12, 6, 12, 6),
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            WindowHelper.RoundButton(btnBrowseDst, 14);
            btnBrowseDst.Click += (s, e) =>
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    fbd.Description = I18n.CurrentLanguage == "en" ? "Select target folder:" : "Выберите целевую папку подмены:";
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        _targetBox.Text = fbd.SelectedPath;
                }
            };
            Grid.SetColumn(btnBrowseDst, 1);
            dstRow.Children.Add(btnBrowseDst);
            dstPanel.Children.Add(dstRow);
            Grid.SetRow(dstPanel, 1);
            mainGrid.Children.Add(dstPanel);

            // Action Buttons
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetRow(btns, 2);

            var btnSave = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "Save rule" : "Сохранить правило",
                Width = 165,
                Height = 36,
                Background = pal.AccentBrush,
                Foreground = pal.AccentOnTextBrush,
                BorderBrush = pal.AccentBorderBrush,
                BorderThickness = new Thickness(1),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            WindowHelper.RoundButton(btnSave, 18);
            btnSave.Click += (s, e) =>
            {
                string src = (_sourceBox.Text ?? "").Trim();
                string dst = (_targetBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(src) || string.IsNullOrEmpty(dst))
                {
                    MessageBox.Show(
                        I18n.CurrentLanguage == "en" ? "Please fill in both paths (Source and Target)." : "Пожалуйста, заполните оба пути (Откуда и Куда).",
                        I18n.CurrentLanguage == "en" ? "Error" : "Ошибка",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
                if (src.TrimEnd('\\', '/').Equals(dst.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(
                        I18n.CurrentLanguage == "en" ? "Source and target paths cannot be identical." : "Исходный и целевой пути не могут совпадать.",
                        I18n.CurrentLanguage == "en" ? "Error" : "Ошибка",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
                SourcePath = src;
                TargetPath = dst;
                DialogResult = true;
            };

            var btnCancel = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "Cancel" : "Отмена",
                Width = 100,
                Height = 36,
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            WindowHelper.RoundButton(btnCancel, 18);
            btnCancel.Click += (s, e) => DialogResult = false;

            btns.Children.Add(btnSave);
            btns.Children.Add(btnCancel);
            mainGrid.Children.Add(btns);

            WindowHelper.WrapAsGlassModal(this, mainGrid, Title, null, pal, () => { DialogResult = false; Close(); });
        }
    }

    // ==========================================
    // SHUTDOWN BLOCKER (WIN32)
    // ==========================================
    public sealed class ShutdownBlocker : IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool ShutdownBlockReasonCreate(IntPtr hWnd, string pwszReason);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ShutdownBlockReasonDestroy(IntPtr hWnd);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessShutdownParameters(uint dwLevel, uint dwFlags);

        private sealed class GuardNativeWindow : NativeWindow
        {
            public GuardNativeWindow()
            {
                var cp = new CreateParams();
                cp.Caption = "ClearCore Shutdown Guard";
                cp.X = -32000;
                cp.Y = -32000;
                cp.Width = 0;
                cp.Height = 0;
                cp.Style = 0; // Top-level overlapped window (NOT HWND_MESSAGE)
                cp.ExStyle = 0x00000080; // WS_EX_TOOLWINDOW
                CreateHandle(cp);
            }
        }

        private IntPtr _hwnd;
        private GuardNativeWindow _ownedWindow;
        private bool _reasonCreated;
        private bool _disposed;

        public static void EnsureEarlyShutdownOrder()
        {
            try
            {
                if (!SetProcessShutdownParameters(0x3FF, 0))
                {
                    int err = Marshal.GetLastWin32Error();
                    BackupEngine.Log("SetProcessShutdownParameters предупреждение (Win32=" + err + ")");
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Ошибка SetProcessShutdownParameters: " + ex.Message);
            }
        }

        public ShutdownBlocker(IntPtr existingHwnd, string reason)
        {
            EnsureEarlyShutdownOrder();
            try
            {
                _hwnd = existingHwnd;
                if (_hwnd == IntPtr.Zero)
                {
                    _ownedWindow = new GuardNativeWindow();
                    _hwnd = _ownedWindow.Handle;
                }

                if (_hwnd != IntPtr.Zero)
                {
                    string safeReason = string.IsNullOrEmpty(reason)
                        ? "ClearCore: saving backup before shutdown..."
                        : reason;
                    _reasonCreated = ShutdownBlockReasonCreate(_hwnd, safeReason);
                    if (_reasonCreated)
                    {
                        BackupEngine.Log("Установлена блокировка завершения Windows (ShutdownBlockReasonCreate).");
                    }
                    else
                    {
                        int err = Marshal.GetLastWin32Error();
                        BackupEngine.Log("Не удалось установить ShutdownBlockReasonCreate (Win32=" + err + ").");
                    }
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Исключение в ShutdownBlocker: " + ex.Message);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_reasonCreated && _hwnd != IntPtr.Zero)
            {
                try
                {
                    if (!ShutdownBlockReasonDestroy(_hwnd))
                    {
                        int err = Marshal.GetLastWin32Error();
                        BackupEngine.Log("Предупреждение ShutdownBlockReasonDestroy (Win32=" + err + ").");
                    }
                    else
                    {
                        BackupEngine.Log("Блокировка завершения Windows снята (ShutdownBlockReasonDestroy).");
                    }
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка ShutdownBlockReasonDestroy: " + ex.Message);
                }
            }

            if (_ownedWindow != null)
            {
                try
                {
                    _ownedWindow.DestroyHandle();
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Ошибка уничтожения окна ShutdownBlocker: " + ex.Message);
                }
                _ownedWindow = null;
            }
        }
    }

    // ==========================================
    // SCHEDULE MANAGER
    // ==========================================
    public static class ScheduleManager
    {
        private const string ActiveStartupTask = "ClearCore_Startup";
        private const string ActiveShutdownTask = "ClearCore_Shutdown";
        private static readonly string[] LegacyStartupTasks = new string[] { "Savero_Startup", "Backuper_Startup" };
        private static readonly string[] LegacyShutdownTasks = new string[] { "Savero_Shutdown", "Backuper_Shutdown" };
        private const string RunSubKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private static readonly string[] TrackedRunValueNames = new string[]
        {
            "ClearCore", "ClearCore_Startup", "Savero", "Savero_Startup", "Backuper", "Backuper_Startup"
        };

        public sealed class SystemScheduleState
        {
            public bool ClearCoreStartupExists { get; set; }
            public bool ClearCoreStartupAccessDenied { get; set; }
            public bool StartupTaskNeedsUpdate { get; set; }
            public List<string> LegacyStartupTasksFound { get; set; }
            public bool ClearCoreShutdownExists { get; set; }
            public bool ClearCoreShutdownAccessDenied { get; set; }
            public bool ShutdownTaskNeedsUpdate { get; set; }
            public List<string> LegacyShutdownTasksFound { get; set; }
            public List<string> HkcuRunEntries { get; set; }
            public List<string> HklmRunEntries { get; set; }

            public SystemScheduleState()
            {
                LegacyStartupTasksFound = new List<string>();
                LegacyShutdownTasksFound = new List<string>();
                HkcuRunEntries = new List<string>();
                HklmRunEntries = new List<string>();
            }

            public bool HasAnyStartupTrigger
            {
                get
                {
                    return ClearCoreStartupExists ||
                           LegacyStartupTasksFound.Count > 0 ||
                           HkcuRunEntries.Count > 0 ||
                           HklmRunEntries.Count > 0;
                }
            }

            public bool HasAnyShutdownTrigger
            {
                get
                {
                    return ClearCoreShutdownExists ||
                           LegacyShutdownTasksFound.Count > 0;
                }
            }
        }

        public sealed class TaskSyncResult
        {
            public bool Success { get; set; }
            public bool AccessDenied { get; set; }
            public bool EffectiveStartupEnabled { get; set; }
            public bool EffectiveShutdownEnabled { get; set; }
            public List<string> Errors { get; set; }
            public List<string> CleanedLegacyItems { get; set; }

            public TaskSyncResult()
            {
                Errors = new List<string>();
                CleanedLegacyItems = new List<string>();
            }
        }

        public static string GetCurrentExePath()
        {
            string exePath = null;
            try
            {
                var proc = Process.GetCurrentProcess();
                if (proc != null && proc.MainModule != null)
                    exePath = proc.MainModule.FileName;
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Не удалось определить MainModule.FileName: " + ex.Message);
            }

            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            {
                exePath = Path.Combine(BackupEngine.AppDir, "ClearCore.exe");
            }
            return exePath;
        }

        public static bool IsProcessElevated()
        {
            try
            {
                using (var id = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Не удалось проверить права администратора: " + ex.Message);
                return false;
            }
        }

        private static bool RunSchtasks(string args, out int exitCode, out string stdout, out string stderr)
        {
            exitCode = -1;
            stdout = "";
            stderr = "";
            try
            {
                Encoding oemEnc = Encoding.Default;
                try
                {
                    oemEnc = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
                }
                catch (Exception ex)
                {
                    BackupEngine.Log("Предупреждение OEM-кодировки для schtasks: " + ex.Message);
                }

                var psi = new ProcessStartInfo("schtasks.exe", args)
                {
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = oemEnc,
                    StandardErrorEncoding = oemEnc
                };

                var outSb = new StringBuilder();
                var errSb = new StringBuilder();

                using (var proc = new Process())
                {
                    proc.StartInfo = psi;
                    proc.OutputDataReceived += (s, e) => { if (e.Data != null) outSb.AppendLine(e.Data); };
                    proc.ErrorDataReceived += (s, e) => { if (e.Data != null) errSb.AppendLine(e.Data); };

                    if (!proc.Start())
                    {
                        stderr = "Failed to start schtasks.exe";
                        return false;
                    }

                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    if (!proc.WaitForExit(15000))
                    {
                        try { proc.Kill(); }
                        catch (Exception kex) { BackupEngine.Log("Ошибка принудительного завершения schtasks: " + kex.Message); }
                        stderr = "schtasks.exe timed out (" + args + ")";
                        BackupEngine.Log(stderr);
                        return false;
                    }

                    proc.WaitForExit();
                    exitCode = proc.ExitCode;
                }

                stdout = outSb.ToString().Trim();
                stderr = errSb.ToString().Trim();
                return true;
            }
            catch (Exception ex)
            {
                stderr = ex.Message;
                BackupEngine.Log(string.Format("Исключение запуска schtasks.exe ({0}): {1}", args, ex.Message));
                return false;
            }
        }

        private static bool IsAccessDeniedText(string stdout, string stderr)
        {
            string combined = ((stdout ?? "") + "\n" + (stderr ?? "")).ToLowerInvariant();
            return combined.Contains("access is denied") ||
                   combined.Contains("отказано в доступе") ||
                   combined.Contains("0x80070005") ||
                   combined.Contains("privilege") ||
                   combined.Contains("привилеги");
        }

        private static bool IsTaskNotFoundText(string stdout, string stderr)
        {
            string combined = ((stdout ?? "") + "\n" + (stderr ?? "")).ToLowerInvariant();
            return combined.Contains("cannot find the file") ||
                   combined.Contains("does not exist") ||
                   combined.Contains("не удается найти указанный файл") ||
                   combined.Contains("не удаётся найти указанный файл") ||
                   combined.Contains("указанная задача не существует") ||
                   combined.Contains("0x80070002");
        }

        private static void QueryTaskState(string taskName, out bool exists, out bool accessDenied, out string rawXml)
        {
            exists = false;
            accessDenied = false;
            rawXml = "";

            int code;
            string stdout;
            string stderr;
            string args = string.Format("/query /tn \"{0}\" /xml", taskName);
            if (!RunSchtasks(args, out code, out stdout, out stderr))
            {
                exists = true;
                accessDenied = IsAccessDeniedText(stdout, stderr);
                return;
            }

            if (code == 0)
            {
                exists = true;
                rawXml = stdout ?? "";
                return;
            }

            if (IsTaskNotFoundText(stdout, stderr))
            {
                exists = false;
                return;
            }

            if (IsAccessDeniedText(stdout, stderr))
            {
                exists = true;
                accessDenied = true;
                BackupEngine.Log(string.Format("Нет доступа к проверке задачи {0}: {1}", taskName, string.IsNullOrEmpty(stderr) ? stdout : stderr));
                return;
            }

            // Неизвестная ошибка — консервативно не скрываем возможное наличие задачи
            exists = false;
            BackupEngine.Log(string.Format("schtasks /query {0} завершился с кодом {1}: {2}", taskName, code, string.IsNullOrEmpty(stderr) ? stdout : stderr));
        }

        private static string DecodeXmlText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text
                .Replace("&quot;", "\"")
                .Replace("&apos;", "'")
                .Replace("&lt;", "<")
                .Replace("&gt;", ">")
                .Replace("&amp;", "&")
                .Trim();
        }

        private static bool TaskXmlNeedsUpdate(string rawXml, string expectedExePath, string expectedArg)
        {
            if (string.IsNullOrEmpty(rawXml)) return true;
            try
            {
                var cmdMatch = Regex.Match(rawXml, @"<Command>\s*(.*?)\s*</Command>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                if (!cmdMatch.Success) return true;
                string cmdVal = DecodeXmlText(cmdMatch.Groups[1].Value).Trim('"');
                if (!string.Equals(cmdVal, expectedExePath, StringComparison.OrdinalIgnoreCase))
                    return true;

                var argMatch = Regex.Match(rawXml, @"<Arguments>\s*(.*?)\s*</Arguments>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                string argVal = argMatch.Success ? DecodeXmlText(argMatch.Groups[1].Value) : "";
                if (argVal.IndexOf(expectedArg, StringComparison.OrdinalIgnoreCase) < 0)
                    return true;

                if (rawXml.IndexOf("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>", StringComparison.OrdinalIgnoreCase) < 0)
                    return true;
                if (rawXml.IndexOf("<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>", StringComparison.OrdinalIgnoreCase) < 0)
                    return true;

                return false;
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Ошибка анализа XML задачи планировщика: " + ex.Message);
                return true;
            }
        }

        private static bool IsTrackedRunEntry(string valueName, object rawData)
        {
            foreach (var name in TrackedRunValueNames)
            {
                if (string.Equals(valueName, name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            string data = rawData != null ? rawData.ToString() : "";
            return data.IndexOf("ClearCore.exe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   data.IndexOf("Savero.exe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   data.IndexOf("Backuper.exe", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static List<string> FindRunEntriesInRoot(Microsoft.Win32.RegistryKey rootKey)
        {
            var found = new List<string>();
            try
            {
                using (var key = rootKey.OpenSubKey(RunSubKeyPath, false))
                {
                    if (key == null) return found;
                    foreach (var valName in key.GetValueNames())
                    {
                        object val = key.GetValue(valName);
                        if (IsTrackedRunEntry(valName, val))
                            found.Add(valName);
                    }
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Ошибка чтения ветки автозапуска реестра: " + ex.Message);
            }
            return found;
        }

        public static SystemScheduleState InspectSystemState()
        {
            var state = new SystemScheduleState();
            string exePath = GetCurrentExePath();

            bool exists;
            bool denied;
            string xml;

            QueryTaskState(ActiveStartupTask, out exists, out denied, out xml);
            state.ClearCoreStartupExists = exists;
            state.ClearCoreStartupAccessDenied = denied;
            if (exists && !denied)
                state.StartupTaskNeedsUpdate = TaskXmlNeedsUpdate(xml, exePath, "--startup");

            foreach (var legacy in LegacyStartupTasks)
            {
                bool lExists, lDenied;
                string lXml;
                QueryTaskState(legacy, out lExists, out lDenied, out lXml);
                if (lExists) state.LegacyStartupTasksFound.Add(legacy);
            }

            QueryTaskState(ActiveShutdownTask, out exists, out denied, out xml);
            state.ClearCoreShutdownExists = exists;
            state.ClearCoreShutdownAccessDenied = denied;
            if (exists && !denied)
                state.ShutdownTaskNeedsUpdate = TaskXmlNeedsUpdate(xml, exePath, "--shutdown");

            foreach (var legacy in LegacyShutdownTasks)
            {
                bool lExists, lDenied;
                string lXml;
                QueryTaskState(legacy, out lExists, out lDenied, out lXml);
                if (lExists) state.LegacyShutdownTasksFound.Add(legacy);
            }

            state.HkcuRunEntries = FindRunEntriesInRoot(Microsoft.Win32.Registry.CurrentUser);
            state.HklmRunEntries = FindRunEntriesInRoot(Microsoft.Win32.Registry.LocalMachine);
            return state;
        }

        private static string BuildTaskXml(string exePath, string arguments, bool isShutdownEvent)
        {
            string userName = Environment.UserName;
            try
            {
                using (var id = WindowsIdentity.GetCurrent())
                {
                    if (id != null && !string.IsNullOrEmpty(id.Name))
                        userName = id.Name;
                }
            }
            catch (Exception ex)
            {
                BackupEngine.Log("Не удалось получить имя пользователя WindowsIdentity: " + ex.Message);
            }

            string escUser = SecurityElement.Escape(userName);
            string escExe = SecurityElement.Escape(exePath);
            string escArgs = SecurityElement.Escape(arguments);

            string triggerXml = isShutdownEvent
                ? "    <EventTrigger>\r\n" +
                  "      <Enabled>true</Enabled>\r\n" +
                  "      <Subscription>&lt;QueryList&gt;&lt;Query Id=\"0\" Path=\"System\"&gt;&lt;Select Path=\"System\"&gt;*[System[(EventID=1074)]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>\r\n" +
                  "    </EventTrigger>"
                : string.Format(
                  "    <LogonTrigger>\r\n" +
                  "      <Enabled>true</Enabled>\r\n" +
                  "      <UserId>{0}</UserId>\r\n" +
                  "    </LogonTrigger>", escUser);

            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-16\"?>");
            sb.AppendLine("<Task version=\"1.3\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">");
            sb.AppendLine("  <RegistrationInfo>");
            sb.AppendLine("    <Description>ClearCore automatic backup task</Description>");
            sb.AppendLine("  </RegistrationInfo>");
            sb.AppendLine("  <Triggers>");
            sb.AppendLine(triggerXml);
            sb.AppendLine("  </Triggers>");
            sb.AppendLine("  <Principals>");
            sb.AppendLine("    <Principal id=\"Author\">");
            sb.AppendLine(string.Format("      <UserId>{0}</UserId>", escUser));
            sb.AppendLine("      <LogonType>InteractiveToken</LogonType>");
            sb.AppendLine("      <RunLevel>LeastPrivilege</RunLevel>");
            sb.AppendLine("    </Principal>");
            sb.AppendLine("  </Principals>");
            sb.AppendLine("  <Settings>");
            sb.AppendLine("    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>");
            sb.AppendLine("    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>");
            sb.AppendLine("    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>");
            sb.AppendLine("    <AllowHardTerminate>true</AllowHardTerminate>");
            sb.AppendLine("    <StartWhenAvailable>false</StartWhenAvailable>");
            sb.AppendLine("    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>");
            sb.AppendLine("    <AllowStartOnDemand>true</AllowStartOnDemand>");
            sb.AppendLine("    <Enabled>true</Enabled>");
            sb.AppendLine("    <Hidden>false</Hidden>");
            sb.AppendLine("    <RunOnlyIfIdle>false</RunOnlyIfIdle>");
            sb.AppendLine("    <DisallowStartOnRemoteAppSession>false</DisallowStartOnRemoteAppSession>");
            sb.AppendLine("    <UseUnifiedSchedulingEngine>true</UseUnifiedSchedulingEngine>");
            sb.AppendLine("    <WakeToRun>false</WakeToRun>");
            sb.AppendLine("    <ExecutionTimeLimit>PT72H</ExecutionTimeLimit>");
            sb.AppendLine("    <Priority>7</Priority>");
            sb.AppendLine("  </Settings>");
            sb.AppendLine("  <Actions Context=\"Author\">");
            sb.AppendLine("    <Exec>");
            sb.AppendLine(string.Format("      <Command>\"{0}\"</Command>", escExe));
            sb.AppendLine(string.Format("      <Arguments>{0}</Arguments>", escArgs));
            sb.AppendLine("    </Exec>");
            sb.AppendLine("  </Actions>");
            sb.AppendLine("</Task>");
            return sb.ToString();
        }

        private static bool CreateTaskViaXml(string taskName, string exePath, string arguments, bool isShutdownEvent, out bool accessDenied, out string errorMsg)
        {
            accessDenied = false;
            errorMsg = "";
            string tempXml = Path.Combine(Path.GetTempPath(), "ClearCore_Task_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                File.WriteAllText(tempXml, BuildTaskXml(exePath, arguments, isShutdownEvent), Encoding.Unicode);

                int code;
                string stdout;
                string stderr;
                string args = string.Format("/create /tn \"{0}\" /xml \"{1}\" /f", taskName, tempXml);
                bool started = RunSchtasks(args, out code, out stdout, out stderr);
                if (!started || code != 0)
                {
                    accessDenied = IsAccessDeniedText(stdout, stderr);
                    errorMsg = string.Format("schtasks /create {0} failed (code={1}): {2}",
                        taskName, code, string.IsNullOrEmpty(stderr) ? stdout : stderr);
                    BackupEngine.Log(errorMsg);
                    return false;
                }

                bool exists, qDenied;
                string rawXml;
                QueryTaskState(taskName, out exists, out qDenied, out rawXml);
                if (!exists)
                {
                    errorMsg = string.Format("Задача {0} не обнаружена после регистрации.", taskName);
                    BackupEngine.Log(errorMsg);
                    return false;
                }

                BackupEngine.Log(string.Format("Зарегистрирована/обновлена задача планировщика: {0} ({1})", taskName, arguments));
                return true;
            }
            catch (Exception ex)
            {
                errorMsg = string.Format("Ошибка создания задачи {0}: {1}", taskName, ex.Message);
                BackupEngine.Log(errorMsg);
                return false;
            }
            finally
            {
                try
                {
                    if (File.Exists(tempXml)) File.Delete(tempXml);
                }
                catch (Exception tex)
                {
                    BackupEngine.Log("Не удалось удалить временный XML задачи " + tempXml + ": " + tex.Message);
                }
            }
        }

        private static bool DeleteTask(string taskName, out bool deletedOrAbsent, out bool accessDenied, out string errorMsg)
        {
            deletedOrAbsent = false;
            accessDenied = false;
            errorMsg = "";

            bool exists, qDenied;
            string rawXml;
            QueryTaskState(taskName, out exists, out qDenied, out rawXml);
            if (!exists && !qDenied)
            {
                deletedOrAbsent = true;
                return false; // Не существовала
            }

            int code;
            string stdout;
            string stderr;
            string args = string.Format("/delete /tn \"{0}\" /f", taskName);
            bool started = RunSchtasks(args, out code, out stdout, out stderr);
            if (started && code == 0)
            {
                bool stillExists, postDenied;
                string postXml;
                QueryTaskState(taskName, out stillExists, out postDenied, out postXml);
                if (!stillExists && !postDenied)
                {
                    deletedOrAbsent = true;
                    BackupEngine.Log("Удалена задача планировщика: " + taskName);
                    return true;
                }
            }

            if (IsTaskNotFoundText(stdout, stderr))
            {
                deletedOrAbsent = true;
                return false;
            }

            accessDenied = qDenied || IsAccessDeniedText(stdout, stderr);
            errorMsg = string.Format("schtasks /delete {0} failed (code={1}): {2}",
                taskName, code, string.IsNullOrEmpty(stderr) ? stdout : stderr);
            BackupEngine.Log(errorMsg);
            return false;
        }

        private static bool SetHkcuStartupRun(string exePath, out string errorMsg)
        {
            errorMsg = "";
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true)
                                 ?? Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunSubKeyPath))
                {
                    if (key == null)
                    {
                        errorMsg = @"Не удалось открыть HKCU\" + RunSubKeyPath;
                        BackupEngine.Log(errorMsg);
                        return false;
                    }
                    key.SetValue(ActiveStartupTask, string.Format("\"{0}\" --startup", exePath), Microsoft.Win32.RegistryValueKind.String);
                    BackupEngine.Log(@"Зарегистрирован автозапуск в реестре HKCU\...\Run: " + ActiveStartupTask);
                    return true;
                }
            }
            catch (Exception ex)
            {
                errorMsg = "Ошибка записи в HKCU Run: " + ex.Message;
                BackupEngine.Log(errorMsg);
                return false;
            }
        }

        private static void CleanRunRegistryEntries(List<string> cleanedItems, List<string> errors, ref bool accessDenied)
        {
            var hkcuEntries = FindRunEntriesInRoot(Microsoft.Win32.Registry.CurrentUser);
            if (hkcuEntries.Count > 0)
            {
                try
                {
                    using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true))
                    {
                        if (key != null)
                        {
                            foreach (var valName in hkcuEntries)
                            {
                                key.DeleteValue(valName, false);
                                string label = @"HKCU\Run\" + valName;
                                cleanedItems.Add(label);
                                BackupEngine.Log("Удалён ключ автозапуска: " + label);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    string err = "Ошибка удаления ключа из HKCU Run: " + ex.Message;
                    errors.Add(err);
                    BackupEngine.Log(err);
                }
            }

            var hklmEntries = FindRunEntriesInRoot(Microsoft.Win32.Registry.LocalMachine);
            if (hklmEntries.Count > 0)
            {
                try
                {
                    using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(RunSubKeyPath, true))
                    {
                        if (key != null)
                        {
                            foreach (var valName in hklmEntries)
                            {
                                key.DeleteValue(valName, false);
                                string label = @"HKLM\Run\" + valName;
                                cleanedItems.Add(label);
                                BackupEngine.Log("Удалён ключ автозапуска: " + label);
                            }
                        }
                    }
                }
                catch (UnauthorizedAccessException ex)
                {
                    accessDenied = true;
                    string err = "Нет прав для удаления ключа из HKLM Run: " + ex.Message;
                    errors.Add(err);
                    BackupEngine.Log(err);
                }
                catch (SecurityException ex)
                {
                    accessDenied = true;
                    string err = "Нет прав безопасности для удаления ключа из HKLM Run: " + ex.Message;
                    errors.Add(err);
                    BackupEngine.Log(err);
                }
                catch (Exception ex)
                {
                    string err = "Ошибка удаления ключа из HKLM Run: " + ex.Message;
                    errors.Add(err);
                    BackupEngine.Log(err);
                }
            }
        }

        public static TaskSyncResult UpdateTasks(AppConfig cfg)
        {
            var result = new TaskSyncResult();
            if (cfg == null)
            {
                result.Success = false;
                result.Errors.Add("AppConfig is null");
                return result;
            }

            string exePath = GetCurrentExePath();
            var initialState = InspectSystemState();
            bool anyDenied = false;

            // 1. Всегда очищаем устаревшие задачи Savero_* и Backuper_*
            foreach (var legacy in LegacyStartupTasks)
            {
                bool absent, denied;
                string err;
                if (DeleteTask(legacy, out absent, out denied, out err))
                    result.CleanedLegacyItems.Add(legacy);
                else if (!absent)
                {
                    if (denied) anyDenied = true;
                    if (!string.IsNullOrEmpty(err)) result.Errors.Add(err);
                }
            }
            foreach (var legacy in LegacyShutdownTasks)
            {
                bool absent, denied;
                string err;
                if (DeleteTask(legacy, out absent, out denied, out err))
                    result.CleanedLegacyItems.Add(legacy);
                else if (!absent)
                {
                    if (denied) anyDenied = true;
                    if (!string.IsNullOrEmpty(err)) result.Errors.Add(err);
                }
            }

            // 2. Синхронизация автобэкапа при входе в Windows
            if (cfg.autoOnStartup)
            {
                if (!initialState.ClearCoreStartupExists || initialState.StartupTaskNeedsUpdate)
                {
                    bool cDenied;
                    string cErr;
                    if (CreateTaskViaXml(ActiveStartupTask, exePath, "--startup", false, out cDenied, out cErr))
                    {
                        CleanRunRegistryEntries(result.CleanedLegacyItems, result.Errors, ref anyDenied);
                    }
                    else if (cDenied)
                    {
                        string runErr;
                        if (SetHkcuStartupRun(exePath, out runErr))
                        {
                            BackupEngine.Log("Использован резервный автозапуск HKCU Run из-за ограничения прав Планировщика задач.");
                        }
                        else
                        {
                            anyDenied = true;
                            if (!string.IsNullOrEmpty(cErr)) result.Errors.Add(cErr);
                            if (!string.IsNullOrEmpty(runErr)) result.Errors.Add(runErr);
                        }
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(cErr)) result.Errors.Add(cErr);
                    }
                }
            }
            else
            {
                bool absent, denied;
                string err;
                DeleteTask(ActiveStartupTask, out absent, out denied, out err);
                if (!absent)
                {
                    if (denied) anyDenied = true;
                    if (!string.IsNullOrEmpty(err)) result.Errors.Add(err);
                }
                CleanRunRegistryEntries(result.CleanedLegacyItems, result.Errors, ref anyDenied);
            }

            // 3. Синхронизация автобэкапа перед выключением ПК
            if (cfg.autoOnShutdown)
            {
                if (!initialState.ClearCoreShutdownExists || initialState.ShutdownTaskNeedsUpdate)
                {
                    bool cDenied;
                    string cErr;
                    if (!CreateTaskViaXml(ActiveShutdownTask, exePath, "--shutdown", true, out cDenied, out cErr))
                    {
                        if (cDenied) anyDenied = true;
                        if (!string.IsNullOrEmpty(cErr)) result.Errors.Add(cErr);
                    }
                }
            }
            else
            {
                bool absent, denied;
                string err;
                DeleteTask(ActiveShutdownTask, out absent, out denied, out err);
                if (!absent)
                {
                    if (denied) anyDenied = true;
                    if (!string.IsNullOrEmpty(err)) result.Errors.Add(err);
                }
            }

            var finalState = InspectSystemState();
            result.AccessDenied = anyDenied;
            result.EffectiveStartupEnabled = finalState.HasAnyStartupTrigger;
            result.EffectiveShutdownEnabled = finalState.HasAnyShutdownTrigger;
            result.Success = (result.Errors.Count == 0 &&
                              result.EffectiveStartupEnabled == cfg.autoOnStartup &&
                              result.EffectiveShutdownEnabled == cfg.autoOnShutdown);
            return result;
        }

        public static TaskSyncResult UpdateTasksElevated(AppConfig cfg)
        {
            var result = new TaskSyncResult();
            if (cfg == null)
            {
                result.Success = false;
                result.Errors.Add("AppConfig is null");
                return result;
            }

            string exePath = GetCurrentExePath();
            var tempFiles = new List<string>();
            string tempCmd = Path.Combine(Path.GetTempPath(), "ClearCore_Tasks_" + Guid.NewGuid().ToString("N") + ".cmd");
            tempFiles.Add(tempCmd);

            try
            {
                var cmdSb = new StringBuilder();
                cmdSb.AppendLine("@echo off");

                foreach (var legacy in LegacyStartupTasks)
                    cmdSb.AppendLine(string.Format("schtasks.exe /delete /tn \"{0}\" /f >nul 2>&1", legacy));
                foreach (var legacy in LegacyShutdownTasks)
                    cmdSb.AppendLine(string.Format("schtasks.exe /delete /tn \"{0}\" /f >nul 2>&1", legacy));

                if (cfg.autoOnStartup)
                {
                    string startupXml = Path.Combine(Path.GetTempPath(), "ClearCore_Startup_" + Guid.NewGuid().ToString("N") + ".xml");
                    tempFiles.Add(startupXml);
                    File.WriteAllText(startupXml, BuildTaskXml(exePath, "--startup", false), Encoding.Unicode);
                    cmdSb.AppendLine(string.Format("schtasks.exe /create /tn \"{0}\" /xml \"{1}\" /f", ActiveStartupTask, startupXml));
                }
                else
                {
                    cmdSb.AppendLine(string.Format("schtasks.exe /delete /tn \"{0}\" /f >nul 2>&1", ActiveStartupTask));
                    foreach (var valName in TrackedRunValueNames)
                        cmdSb.AppendLine(string.Format("reg.exe delete \"HKLM\\{0}\" /v \"{1}\" /f >nul 2>&1", RunSubKeyPath, valName));
                }

                if (cfg.autoOnShutdown)
                {
                    string shutdownXml = Path.Combine(Path.GetTempPath(), "ClearCore_Shutdown_" + Guid.NewGuid().ToString("N") + ".xml");
                    tempFiles.Add(shutdownXml);
                    File.WriteAllText(shutdownXml, BuildTaskXml(exePath, "--shutdown", true), Encoding.Unicode);
                    cmdSb.AppendLine(string.Format("schtasks.exe /create /tn \"{0}\" /xml \"{1}\" /f", ActiveShutdownTask, shutdownXml));
                }
                else
                {
                    cmdSb.AppendLine(string.Format("schtasks.exe /delete /tn \"{0}\" /f >nul 2>&1", ActiveShutdownTask));
                }

                File.WriteAllText(tempCmd, cmdSb.ToString(), Encoding.Default);

                var psi = new ProcessStartInfo("cmd.exe", string.Format("/c \"{0}\"", tempCmd))
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc != null)
                    {
                        if (!proc.WaitForExit(30000))
                        {
                            result.Errors.Add("Elevated task update timed out.");
                            BackupEngine.Log("Превышено время ожидания elevated-синхронизации задач.");
                        }
                        else if (proc.ExitCode != 0)
                        {
                            result.Errors.Add("Elevated task command exited with code " + proc.ExitCode);
                            BackupEngine.Log("Elevated-синхронизация задач завершилась с кодом: " + proc.ExitCode);
                        }
                    }
                }

                bool dummyDenied = false;
                CleanRunRegistryEntries(result.CleanedLegacyItems, result.Errors, ref dummyDenied);
            }
            catch (System.ComponentModel.Win32Exception wex)
            {
                if (wex.NativeErrorCode == 1223)
                {
                    result.AccessDenied = true;
                    result.Errors.Add(I18n.CurrentLanguage == "en"
                        ? "Administrator elevation was cancelled by the user (UAC)."
                        : "Запрос прав администратора (UAC) отменён пользователем.");
                    BackupEngine.Log("Пользователь отменил запрос UAC для синхронизации задач.");
                }
                else
                {
                    result.Errors.Add(wex.Message);
                    BackupEngine.Log("Win32Exception при elevated-синхронизации задач: " + wex.Message);
                }
            }
            catch (Exception ex)
            {
                result.Errors.Add(ex.Message);
                BackupEngine.Log("Исключение при elevated-синхронизации задач: " + ex.Message);
            }
            finally
            {
                foreach (var tmp in tempFiles)
                {
                    try
                    {
                        if (File.Exists(tmp)) File.Delete(tmp);
                    }
                    catch (Exception tex)
                    {
                        BackupEngine.Log("Не удалось удалить временный файл elevated-скрипта " + tmp + ": " + tex.Message);
                    }
                }
            }

            var finalState = InspectSystemState();
            result.EffectiveStartupEnabled = finalState.HasAnyStartupTrigger;
            result.EffectiveShutdownEnabled = finalState.HasAnyShutdownTrigger;
            result.Success = (result.Errors.Count == 0 &&
                              result.EffectiveStartupEnabled == cfg.autoOnStartup &&
                              result.EffectiveShutdownEnabled == cfg.autoOnShutdown);
            return result;
        }
    }

    // ==========================================
    // APP ENTRY POINT
    // ==========================================
    public class App
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try
            {
                var lowerArgs = (args ?? new string[0])
                    .Where(x => !string.IsNullOrEmpty(x))
                    .Select(x => x.Trim().ToLowerInvariant())
                    .ToList();

                bool isForceManual = lowerArgs.Any(x => x == "--now" || x == "--force-backup");
                bool isShutdownTrigger = lowerArgs.Any(x => x == "--shutdown" || x == "--backup-on-shutdown");
                bool isStartupTrigger = lowerArgs.Any(x =>
                    x == "--startup" || x == "--logon" || x == "--backup-on-start" ||
                    x == "--silent" || x == "--auto" || x == "-s");

                if (isForceManual)
                {
                    var cfg = BackupEngine.LoadConfig();
                    BackupEngine.Log("Запуск принудительного консольного бэкапа (" + string.Join(" ", args) + ").");
                    BackupEngine.SyncScannerConfig(cfg);
                    BackupEngine.PerformBackup(cfg);
                    return;
                }

                if (isShutdownTrigger)
                {
                    var cfg = BackupEngine.LoadConfig();
                    if (cfg == null || !cfg.autoOnShutdown)
                    {
                        BackupEngine.Log("Автобэкап при выключении отменён (аргументы: " + string.Join(" ", args) + "): опция autoOnShutdown=false в config.json.");
                        if (cfg != null) ScheduleManager.UpdateTasks(cfg);
                        return;
                    }

                    BackupEngine.Log("Запуск автобэкапа перед выключением ПК по задаче планировщика (" + string.Join(" ", args) + ").");
                    using (new ShutdownBlocker(IntPtr.Zero, I18n.T("ShutdownBlockReason")))
                    {
                        BackupEngine.SyncScannerConfig(cfg);
                        BackupEngine.PerformBackup(cfg);
                    }
                    return;
                }

                if (isStartupTrigger)
                {
                    var cfg = BackupEngine.LoadConfig();
                    if (cfg == null || !cfg.autoOnStartup)
                    {
                        BackupEngine.Log("Автобэкап при входе в Windows отменён (аргументы: " + string.Join(" ", args) + "): опция autoOnStartup=false в config.json. Выполняется очистка задач.");
                        if (cfg != null) ScheduleManager.UpdateTasks(cfg);
                        return;
                    }

                    BackupEngine.Log("Запуск автобэкапа при входе в Windows (" + string.Join(" ", args) + ").");
                    ScheduleManager.UpdateTasks(cfg);
                    BackupEngine.SyncScannerConfig(cfg);
                    BackupEngine.PerformBackup(cfg);
                    return;
                }

                var app = new System.Windows.Application();
                var window = new MainWindow();
                app.Run(window);
            }
            catch (Exception ex)
            {
                BackupEngine.Log("CRITICAL MAIN ERROR: " + ex.ToString());
            }
        }
    }
}
