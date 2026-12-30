using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using modterm;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Windows.UI;

namespace modtermTE
{
    public sealed partial class ModtermTeWindow
    {
        private readonly UserConfigurationStore _configurationStore = new();
        private UserAppConfiguration _configuration = null!;
        private ComboBox? _terminalFontCombo;
        private ComboBox? _titleFontCombo;
        private NumberBox? _terminalFontSizeBox;
        private NumberBox? _titleFontSizeBox;
        private ComboBox? _shellCombo;
        private ComboBox? _cursorCombo;
        private NumberBox? _blurAmountBox;
        private Slider? _opacitySlider;
        private TextBlock? _opacityValueText;
        private ComboBox? _backdropCombo;
        private StackPanel? _palettePanel;
        private ComboBox? _themeCombo;
        private TextBlock? _themeHeader = null!;
        private CheckBox? _animationEnabledCheckBox;
        private CheckBox? _animationAlwaysOnCheckBox;
        private Border? _animationWaitTimeRow;
        private Border? _animationEffectRow;
        private ComboBox? _animationEffectCombo;
        private TextBlock? _waterHeader;
        private Border? _waterDisplacementRow;
        private Border? _waterColorSpeedRow;
        private TextBlock? _wordRainHeader;
        private Border? _wordRainAmountRow;
        private Border? _wordRainSpeedRow;
        private TextBlock? _artifactHeader;
        private Border? _artifactGlitchSpeedRow;
        private TextBlock? _flareHeader;
        private Border? _flareDriftSpeedRow;
        private Border? _flareGlowRow;
        private bool _settingsUiReady;
        private const double DisabledAnimationOpacity = 0.4;

        private static readonly AnimationEffectOption[] AnimationEffectOptions =
        {
            new(AnimationEffect.Water, "Water"),
            new(AnimationEffect.WordRain, "Word Rain"),
            new(AnimationEffect.ArtifactII, "Artifact ]["),
            new(AnimationEffect.AnamorphicFlare, "Anamorphic Flare"),
        };
        private bool _showConfigLoadFailureDialog;
        private string _configLoadFailureMessage = string.Empty;

        private void InitializeSettings()
        {
            bool configFileExisted = File.Exists(_configurationStore.UserAppConfigPath);
            try
            {
                _configuration = _configurationStore.LoadConfig();
            }
            catch
            {
                _configuration = _configurationStore.CreateDefault();
                bool saved = false;
                try
                {
                    _configurationStore.Save(_configuration);
                    saved = true;
                }
                catch
                {
                }

                if (configFileExisted)
                {
                    _showConfigLoadFailureDialog = true;
                    _configLoadFailureMessage = saved
                        ? "Your configuration failed to load. Default settings have been applied and saved."
                        : "Your configuration failed to load. Default settings have been applied; save when ready to write a new file.";
                    RootGrid.Loaded += RootGrid_LoadedShowConfigFailure;
                }
            }

            BuildSettingsUi();
        }

        private async void RootGrid_LoadedShowConfigFailure(object sender, RoutedEventArgs e)
        {
            RootGrid.Loaded -= RootGrid_LoadedShowConfigFailure;
            if (!_showConfigLoadFailureDialog)
            {
                return;
            }

            _showConfigLoadFailureDialog = false;
            await ShowSimpleDialogAsync("Configuration Load Failed", _configLoadFailureMessage);
        }

