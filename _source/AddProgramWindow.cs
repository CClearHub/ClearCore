using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using Cursors = System.Windows.Input.Cursors;
using DragDropEffects = System.Windows.DragDropEffects;
using DragEventArgs = System.Windows.DragEventArgs;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using MessageBox = System.Windows.MessageBox;
using OpenFileDialog = System.Windows.Forms.OpenFileDialog;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;

namespace ClearCoreApp
{
    public class AddProgramWindow : Window
    {
        private AppConfig _config;
        private WindowHelper.ThemePalette _pal;
        private TextBox _nameBox;
        private ComboBox _typeCombo;
        private TextBox _pathsBox;
        private TextBox _registryBox;
        private TextBox _descBox;
        private TextBlock _statusTb;
        private Border _statusCard;

        public AddProgramWindow(AppConfig cfg)
        {
            _config = cfg ?? new AppConfig();
            _pal = WindowHelper.ApplyWindowTheme(this, _config);

            Title = I18n.CurrentLanguage == "en" ? "Add Item • Auto-Detect & Custom" : "Добавить элемент • Автопоиск и свой путь";
            Width = 710;
            Height = 730;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif");
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            AllowDrop = true;

            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Content
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Bottom Bar

            // Scrollable Content
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(24, 6, 24, 12)
            };
            var formStack = new StackPanel();

            // Big Interactive DropZone
            var dropZone = new Border
            {
                Background = _pal.AccentSoftBrush,
                BorderBrush = _pal.AccentBorderBrush,
                BorderThickness = new Thickness(1.8),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(20, 18, 20, 18),
                Margin = new Thickness(0, 0, 0, 14),
                AllowDrop = true,
                Cursor = Cursors.Hand
            };
            var dropStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var dropIcon = new TextBlock
            {
                Text = "⚡",
                FontSize = 26,
                Foreground = _pal.AccentLightBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            };
            dropStack.Children.Add(dropIcon);

            var dropLabel = new TextBlock
            {
                Text = I18n.CurrentLanguage == "en" ? "Drag & Drop shortcut (.lnk) or .exe here" : "Перетащите ярлык программы (.lnk) или .exe файл сюда",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = _pal.TextBrush,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            dropStack.Children.Add(dropLabel);

            var btnSelectFile = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "📁 Select file (.lnk / .exe)..." : "📁 Выбрать ярлык (.lnk) или .exe файл...",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.AccentOnTextBrush,
                Background = _pal.AccentBrush,
                Padding = new Thickness(22, 10, 22, 10),
                Margin = new Thickness(0, 12, 0, 0),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var btnSelectTemplate = new ControlTemplate(typeof(Button));
            var bFact = new FrameworkElementFactory(typeof(Border));
            bFact.SetValue(Border.CornerRadiusProperty, new CornerRadius(20));
            bFact.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bFact.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cpFact = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFact.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFact.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bFact.AppendChild(cpFact);
            btnSelectTemplate.VisualTree = bFact;
            btnSelectFile.Template = btnSelectTemplate;
            dropStack.Children.Add(btnSelectFile);

            dropZone.Child = dropStack;
            formStack.Children.Add(dropZone);

            // Status Card
            _statusCard = new Border
            {
                Background = _pal.AccentSoftBrush,
                BorderBrush = _pal.AccentBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 14),
                Visibility = Visibility.Collapsed
            };
            _statusTb = new TextBlock
            {
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = _pal.AccentLightBrush,
                TextWrapping = TextWrapping.Wrap
            };
            _statusCard.Child = _statusTb;
            formStack.Children.Add(_statusCard);

            // Form inputs
            formStack.Children.Add(CreateFormLabel(I18n.CurrentLanguage == "en" ? "Name (program or game):" : "Название программы или игры:", _pal));
            _nameBox = CreateDarkTextBox(_pal);
            formStack.Children.Add(_nameBox);