        private void BuildSettingsUi()
        {
            _settingsUiReady = false;
            SettingsPanel.Children.Clear();

            SettingsPanel.Children.Add(CreateSectionHeader("Terminal"));
            SettingsPanel.Children.Add(CreateSettingRow("Terminal Font", CreateTerminalFontCombo()));
            SettingsPanel.Children.Add(CreateSettingRow("Terminal Font Size", CreateTerminalFontSizeBox()));
            SettingsPanel.Children.Add(CreateSettingRow("Title Font", CreateTitleFontCombo()));
            SettingsPanel.Children.Add(CreateSettingRow("Title Font Size", CreateTitleFontSizeBox()));
            SettingsPanel.Children.Add(CreateSettingRow("Shell", CreateShellCombo()));
            SettingsPanel.Children.Add(CreateSettingRow("Cursor", CreateCursorCombo()));

            _themeHeader = CreateSectionHeader("Theme");
            SettingsPanel.Children.Add(_themeHeader);
            SettingsPanel.Children.Add(CreateSettingRow("Theme", CreateThemeCombo()));
            var theme = _configuration.ThemeConfiguration;
            SettingsPanel.Children.Add(CreateSettingRow("Output Color",
                CreateColorPickerButton(theme.OutputColor, color => theme.OutputColor = color)));
            SettingsPanel.Children.Add(CreateSettingRow("Blur Color",
                CreateColorPickerButton(theme.OutputBlurColor, color => theme.OutputBlurColor = color)));
            SettingsPanel.Children.Add(CreateSettingRow("Label Color",
                CreateColorPickerButton(theme.LabelColor, color => theme.LabelColor = color)));
            SettingsPanel.Children.Add(CreateSettingRow("Label Blur Color",
                CreateColorPickerButton(theme.LabelBlurColor, color => theme.LabelBlurColor = color)));
            SettingsPanel.Children.Add(CreateSettingRow("Blur Amount", CreateBlurAmountBox(theme.BlurAmount)));
            SettingsPanel.Children.Add(CreateSettingRow("Opacity", CreateOpacitySlider(theme.WindowOpacityPct)));
            SettingsPanel.Children.Add(CreateSettingRow("Window Color",
                CreateColorPickerButton(theme.WindowColor, color => theme.WindowColor = color)));
            SettingsPanel.Children.Add(CreateSettingRow("Backdrop", CreateBackdropCombo(theme.BackdropKind)));

            // Palette Mapping section using modern WinUI Expander for collapsible palette editor
            SettingsPanel.Children.Add(CreateSectionHeader("Palette Mapping"));
            SettingsPanel.Children.Add(CreatePaletteMappingControl(theme));

            AddAnimationSettings();
            UpdateAnimationControlStates();
            _settingsUiReady = true;
        }

        private ComboBox CreateThemeCombo()
        {
            var themeNames = _configurationStore.GetThemeNames().ToList();
            string currentTheme = _configuration.ThemeConfiguration?.Name ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(currentTheme)
                && !themeNames.Any(name => string.Equals(name, currentTheme, StringComparison.OrdinalIgnoreCase)))
            {
                themeNames.Insert(0, currentTheme);
            }

            _themeCombo = new ComboBox
            {
                ItemsSource = themeNames,
                SelectedItem = themeNames.FirstOrDefault(name => string.Equals(name, currentTheme, StringComparison.OrdinalIgnoreCase))
                    ?? currentTheme,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxWidth = 360
            };

            _themeCombo.SelectionChanged += (_, _) =>
            {
                if (!_settingsUiReady || _themeCombo.SelectedItem is not string themeName)
                {
                    return;
                }

                if (string.Equals(themeName, _configuration.ThemeConfiguration?.Name, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                ApplySelectedTheme(themeName);
            };

            return _themeCombo;
        }

        private void ApplySelectedTheme(string themeName)
        {
            try
            {
                _configuration.ThemeConfiguration = _configurationStore.LoadTheme(themeName);
                UpdateThemeHeader();
                BuildSettingsUi();
                NotifyConfigurationChanged();
            }
            catch (Exception ex)
            {
                _ = ShowSimpleDialogAsync("Theme Load Failed", ex.Message);
            }
        }

        private void UpdateThemeHeader()
        {
            string themeName = _configuration?.ThemeConfiguration?.Name ?? "Untitled";
            if (_themeHeader is not null)
            {
                _themeHeader.Text = $"Theme: {themeName}";
            }

            AppWindow.Title = $"Theme: {themeName}";
        }

        private void NotifyConfigurationChanged()
        {
            if (!_settingsUiReady || _liveConfigurationPublisher is null)
            {
                return;
            }

            _liveConfigurationPublisher.SchedulePublish(_configuration);
        }

        private ComboBox CreateTerminalFontCombo()
        {
            _terminalFontCombo = CreateFontCombo(_configuration.TerminalFont, font =>
            {
                _configuration.TerminalFont = font;
                NotifyConfigurationChanged();
            });
            return _terminalFontCombo;
        }

        private ComboBox CreateTitleFontCombo()
        {
            _titleFontCombo = CreateFontCombo(_configuration.LabelFont, font =>
            {
                _configuration.LabelFont = font;
                NotifyConfigurationChanged();
            });
            return _titleFontCombo;
        }

        private NumberBox CreateTerminalFontSizeBox()
        {
            _terminalFontSizeBox = CreateFontSizeBox(
                _configuration.TerminalFontSize > 0f ? _configuration.TerminalFontSize : 12f,
                value => _configuration.TerminalFontSize = value);
            return _terminalFontSizeBox;
        }

        private NumberBox CreateTitleFontSizeBox()
        {
            _titleFontSizeBox = CreateFontSizeBox(
                _configuration.TitleFontSize > 0f ? _configuration.TitleFontSize : 9.3f,
                value => _configuration.TitleFontSize = value);
            return _titleFontSizeBox;
        }

        private NumberBox CreateFontSizeBox(float initialValue, Action<float> apply)
        {
            var box = new NumberBox
            {
                Value = initialValue,
                Minimum = 4,
                Maximum = 72,
                SmallChange = 1,
                LargeChange = 2,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                AcceptsExpression = false,
                Width = 140,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            box.ValueChanged += (_, args) =>
            {
                if (!_settingsUiReady || double.IsNaN(args.NewValue))
                    return;

                apply((float)args.NewValue);
                NotifyConfigurationChanged();
            };
            return box;
        }

        private ComboBox CreateFontCombo(string selectedFont, Action<string> onSelected)
        {
            var fonts = MonospaceFontProvider.GetFontFamilyNames().ToList();
            if (!string.IsNullOrWhiteSpace(selectedFont)
                && !fonts.Any(f => string.Equals(f, selectedFont, StringComparison.OrdinalIgnoreCase)))
            {
                fonts.Insert(0, selectedFont);
            }

            var combo = new ComboBox
            {
                ItemsSource = fonts,
                SelectedItem = fonts.FirstOrDefault(f => string.Equals(f, selectedFont, StringComparison.OrdinalIgnoreCase)) ?? selectedFont,
                PlaceholderText = selectedFont,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxWidth = 360
            };

            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedItem is string fontName)
                {
                    onSelected(fontName);
                }
            };

            return combo;
        }