            formStack.Children.Add(CreateFormLabel(I18n.CurrentLanguage == "en" ? "Category:" : "Тип элемента:", _pal));
            _typeCombo = new ComboBox
            {
                FontSize = 13.5,
                Margin = new Thickness(0, 0, 0, 10),
                Padding = new Thickness(8, 6, 8, 6),
                Background = _pal.ControlBgBrush,
                Foreground = _pal.TextBrush
            };
            _typeCombo.Items.Add(I18n.CurrentLanguage == "en" ? "💻 App (Program)" : "💻 Программа (App)");
            _typeCombo.Items.Add(I18n.CurrentLanguage == "en" ? "🎮 Game" : "🎮 Игра (Game)");
            _typeCombo.SelectedIndex = 0;
            formStack.Children.Add(_typeCombo);

            formStack.Children.Add(CreateFormLabel(I18n.CurrentLanguage == "en" ? "Description (optional):" : "Описание (необязательно):", _pal));
            _descBox = CreateDarkTextBox(_pal);
            formStack.Children.Add(_descBox);

            var pathsHeaderDock = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var lblPaths = CreateFormLabel(I18n.CurrentLanguage == "en" ? "📁 Save / data folders (one path per line):" : "📁 Пути к сохранениям или папкам данных (каждый путь с новой строки):", _pal);
            pathsHeaderDock.Children.Add(lblPaths);
            formStack.Children.Add(pathsHeaderDock);

            _pathsBox = CreateDarkTextBox(_pal);
            _pathsBox.Height = 90;
            _pathsBox.TextWrapping = TextWrapping.Wrap;
            _pathsBox.AcceptsReturn = true;
            _pathsBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            formStack.Children.Add(_pathsBox);