        private ComboBox CreateShellCombo()
        {
            _shellCombo = new ComboBox
            {
                ItemsSource = _configuration.ShellConfigurations,
                DisplayMemberPath = nameof(Shell.Name),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxWidth = 360
            };

            _shellCombo.SelectedItem = _configuration.ShellConfigurations
                .FirstOrDefault(shell => string.Equals(shell.Name, _configuration.TerminalShell.Name, StringComparison.OrdinalIgnoreCase))
                ?? _configuration.TerminalShell;

            _shellCombo.SelectionChanged += (_, _) =>
            {
                if (_shellCombo.SelectedItem is Shell shell)
                {
                    _configuration.TerminalShell = shell;
                    NotifyConfigurationChanged();
                }
            };

            return _shellCombo;
        }

        private ComboBox CreateCursorCombo()
        {
            var options = new[] { TerminalCursorStyles.Solid, TerminalCursorStyles.Underline };
            string selected = TerminalCursorStyles.Normalize(_configuration.TerminalCursor);

            _cursorCombo = new ComboBox
            {
                ItemsSource = options,
                SelectedItem = selected,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxWidth = 360
            };

            _cursorCombo.SelectionChanged += (_, _) =>
            {
                if (_cursorCombo.SelectedItem is string cursorStyle)
                {
                    _configuration.TerminalCursor = cursorStyle;
                    NotifyConfigurationChanged();
                }
            };

            return _cursorCombo;
        }

        private NumberBox CreateBlurAmountBox(float initialValue)
        {
            _blurAmountBox = new NumberBox
            {
                Value = initialValue,
                SmallChange = 0.5,
                LargeChange = 1,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                AcceptsExpression = false,
                Minimum = 0,
                Maximum = 100,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxWidth = 200
            };

            _blurAmountBox.ValueChanged += (_, args) =>
            {
                if (args.NewValue is double value)
                {
                    _configuration.ThemeConfiguration.BlurAmount = (float)value;
                    NotifyConfigurationChanged();
                }
            };

            return _blurAmountBox;
        }

        private Grid CreateOpacitySlider(int initialValue)
        {
            _opacitySlider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                StepFrequency = 1,
                Value = initialValue,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Width = 240
            };

            _opacityValueText = new TextBlock
            {
                Text = $"{initialValue}%",
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 40,
                Margin = new Thickness(12, 0, 0, 0)
            };

            _opacitySlider.ValueChanged += (_, _) =>
            {
                int value = (int)_opacitySlider.Value;
                _configuration.ThemeConfiguration.WindowOpacityPct = value;
                _opacityValueText.Text = $"{value}%";
                NotifyConfigurationChanged();
            };