            // Buttons: Add folder, Add file
            var pathBtns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 10) };
            var btnAddFolder = CreateSecondaryButton(I18n.CurrentLanguage == "en" ? "📁 Select folder..." : "📁 Выбрать папку...", _pal);
            btnAddFolder.Click += (s, e) =>
            {
                using (var fbd = new FolderBrowserDialog())
                {
                    if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string current = _pathsBox.Text.Trim();
                        _pathsBox.Text = string.IsNullOrEmpty(current) ? fbd.SelectedPath : current + Environment.NewLine + fbd.SelectedPath;
                    }
                }
            };
            pathBtns.Children.Add(btnAddFolder);

            var btnAddFile = CreateSecondaryButton(I18n.CurrentLanguage == "en" ? "📄 Select file..." : "📄 Выбрать файл...", _pal);
            btnAddFile.Margin = new Thickness(8, 0, 0, 0);
            btnAddFile.Click += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = I18n.CurrentLanguage == "en" ? "All files (*.*)|*.*" : "Все файлы (*.*)|*.*";
                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string current = _pathsBox.Text.Trim();
                        _pathsBox.Text = string.IsNullOrEmpty(current) ? ofd.FileName : current + Environment.NewLine + ofd.FileName;
                    }
                }
            };
            pathBtns.Children.Add(btnAddFile);
            formStack.Children.Add(pathBtns);

            formStack.Children.Add(CreateFormLabel(I18n.CurrentLanguage == "en" ? "🔑 Registry keys (optional, e.g. HKEY_CURRENT_USER\\Software\\...):" : "🔑 Ветки реестра (необязательно, например HKEY_CURRENT_USER\\Software\\...):", _pal));
            _registryBox = CreateDarkTextBox(_pal);
            _registryBox.Height = 65;
            _registryBox.TextWrapping = TextWrapping.Wrap;
            _registryBox.AcceptsReturn = true;
            _registryBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            formStack.Children.Add(_registryBox);

            scroll.Content = formStack;
            Grid.SetRow(scroll, 0);
            rootGrid.Children.Add(scroll);

            // Bottom Bar
            var bottomBar = new Border
            {
                Padding = new Thickness(24, 14, 24, 16),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 18, 18),
                Background = _pal.SidebarBgBrush,
                BorderBrush = _pal.BorderBrush
            };
            var bDock = new DockPanel();

            var btnAdd = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "💾 Add to Backup List" : "💾 Добавить в бэкап",
                Width = 250,
                Height = 44,
                Cursor = Cursors.Hand,
                IsDefault = true,
                Background = _pal.AccentBrush,
                Foreground = _pal.AccentOnTextBrush,
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif"),
                FontWeight = FontWeights.SemiBold,
                FontSize = 14.5
            };
            var addTemplate = new ControlTemplate(typeof(Button));
            var addBorderFactory = new FrameworkElementFactory(typeof(Border));
            addBorderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(22));
            addBorderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            var addCp = new FrameworkElementFactory(typeof(ContentPresenter));
            addCp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            addCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            addBorderFactory.AppendChild(addCp);
            addTemplate.VisualTree = addBorderFactory;
            btnAdd.Template = addTemplate;

            btnAdd.Click += (s, e) => SaveProgramAndClose();
            DockPanel.SetDock(btnAdd, Dock.Right);
            bDock.Children.Add(btnAdd);

            var btnCancel = new Button
            {
                Content = I18n.CurrentLanguage == "en" ? "Cancel" : "Отмена",
                Width = 115,
                Height = 44,
                Cursor = Cursors.Hand,
                IsCancel = true,
                BorderThickness = new Thickness(1),
                FocusVisualStyle = null,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Background = _pal.ControlBgBrush,
                Foreground = _pal.TextBrush,
                BorderBrush = _pal.BorderBrush,
                Margin = new Thickness(0, 0, 12, 0)
            };
            var cancelTemplate = new ControlTemplate(typeof(Button));
            var cancelBorderFactory = new FrameworkElementFactory(typeof(Border));
            cancelBorderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(22));
            cancelBorderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            cancelBorderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            cancelBorderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            var cancelCp = new FrameworkElementFactory(typeof(ContentPresenter));
            cancelCp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cancelCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cancelBorderFactory.AppendChild(cancelCp);
            cancelTemplate.VisualTree = cancelBorderFactory;
            btnCancel.Template = cancelTemplate;
            DockPanel.SetDock(btnCancel, Dock.Right);
            bDock.Children.Add(btnCancel);
            bottomBar.Child = bDock;
            Grid.SetRow(bottomBar, 1);
            rootGrid.Children.Add(bottomBar);

            WindowHelper.WrapAsGlassModal(
                this,
                rootGrid,
                I18n.CurrentLanguage == "en" ? "Add Program, Game, or Custom Path" : "Добавить программу, игру или свой путь",
                I18n.CurrentLanguage == "en"
                    ? "Drag & drop a shortcut (.lnk) or .exe for auto-detection, or specify any folder, file, or registry key manually below"
                    : "Перетащите ярлык (.lnk) или .exe для автопоиска — либо просто заполните нужные пути и ветки реестра вручную ниже",
                _pal);

            // Detection logic
            Action<string> runDetect = (filePath) =>
            {
                try
                {
                    var res = BackupEngine.DetectProgramData(filePath);
                    if (res != null)
                    {
                        if (!string.IsNullOrEmpty(res.SuggestedName)) _nameBox.Text = res.SuggestedName;
                        if (res.SuggestedType == "Game") _typeCombo.SelectedIndex = 1;
                        else _typeCombo.SelectedIndex = 0;
                        if (!string.IsNullOrEmpty(res.SuggestedDescription)) _descBox.Text = res.SuggestedDescription;
                        if (res.Paths != null && res.Paths.Count > 0)
                        {
                            _pathsBox.Text = string.Join(Environment.NewLine, res.Paths);
                        }
                        if (res.RegistryKeys != null && res.RegistryKeys.Count > 0)
                        {
                            _registryBox.Text = string.Join(Environment.NewLine, res.RegistryKeys);
                        }

                        _statusTb.Text = res.StatusMessage;
                        _statusCard.Visibility = Visibility.Visible;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show((I18n.CurrentLanguage == "en" ? "Auto-detect error: " : "Ошибка автопоиска: ") + ex.Message, I18n.CurrentLanguage == "en" ? "Error" : "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };

            btnSelectFile.Click += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = I18n.CurrentLanguage == "en" ? "Shortcuts & apps (*.lnk;*.exe)|*.lnk;*.exe|All files (*.*)|*.*" : "Ярлыки и программы (*.lnk;*.exe)|*.lnk;*.exe|Все файлы (*.*)|*.*";
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    if (Directory.Exists(desktop)) ofd.InitialDirectory = desktop;
                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        runDetect(ofd.FileName);
                    }
                }
            };

            dropZone.MouseLeftButtonDown += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Filter = I18n.CurrentLanguage == "en" ? "Shortcuts & apps (*.lnk;*.exe)|*.lnk;*.exe|All files (*.*)|*.*" : "Ярлыки и программы (*.lnk;*.exe)|*.lnk;*.exe|Все файлы (*.*)|*.*";
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    if (Directory.Exists(desktop)) ofd.InitialDirectory = desktop;
                    if (ofd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        runDetect(ofd.FileName);
                    }
                }
            };

            Action<DragEventArgs> handleDrop = (e) =>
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

            dropZone.Drop += (s, e) => handleDrop(e);
            dropZone.DragOver += (s, e) =>
            {
                e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };

            this.Drop += (s, e) => handleDrop(e);
            this.DragOver += (s, e) =>
            {
                e.Effects = e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
        }

        private void SaveProgramAndClose()
        {
            string name = _nameBox.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show(I18n.CurrentLanguage == "en" ? "Please enter a name!" : "Пожалуйста, укажите название!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var paths = _pathsBox.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => !string.IsNullOrEmpty(p))
                .ToList();

            var regKeys = _registryBox.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(r => r.Trim())
                .Where(r => !string.IsNullOrEmpty(r))
                .ToList();

            if (paths.Count == 0 && regKeys.Count == 0)
            {
                MessageBox.Show(I18n.CurrentLanguage == "en" ? "Please specify at least one data path or registry key!" : "Укажите хотя бы один путь к сохранениям/конфигам или ветку реестра!", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var item = new BackupItem
            {
                id = BackupEngine.SanitizeFileName(name).ToLower().Replace(' ', '_'),
                name = name,
                type = _typeCombo.SelectedIndex == 1 ? "Game" : "App",
                description = _descBox.Text.Trim(),
                paths = paths,
                registryKeys = regKeys,
                enabled = true,
                lastBackup = I18n.CurrentLanguage == "en" ? "Pending backup" : "Ожидает бэкапа",
                lastSize = 0
            };

            var existing = _config.items.FirstOrDefault(x => x.name.Equals(item.name, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                var res = MessageBox.Show(
                    I18n.CurrentLanguage == "en" ? "Program already exists in backup list. Overwrite?" : "Программа с таким именем уже есть в списке бэкапа. Перезаписать?",
                    I18n.CurrentLanguage == "en" ? "Confirmation" : "Подтверждение",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (res != MessageBoxResult.Yes) return;
                _config.items.Remove(existing);
            }

            _config.items.Add(item);
            BackupEngine.SaveConfig(_config);
            DialogResult = true;
            Close();
        }

        private static TextBlock CreateFormLabel(string text, WindowHelper.ThemePalette pal)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = pal.TextBrush,
                Margin = new Thickness(0, 4, 0, 4)
            };
        }

        private static TextBox CreateDarkTextBox(WindowHelper.ThemePalette pal)
        {
            return new TextBox
            {
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                FontSize = 13.5,
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 10)
            };
        }

        private static Button CreateSecondaryButton(string text, WindowHelper.ThemePalette pal)
        {
            var btn = new Button
            {
                Content = text,
                FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, sans-serif"),
                FontSize = 13.0,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(18, 9, 18, 9),
                Background = pal.ControlBgBrush,
                Foreground = pal.TextBrush,
                BorderBrush = pal.BorderBrush,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            var t = new ControlTemplate(typeof(Button));
            var b = new FrameworkElementFactory(typeof(Border));
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(18));
            b.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            b.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            b.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            b.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            b.AppendChild(cp);
            t.VisualTree = b;
            btn.Template = t;
            return btn;
        }
    }
}