            var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Stretch, MaxWidth = 360 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(_opacitySlider, 0);
            Grid.SetColumn(_opacityValueText, 1);
            grid.Children.Add(_opacitySlider);
            grid.Children.Add(_opacityValueText);
            return grid;
        }

        private ComboBox CreateBackdropCombo(BackdropKind initialValue)
        {
            var backdropOptions = new List<BackdropOption>
            {
                new(BackdropKind.Mica, "Mica"),
                new(BackdropKind.Acrylic, "Acrylic"),
                new(BackdropKind.Blurred, "Blurred")
            };

            _backdropCombo = new ComboBox
            {
                ItemsSource = backdropOptions,
                DisplayMemberPath = nameof(BackdropOption.Label),
                SelectedItem = backdropOptions.First(option => option.Kind == initialValue),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxWidth = 360
            };

            _backdropCombo.SelectionChanged += (_, _) =>
            {
                if (_backdropCombo.SelectedItem is BackdropOption option)
                {
                    _configuration.ThemeConfiguration.BackdropKind = option.Kind;
                    NotifyConfigurationChanged();
                }
            };

            return _backdropCombo;
        }

        /// <summary>
        /// Creates the swatch button that opens a color picker flyout. Edits preview live; the flyout's
        /// OK button (or clicking away) keeps the current color and Cancel restores the one that was
        /// showing when the flyout was opened.
        /// </summary>
        private Button CreateColorPickerButton(Color initialColor, Action<Color> onColorChanged)
        {
            var preview = new Border
            {
                Width = 36,
                Height = 28,
                CornerRadius = new CornerRadius(4),
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray) { Opacity = 0.4 },
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(initialColor)
            };

            var picker = new ColorPicker
            {
                Color = initialColor,
                IsAlphaEnabled = true,
                IsColorSpectrumVisible = true,
                IsColorChannelTextInputVisible = true,
                IsColorSliderVisible = true,
                IsHexInputVisible = true
            };

            // Colors are applied while the picker is being edited so the terminal previews them live.
            // This remembers what was showing when the flyout opened so Cancel can put it back; OK, or
            // clicking away to dismiss the flyout, keeps whatever the picker is showing.
            Color colorWhenOpened = initialColor;
            bool isReverting = false;

            void ApplyColor(Color color)
            {
                onColorChanged(color);
                preview.Background = new SolidColorBrush(color);
                NotifyConfigurationChanged();
            }

            picker.ColorChanged += (_, args) =>
            {
                if (!isReverting)
                {
                    ApplyColor(args.NewColor);
                }
            };

            var button = new Button
            {
                Content = preview,
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left
            };

            var flyout = new Flyout();

            var okButton = new Button
            {
                Content = "OK",
                Style = (Style)Application.Current.Resources["AccentButtonStyle"],
                MinWidth = 88
            };
            okButton.Click += (_, _) => flyout.Hide();

            var cancelButton = new Button
            {
                Content = "Cancel",
                MinWidth = 88
            };
            cancelButton.Click += (_, _) =>
            {
                if (picker.Color != colorWhenOpened)
                {
                    // Put the original color back in the picker, the configuration, the swatch and the
                    // live preview. The apply is done directly because a programmatic Color assignment
                    // is not guaranteed to raise ColorChanged.
                    isReverting = true;
                    picker.Color = colorWhenOpened;
                    isReverting = false;
                    ApplyColor(colorWhenOpened);
                }

                flyout.Hide();
            };

            var actionRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            actionRow.Children.Add(okButton);
            actionRow.Children.Add(cancelButton);

            var flyoutContent = new StackPanel();
            flyoutContent.Children.Add(picker);
            flyoutContent.Children.Add(actionRow);
            flyout.Content = flyoutContent;

            flyout.Opening += (_, _) => colorWhenOpened = picker.Color;

            button.Flyout = flyout;
            return button;
        }

        private TextBlock CreateSectionHeader(string text)
        {
            return new TextBlock
            {
                Text = text,
                Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
                Margin = new Thickness(0, 20, 0, 8)
            };
        }

        private Border CreateSettingRow(string label, FrameworkElement control)
        {
            var grid = new Grid
            {
                MinHeight = 48,
                Padding = new Thickness(0, 10, 0, 10),
                ColumnSpacing = 24
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var labelBlock = new TextBlock
            {
                Text = label,
                VerticalAlignment = VerticalAlignment.Center,
                Style = (Style)Application.Current.Resources["BodyTextBlockStyle"]
            };
            Grid.SetColumn(labelBlock, 0);

            control.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);

            grid.Children.Add(labelBlock);
            grid.Children.Add(control);

            return new Border
            {
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray) { Opacity = 0.15 },
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = grid
            };
        }

        private void SaveConfigurationButton_Click(object sender, RoutedEventArgs e)
        {
            _liveConfigurationPublisher?.PublishNow(_configuration);
            _ = ShowSimpleDialogAsync("Configuration Saved", "Your settings were saved to userAppConfig.json and applied to modterm.");
        }

        private async void SaveThemeButton_Click(object sender, RoutedEventArgs e)
        {
            await OverwriteCurrentThemeAsync();
        }

        private async Task OverwriteCurrentThemeAsync()
        {
            if (RootGrid.XamlRoot is null)
            {
                return;
            }

            string themeName = _configuration.ThemeConfiguration.Name;
            if (string.IsNullOrWhiteSpace(themeName))
            {
                return;
            }

            var dialog = new ContentDialog
            {
                Title = "Save Theme",
                Content = $"Overwrite {themeName}?",
                PrimaryButtonText = "Overwrite",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = RootGrid.XamlRoot
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }

            _configurationStore.SaveTheme(_configuration.ThemeConfiguration);
            await ShowSimpleDialogAsync("Theme Saved", $"Theme \"{themeName}\" was saved.");
        }

        private async void SaveAsNewThemeButton_Click(object sender, RoutedEventArgs e)
        {
            await SaveCurrentLookAsNewThemeAsync();
        }

        private async Task SaveCurrentLookAsNewThemeAsync()
        {
            if (RootGrid.XamlRoot is null)
            {
                return;
            }

            var nameBox = new TextBox
            {
                PlaceholderText = "Theme name",
                AcceptsReturn = false
            };

            var dialog = new ContentDialog
            {
                Title = "Make Current Look a New Theme",
                Content = nameBox,
                PrimaryButtonText = "Save",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = RootGrid.XamlRoot
            };

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary)
            {
                return;
            }

            string themeName = nameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(themeName))
            {
                return;
            }

            if (themeName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                await ShowSimpleDialogAsync("Invalid Theme Name", "Theme name contains characters that cannot be used in a file name.");
                return;
            }

            string themeJson = JsonSerializer.Serialize(_configuration.ThemeConfiguration);
            var themeConfig = JsonSerializer.Deserialize<ThemeConfiguration>(themeJson);
            if (themeConfig is null)
            {
                return;
            }

            themeConfig.Name = themeName;
            _configuration.ThemeConfiguration.Name = themeName;
            _configurationStore.SaveTheme(themeConfig);
            UpdateThemeHeader();
            BuildSettingsUi();
            NotifyConfigurationChanged();
            await ShowSimpleDialogAsync("Theme Saved", $"Theme \"{themeName}\" was saved.");
        }

        private async Task ShowSimpleDialogAsync(string title, string content)
        {
            if (RootGrid.XamlRoot is null)
            {
                return;
            }

            var dialog = new ContentDialog
            {
                Title = title,
                Content = content,
                CloseButtonText = "OK",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = RootGrid.XamlRoot
            };

            await dialog.ShowAsync();
        }

        private void AddAnimationSettings()
        {
            SettingsPanel.Children.Add(CreateSectionHeader("Animations"));

            _animationEnabledCheckBox = new CheckBox
            {
                Content = "Enable Animation Effects",
                IsChecked = _configuration.IsAnimationEnabled
            };
            _animationEnabledCheckBox.Checked += (_, _) => OnAnimationEnabledChanged(true);
            _animationEnabledCheckBox.Unchecked += (_, _) => OnAnimationEnabledChanged(false);
            SettingsPanel.Children.Add(_animationEnabledCheckBox);

            _animationWaitTimeRow = CreateSettingRow(
                "Wait Time",
                CreateAnimationNumber(_configuration.AnimationWaitSeconds, 1, 3600, 5, 30, "seconds", value =>
                {
                    _configuration.AnimationWaitSeconds = (float)value;
                }));
            SettingsPanel.Children.Add(_animationWaitTimeRow);

            _animationAlwaysOnCheckBox = new CheckBox
            {
                Content = "Leave Animation Enabled",
                IsChecked = _configuration.IsAnimationAlwaysOn,
                Margin = new Thickness(0, 8, 0, 0)
            };
            _animationAlwaysOnCheckBox.Checked += (_, _) => OnAnimationAlwaysOnChanged(true);
            _animationAlwaysOnCheckBox.Unchecked += (_, _) => OnAnimationAlwaysOnChanged(false);
            SettingsPanel.Children.Add(_animationAlwaysOnCheckBox);

            _animationEffectCombo = new ComboBox
            {
                ItemsSource = AnimationEffectOptions,
                DisplayMemberPath = nameof(AnimationEffectOption.Label),
                SelectedItem = AnimationEffectOptions.FirstOrDefault(option => option.Effect == _configuration.AnimationEffect)
                    ?? AnimationEffectOptions[1],
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MaxWidth = 360
            };
            _animationEffectCombo.SelectionChanged += (_, _) =>
            {
                if (!_settingsUiReady || _animationEffectCombo.SelectedItem is not AnimationEffectOption option)
                    return;
                if (_configuration.AnimationEffect == option.Effect)
                    return;

                _configuration.AnimationEffect = option.Effect;
                UpdateAnimationControlStates();
                NotifyConfigurationChanged();
            };
            _animationEffectRow = CreateSettingRow("Animation effect", _animationEffectCombo);
            SettingsPanel.Children.Add(_animationEffectRow);

            _waterHeader = CreateSubsectionHeader("Water");
            SettingsPanel.Children.Add(_waterHeader);
            _waterDisplacementRow = CreateSettingRow(
                "Max Displacement",
                CreateAnimationNumber(_configuration.WaterMaxDisplacement, 0, 200, 2, 10, "px", value =>
                {
                    _configuration.WaterMaxDisplacement = (float)value;
                }));
            SettingsPanel.Children.Add(_waterDisplacementRow);
            _waterColorSpeedRow = CreateSettingRow(
                "Color Speed",
                CreateAnimationNumber(_configuration.WaterColorSpeed, 0.2, 60, 0.5, 2, "seconds per color", value =>
                {
                    _configuration.WaterColorSpeed = (float)value;
                }));
            SettingsPanel.Children.Add(_waterColorSpeedRow);

            _wordRainHeader = CreateSubsectionHeader("Word Rain");
            SettingsPanel.Children.Add(_wordRainHeader);
            _wordRainAmountRow = CreateSettingRow(
                "Rain Amount",
                CreateAnimationNumber(_configuration.WordRainAmount, 1, 20, 1, 3, "words at a time", value =>
                {
                    _configuration.WordRainAmount = (int)Math.Round(value);
                }));
            SettingsPanel.Children.Add(_wordRainAmountRow);
            _wordRainSpeedRow = CreateSettingRow(
                "Speed",
                CreateAnimationNumber(_configuration.WordRainSpeed, 20, 1000, 10, 50, "px per second", value =>
                {
                    _configuration.WordRainSpeed = (float)value;
                }));
            SettingsPanel.Children.Add(_wordRainSpeedRow);

            _artifactHeader = CreateSubsectionHeader("Artifact ][");
            SettingsPanel.Children.Add(_artifactHeader);
            _artifactGlitchSpeedRow = CreateSettingRow(
                "Glitch Speed",
                CreateAnimationNumber(_configuration.ArtifactGlitchSpeed, 0, 40, 1, 4, "px per second", value =>
                {
                    _configuration.ArtifactGlitchSpeed = (float)value;
                }));
            SettingsPanel.Children.Add(_artifactGlitchSpeedRow);

            _flareHeader = CreateSubsectionHeader("Anamorphic Flare");
            SettingsPanel.Children.Add(_flareHeader);
            _flareDriftSpeedRow = CreateSettingRow(
                "Drift Speed",
                CreateAnimationNumber(_configuration.FlareDriftSpeed, 0, 120, 1, 10, "px per second", value =>
                {
                    _configuration.FlareDriftSpeed = (float)value;
                }));
            SettingsPanel.Children.Add(_flareDriftSpeedRow);
            _flareGlowRow = CreateSettingRow(
                "Glow",
                CreateAnimationNumber(_configuration.FlareGlow, 0, 100, 1, 10, "%", value =>
                {
                    _configuration.FlareGlow = (float)value;
                }));
            SettingsPanel.Children.Add(_flareGlowRow);
        }

        private void OnAnimationEnabledChanged(bool enabled)
        {
            if (!_settingsUiReady)
                return;

            _configuration.IsAnimationEnabled = enabled;
            UpdateAnimationControlStates();
            NotifyConfigurationChanged();
        }

        private void OnAnimationAlwaysOnChanged(bool alwaysOn)
        {
            if (!_settingsUiReady)
                return;

            _configuration.IsAnimationAlwaysOn = alwaysOn;
            UpdateAnimationControlStates();
            NotifyConfigurationChanged();
        }

        private void UpdateAnimationControlStates()
        {
            if (_configuration is null)
                return;

            bool enabled = _configuration.IsAnimationEnabled;
            bool water = enabled && _configuration.AnimationEffect == AnimationEffect.Water;
            bool wordRain = enabled && _configuration.AnimationEffect == AnimationEffect.WordRain;
            bool artifact = enabled && _configuration.AnimationEffect == AnimationEffect.ArtifactII;
            bool flare = enabled && _configuration.AnimationEffect == AnimationEffect.AnamorphicFlare;
            SetRowEnabled(_animationWaitTimeRow, enabled && !_configuration.IsAnimationAlwaysOn);
            if (_animationAlwaysOnCheckBox is not null)
                _animationAlwaysOnCheckBox.IsEnabled = enabled;
            SetRowEnabled(_animationEffectRow, enabled);
            if (_waterHeader is not null)
                _waterHeader.Opacity = water ? 1.0 : DisabledAnimationOpacity;
            SetRowEnabled(_waterDisplacementRow, water);
            SetRowEnabled(_waterColorSpeedRow, water);
            if (_wordRainHeader is not null)
                _wordRainHeader.Opacity = wordRain ? 1.0 : DisabledAnimationOpacity;
            SetRowEnabled(_wordRainAmountRow, wordRain);
            SetRowEnabled(_wordRainSpeedRow, wordRain);
            if (_artifactHeader is not null)
                _artifactHeader.Opacity = artifact ? 1.0 : DisabledAnimationOpacity;
            SetRowEnabled(_artifactGlitchSpeedRow, artifact);
            if (_flareHeader is not null)
                _flareHeader.Opacity = flare ? 1.0 : DisabledAnimationOpacity;
            SetRowEnabled(_flareDriftSpeedRow, flare);
            SetRowEnabled(_flareGlowRow, flare);
        }

        private static void SetRowEnabled(Border? row, bool enabled)
        {
            if (row is null)
                return;

            row.Opacity = enabled ? 1.0 : DisabledAnimationOpacity;
            if (row.Child is not Grid grid || grid.Children.Count < 2 || grid.Children[1] is not UIElement editor)
                return;

            SetElementEnabled(editor, enabled);
        }

        private static void SetElementEnabled(UIElement element, bool enabled)
        {
            if (element is Control control)
            {
                control.IsEnabled = enabled;
                return;
            }

            if (element is Panel panel)
            {
                foreach (UIElement child in panel.Children)
                    SetElementEnabled(child, enabled);
            }
        }

        private FrameworkElement CreateAnimationNumber(
            double initialValue,
            double minimum,
            double maximum,
            double smallChange,
            double largeChange,
            string units,
            Action<double> apply)
        {
            var box = new NumberBox
            {
                Value = initialValue,
                Minimum = minimum,
                Maximum = maximum,
                SmallChange = smallChange,
                LargeChange = largeChange,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
                AcceptsExpression = false,
                Width = 140
            };
            box.ValueChanged += (_, args) =>
            {
                if (!_settingsUiReady || double.IsNaN(args.NewValue))
                    return;

                apply(args.NewValue);
                NotifyConfigurationChanged();
            };

            var unitsText = new TextBlock
            {
                Text = units,
                VerticalAlignment = VerticalAlignment.Center,
                Opacity = 0.7,
                Margin = new Thickness(8, 0, 0, 0)
            };
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            panel.Children.Add(box);
            panel.Children.Add(unitsText);
            return panel;
        }

        private TextBlock CreateSubsectionHeader(string text)
        {
            return new TextBlock
            {
                Text = text,
                Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
                Margin = new Thickness(0, 16, 0, 4)
            };
        }

        private sealed record AnimationEffectOption(AnimationEffect Effect, string Label);

        private sealed record BackdropOption(BackdropKind Kind, string Label);

        private static Color GetDefaultAnsiColor(string name)
        {
            return name switch
            {
                "Black" => Color.FromArgb(255, 12, 12, 12),
                "Red" => Color.FromArgb(255, 197, 15, 21),
                "Green" => Color.FromArgb(255, 19, 161, 14),
                "Yellow" => Color.FromArgb(255, 193, 156, 0),
                "Blue" => Color.FromArgb(255, 0, 55, 218),
                "Magenta" => Color.FromArgb(255, 136, 23, 152),
                "Cyan" => Color.FromArgb(255, 58, 150, 221),
                "White" => Color.FromArgb(255, 204, 204, 204),
                "BrightBlack" => Color.FromArgb(255, 118, 118, 118),
                "BrightRed" => Color.FromArgb(255, 231, 72, 86),
                "BrightGreen" => Color.FromArgb(255, 22, 198, 12),
                "BrightYellow" => Color.FromArgb(255, 249, 241, 165),
                "BrightBlue" => Color.FromArgb(255, 59, 120, 255),
                "BrightMagenta" => Color.FromArgb(255, 180, 0, 158),
                "BrightCyan" => Color.FromArgb(255, 97, 214, 214),
                "BrightWhite" => Color.FromArgb(255, 242, 242, 242),
                _ => Microsoft.UI.Colors.Gray
            };
        }

        /// <summary>
        /// Creates a modern WinUI Expander containing the Palette Mapping interface.
        /// Left: fixed default ANSI color name + square swatch. Right: color picker (shows current override, updates live).
        /// Updates live and supports serialization of the Dictionary in ThemeConfiguration. Each picker's
        /// OK / Cancel row comes from CreateColorPickerButton.
        /// </summary>
        private FrameworkElement CreatePaletteMappingControl(ThemeConfiguration theme)
        {
            if (theme.Palette is null)
            {
                theme.Palette = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
            }
            // Ensure all 16 keys exist (merges loaded theme values with any missing defaults). This prevents
            // all-black initialization and ensures color pickers start with the correct current value.
            string[] standardNames = {
                "Black", "Red", "Green", "Yellow", "Blue", "Magenta", "Cyan", "White",
                "BrightBlack", "BrightRed", "BrightGreen", "BrightYellow",
                "BrightBlue", "BrightMagenta", "BrightCyan", "BrightWhite"
            };
            foreach (var name in standardNames)
            {
                if (!theme.Palette.ContainsKey(name))
                {
                    theme.Palette[name] = GetDefaultAnsiColor(name);
                }
            }

            _palettePanel = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };

            string[] paletteNames = {
                "Black", "Red", "Green", "Yellow", "Blue", "Magenta", "Cyan", "White",
                "BrightBlack", "BrightRed", "BrightGreen", "BrightYellow",
                "BrightBlue", "BrightMagenta", "BrightCyan", "BrightWhite"
            };
            for (int i = 0; i < paletteNames.Length; i++)
            {
                string name = paletteNames[i];
                _palettePanel.Children.Add(CreatePaletteRow(theme, i, name));
            }

            var expander = new Expander
            {
                Header = "Terminal ANSI Palette Overrides",
                Content = _palettePanel,
                IsExpanded = true,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 4, 0, 16)
            };

            return expander;
        }

        private FrameworkElement CreatePaletteRow(ThemeConfiguration theme, int index, string name)
        {
            var grid = new Grid
            {
                MinHeight = 48,
                Padding = new Thickness(0, 8, 0, 8),
                ColumnSpacing = 16
            };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) }); // Label + swatch area
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });   // Color picker

            // Left side: Name label and color swatch
            var leftPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 12,
                VerticalAlignment = VerticalAlignment.Center
            };

            var nameText = new TextBlock
            {
                Text = name,
                Width = 100,
                VerticalAlignment = VerticalAlignment.Center,
                Style = (Style)Application.Current.Resources["BodyTextBlockStyle"]
            };

            // Fixed default ANSI color swatch (for visual reference); picker on right shows/sets the override
            Color currentColor = theme.Palette!.TryGetValue(name, out Color c) ? c : GetDefaultAnsiColor(name);
            Color defaultAnsiColor = GetDefaultAnsiColor(name);
            var swatch = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(4),
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray) { Opacity = 0.6 },
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(defaultAnsiColor),
                VerticalAlignment = VerticalAlignment.Center
            };

            leftPanel.Children.Add(nameText);
            leftPanel.Children.Add(swatch);
            Grid.SetColumn(leftPanel, 0);

            // Right side: Color picker button (reuses existing helper logic)
            var pickerButton = CreateColorPickerButton(
                currentColor,
                color =>
                {
                    if (theme.Palette is null)
                    {
                        theme.Palette = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
                    }
                    theme.Palette[name] = color;
                    NotifyConfigurationChanged();
                });

            Grid.SetColumn(pickerButton, 1);

            grid.Children.Add(leftPanel);
            grid.Children.Add(pickerButton);

            return new Border
            {
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray) { Opacity = 0.1 },
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = grid
            };
        }
    }
}
