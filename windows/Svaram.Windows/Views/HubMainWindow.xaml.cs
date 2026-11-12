using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Svaram.Windows.Models;
using Svaram.Windows.Services;
using Svaram.Windows.Views.Controls;

namespace Svaram.Windows.Views;

public partial class HubMainWindow : Window
{
    private readonly AppState _appState;
    private readonly Rectangle[] _studioBarElements = new Rectangle[14];

    private static readonly SolidColorBrush ActiveNavBg = new(Color.FromRgb(0xC2, 0xE7, 0xFF));
    private static readonly SolidColorBrush ActiveNavFg = new(Color.FromRgb(0x00, 0x1D, 0x35));
    private static readonly SolidColorBrush InactiveNavBg = Brushes.Transparent;
    private static readonly SolidColorBrush InactiveNavFg = new(Color.FromRgb(0x57, 0x5C, 0x61));

    public HubMainWindow() : this(AppState.Shared)
    {
    }

    public HubMainWindow(AppState appState)
    {
        _appState = appState;
        InitializeComponent();

        InitializeStudioWaveform();
        RebuildDefaultStylePills();
        RebuildModelCatalog();
        RebuildHotkeyPills();
        UpdateSidebarUsage();

        _appState.PropertyChanged += (_, e) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (e.PropertyName == nameof(AppState.History) || e.PropertyName == nameof(AppState.FilteredHistory))
                {
                    RebuildHistorySections();
                    UpdateLatestPreview();
                    UpdateSidebarUsage();
                }
                else if (e.PropertyName == nameof(AppState.TodayUsage))
                {
                    UpdateSidebarUsage();
                }
                else if (e.PropertyName == nameof(AppState.PillState))
                {
                    UpdateRecordingState();
                }
                else if (e.PropertyName == nameof(AppState.IsApiKeySaved))
                {
                    UpdateApiKeyBoxes();
                }
                else if (e.PropertyName == nameof(AppState.SelectedMode))
                {
                    RebuildDefaultStylePills();
                }
                else if (e.PropertyName == nameof(AppState.SelectedHotkey))
                {
                    ActiveShortcutLabel.Text = $"Shortcut: {_appState.SelectedHotkey.DisplayName()}";
                    RebuildHotkeyPills();
                }
            });
        };

        _appState.DictionaryTerms.CollectionChanged += (_, _) =>
        {
            Dispatcher.Invoke(RebuildDictionaryTermsList);
        };

        _appState.AudioService.OnWaveformLevelsUpdated += levels =>
        {
            Dispatcher.Invoke(() => UpdateStudioWaveform(levels));
        };

        Loaded += (_, _) =>
        {
            SwitchTab(HubTab.History);
            RebuildHistorySections();
            RebuildDictionaryTermsList();
            UpdateApiKeyBoxes();
            UpdateSettingsControls();
            UpdateRecordingState();
            UpdateSidebarUsage();
        };
    }

    private void SidebarUsageCard_Click(object sender, MouseButtonEventArgs e)
    {
        SwitchTab(HubTab.Settings);
    }

    private void UpdateSidebarUsage()
    {
        var usage = _appState.TodayUsage;
        SidebarCostHero.Text = usage.FormattedCost;
        SidebarDurationText.Text = usage.FormattedDuration;
        SidebarWordsText.Text = $"{usage.FormattedWords} words";
        SidebarWpmText.Text = usage.FormattedWPM;
    }

    // MARK: - Navigation Tabs
    private void NavTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tagStr && Enum.TryParse<HubTab>(tagStr, out var tab))
        {
            SwitchTab(tab);
        }
    }

    private void SwitchTab(HubTab tab)
    {
        _appState.SelectedTab = tab;

        // Reset all navigation button styles
        SetNavBtnStyle(NavHistoryBtn, tab == HubTab.History);
        SetNavBtnStyle(NavRecordBtn, tab == HubTab.Record);
        SetNavBtnStyle(NavDictionaryBtn, tab == HubTab.Dictionaries);
        SetNavBtnStyle(NavSettingsBtn, tab == HubTab.Settings);
        SetNavBtnStyle(NavHowBtn, tab == HubTab.HowItWorks);

        // Show strictly the selected panel and collapse all others
        HistoryTabPanel.Visibility = (tab == HubTab.History) ? Visibility.Visible : Visibility.Collapsed;
        RecordTabPanel.Visibility = (tab == HubTab.Record) ? Visibility.Visible : Visibility.Collapsed;
        DictionariesTabPanel.Visibility = (tab == HubTab.Dictionaries) ? Visibility.Visible : Visibility.Collapsed;
        SettingsTabPanel.Visibility = (tab == HubTab.Settings) ? Visibility.Visible : Visibility.Collapsed;
        HowTabPanel.Visibility = (tab == HubTab.HowItWorks) ? Visibility.Visible : Visibility.Collapsed;

        if (tab == HubTab.History) RebuildHistorySections();
        if (tab == HubTab.Record) UpdateLatestPreview();
        if (tab == HubTab.Dictionaries) RebuildDictionaryTermsList();
    }

    private static void SetNavBtnStyle(Button btn, bool isActive)
    {
        btn.Background = isActive ? ActiveNavBg : InactiveNavBg;
        btn.Foreground = isActive ? ActiveNavFg : InactiveNavFg;
        btn.FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Medium;
    }

    // MARK: - 1. History Tab Logic
    private void RebuildHistorySections()
    {
        HistoryCardsStack.Children.Clear();
        var records = _appState.FilteredHistory.ToList();

        if (records.Count == 0)
        {
            EmptyHistoryBox.Visibility = Visibility.Visible;
            EmptyHistorySubtext.Text = $"Hold {_appState.SelectedHotkey.DisplayName()} anywhere on your PC to record your voice and paste structured text.";
            return;
        }

        EmptyHistoryBox.Visibility = Visibility.Collapsed;

        string currentHeader = "";
        foreach (var record in records)
        {
            string header = record.DaySectionHeader;
            if (header != currentHeader)
            {
                currentHeader = header;
                var sectionTitle = new TextBlock
                {
                    Text = currentHeader,
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x74, 0x77, 0x75)),
                    Margin = new Thickness(0, 14, 0, 10)
                };
                HistoryCardsStack.Children.Add(sectionTitle);
            }

            var card = new EloquentHistoryCardControl { Record = record };
            HistoryCardsStack.Children.Add(card);
        }
    }

    private void HistorySearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string query = HistorySearchBox.Text;
        SearchPlaceholderText.Visibility = string.IsNullOrEmpty(query) ? Visibility.Visible : Visibility.Collapsed;
        ClearSearchBtn.Visibility = string.IsNullOrEmpty(query) ? Visibility.Collapsed : Visibility.Visible;
        _appState.HistorySearchQuery = query;
    }

    private void ClearSearchBtn_Click(object sender, RoutedEventArgs e)
    {
        HistorySearchBox.Text = "";
    }

    // MARK: - 2. Record & Structure Tab Logic
    private void InitializeStudioWaveform()
    {
        StudioWaveformStack.Children.Clear();
        var barBrush = new LinearGradientBrush(
            Color.FromRgb(0x42, 0x85, 0xF4),
            Color.FromRgb(0x0B, 0x57, 0xD0),
            new Point(0, 0),
            new Point(0, 1));

        for (int i = 0; i < 14; i++)
        {
            var rect = new Rectangle
            {
                Width = 4,
                Height = 6,
                RadiusX = 2,
                RadiusY = 2,
                Margin = new Thickness(2, 0, 2, 0),
                Fill = barBrush,
                VerticalAlignment = VerticalAlignment.Center
            };
            _studioBarElements[i] = rect;
            StudioWaveformStack.Children.Add(rect);
        }
    }

    private void UpdateStudioWaveform(float[] levels)
    {
        if (!_appState.AudioService.IsRecording) return;
        int count = Math.Min(levels.Length, _studioBarElements.Length);
        for (int i = 0; i < count; i++)
        {
            _studioBarElements[i].Height = Math.Clamp(levels[i] * 32.0, 4.0, 34.0);
        }
    }

    private void UpdateRecordingState()
    {
        bool isRec = _appState.AudioService.IsRecording;
        RecordingHeaderActions.Visibility = isRec ? Visibility.Visible : Visibility.Collapsed;
        StudioWaveformStack.Visibility = isRec ? Visibility.Visible : Visibility.Collapsed;
        StudioRecordingActions.Visibility = isRec ? Visibility.Visible : Visibility.Collapsed;
        StudioIdlePrompt.Visibility = isRec ? Visibility.Collapsed : Visibility.Visible;
        StudioIdleSubprompt.Visibility = isRec ? Visibility.Collapsed : Visibility.Visible;

        if (CentralMicButton.Template?.FindName("InnerMicCircle", CentralMicButton) is Ellipse innerCircle)
        {
            innerCircle.Fill = isRec ? new SolidColorBrush(Color.FromRgb(0xEA, 0x43, 0x35)) : new SolidColorBrush(Color.FromRgb(0x0B, 0x57, 0xD0));
        }
        if (CentralMicButton.Template?.FindName("MicIconText", CentralMicButton) is TextBlock micIcon)
        {
            micIcon.Text = isRec ? "⏹" : "🎙";
        }
    }

    private void CentralMicButton_Click(object sender, RoutedEventArgs e)
    {
        if (_appState.AudioService.IsRecording)
        {
            _appState.FinishVoiceSession();
        }
        else
        {
            _appState.StartVoiceSession(locked: true);
        }
    }

    private void HeaderDoneSpeaking_Click(object sender, RoutedEventArgs e) => _appState.FinishVoiceSession();
    private void HeaderCancel_Click(object sender, RoutedEventArgs e) => _appState.CancelVoiceSession();

    private void RebuildDefaultStylePills()
    {
        DefaultStylePillsPanel.Children.Clear();
        var modes = new[]
        {
            OutputMode.SmartContextual,
            OutputMode.Direct,
            OutputMode.StructuredPrompt,
            OutputMode.Polish,
            OutputMode.KeyPoints,
            OutputMode.Formal,
            OutputMode.Short,
            OutputMode.Long
        };

        foreach (var mode in modes)
        {
            bool isSelected = (_appState.SelectedMode == mode);
            var btn = new Button
            {
                Content = mode.ShortLabel(),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Padding = new Thickness(16, 7, 16, 7),
                Margin = new Thickness(0, 0, 8, 8),
                Cursor = Cursors.Hand,
                Background = isSelected ? new SolidColorBrush(Color.FromRgb(0x12, 0x12, 0x12)) : Brushes.White,
                Foreground = isSelected ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F)),
                BorderThickness = new Thickness(1),
                BorderBrush = isSelected ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(0xC4, 0xC7, 0xC5))
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(16));
            borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Button.Background)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(Button.BorderBrush)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(Button.BorderThickness)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });

            var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentPresenter);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.Click += (_, _) =>
            {
                _appState.SelectedMode = mode;
                DefaultStyleSummaryText.Text = mode.Summary();
                QuickStructureLabel.Text = $"Structure as {mode.ShortLabel()}";
            };

            DefaultStylePillsPanel.Children.Add(btn);
        }

        DefaultStyleSummaryText.Text = _appState.SelectedMode.Summary();
        QuickStructureLabel.Text = $"Structure as {_appState.SelectedMode.ShortLabel()}";
    }

    private async void QuickStructureBtn_Click(object sender, RoutedEventArgs e)
    {
        _appState.QuickComposeText = QuickComposeInput.Text;
        await _appState.CreateCardFromQuickTextAsync();
        QuickComposeInput.Text = "";
    }

    private void UpdateLatestPreview()
    {
        LatestDictationPreviewContainer.Children.Clear();
        var latest = _appState.History.FirstOrDefault();
        if (latest != null)
        {
            var header = new TextBlock
            {
                Text = "Latest Dictation",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F)),
                Margin = new Thickness(0, 0, 0, 10)
            };
            LatestDictationPreviewContainer.Children.Add(header);
            LatestDictationPreviewContainer.Children.Add(new EloquentHistoryCardControl { Record = latest });
        }
    }

    // MARK: - 3. Dictionaries Tab Logic
    private void RebuildDictionaryTermsList()
    {
        DictionaryTermsStack.Children.Clear();
        var terms = _appState.DictionaryTerms.ToList();

        for (int i = 0; i < terms.Count; i++)
        {
            string term = terms[i];
            var row = new Grid { Margin = new Thickness(20, 12, 20, 12) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var termText = new TextBlock
            {
                Text = term,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F)),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(termText, 0);
            row.Children.Add(termText);

            var deleteBtn = new Button
            {
                Content = "🗑",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(0x74, 0x77, 0x75)),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Padding = new Thickness(6, 2, 6, 2)
            };
            deleteBtn.Click += (_, _) => _appState.RemoveDictionaryWord(term);
            Grid.SetColumn(deleteBtn, 1);
            row.Children.Add(deleteBtn);

            DictionaryTermsStack.Children.Add(row);

            if (i < terms.Count - 1)
            {
                DictionaryTermsStack.Children.Add(new Separator { Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xF2, 0xF5)), Margin = new Thickness(20, 0, 20, 0) });
            }
        }
    }

    private void AddWordBtn_Click(object sender, RoutedEventArgs e)
    {
        string word = NewWordTextBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(word))
        {
            _appState.AddDictionaryWord(word);
            NewWordTextBox.Text = "";
            NewWordPlaceholder.Visibility = Visibility.Visible;
        }
    }

    private void NewWordTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        NewWordPlaceholder.Visibility = string.IsNullOrEmpty(NewWordTextBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        if (e.Key == Key.Enter)
        {
            AddWordBtn_Click(sender, e);
        }
    }

    // MARK: - 4. Settings Tab Logic
    private void UpdateApiKeyBoxes()
    {
        bool isSaved = _appState.IsApiKeySaved;
        ApiKeyLockedBox.Visibility = isSaved ? Visibility.Visible : Visibility.Collapsed;
        ApiKeyInputBox.Visibility = isSaved ? Visibility.Collapsed : Visibility.Visible;
        ApiKeyWarningDot.Visibility = isSaved ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateSettingsControls()
    {
        AutoPasteCheck.IsChecked = _appState.AutoPasteIntoActiveApp;
        RestoreClipboardCheck.IsChecked = _appState.RestoreClipboardAfterPaste;
        FloatingPillCheck.IsChecked = _appState.ShowFloatingPill;
        CustomModelCheckBox.IsChecked = _appState.UseCustomModelId;
        CustomModelPanel.Visibility = _appState.UseCustomModelId ? Visibility.Visible : Visibility.Collapsed;
        CustomModelInput.Text = _appState.CustomModelId;
    }

    private void OpenAIStudioLink_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://aistudio.google.com/app/apikey") { UseShellExecute = true });
        }
        catch { }
    }

    private void ReplaceApiKey_Click(object sender, RoutedEventArgs e)
    {
        _appState.ReplaceApiKey();
        ApiKeyPasswordBox.Password = "";
        ApiKeyStatusText.Text = "";
    }

    private void PasteApiKey_Click(object sender, RoutedEventArgs e)
    {
        if (Clipboard.ContainsText())
        {
            ApiKeyPasswordBox.Password = Clipboard.GetText().Trim();
        }
    }

    private async void SaveApiKeyBtn_Click(object sender, RoutedEventArgs e)
    {
        string key = ApiKeyPasswordBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            ApiKeyStatusText.Text = "Please enter an API Key.";
            ApiKeyStatusText.Foreground = Brushes.Red;
            return;
        }

        SaveApiKeyBtn.IsEnabled = false;
        ApiKeyStatusText.Text = "Verifying with Google Gemini API...";
        ApiKeyStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x0B, 0x57, 0xD0));

        try
        {
            _appState.ApiKey = key;
            int count = await _appState.VerifyAndSaveApiKeyAsync();
            ApiKeyStatusText.Text = $"Verified! Connected to Gemini API ({count} models available).";
            ApiKeyStatusText.Foreground = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
        }
        catch (Exception ex)
        {
            ApiKeyStatusText.Text = ex.Message;
            ApiKeyStatusText.Foreground = Brushes.Red;
            _appState.ReplaceApiKey();
        }
        finally
        {
            SaveApiKeyBtn.IsEnabled = true;
        }
    }

    private void RebuildModelCatalog()
    {
        BuiltInModelsPanel.Children.Clear();
        foreach (var model in GeminiModelInfo.BuiltInModels)
        {
            bool isSelected = (!_appState.UseCustomModelId && _appState.SelectedModelId == model.ModelId);

            var border = new Border
            {
                Background = isSelected ? new SolidColorBrush(Color.FromRgb(0xED, 0xF2, 0xFA)) : new SolidColorBrush(Color.FromArgb(160, 243, 245, 249)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var radioIcon = new TextBlock
            {
                Text = isSelected ? "◉" : "○",
                FontSize = 16,
                Foreground = isSelected ? new SolidColorBrush(Color.FromRgb(0x0B, 0x57, 0xD0)) : new SolidColorBrush(Color.FromRgb(0x74, 0x77, 0x75)),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(radioIcon, 0);
            grid.Children.Add(radioIcon);

            var stack = new StackPanel();
            var titleStack = new StackPanel { Orientation = Orientation.Horizontal };
            titleStack.Children.Add(new TextBlock { Text = model.DisplayName, FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F)) });
            titleStack.Children.Add(new TextBlock { Text = $" ({model.ModelId})", FontFamily = new FontFamily("Consolas"), FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x74, 0x77, 0x75)), Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });

            var badgeBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xC2, 0xE7, 0xFF)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 1, 6, 1),
                VerticalAlignment = VerticalAlignment.Center
            };
            badgeBorder.Child = new TextBlock { Text = model.Badge, FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x00, 0x1D, 0x35)) };
            titleStack.Children.Add(badgeBorder);

            stack.Children.Add(titleStack);
            stack.Children.Add(new TextBlock { Text = model.Subtitle, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x74, 0x77, 0x75)), Margin = new Thickness(0, 2, 0, 0) });

            Grid.SetColumn(stack, 1);
            grid.Children.Add(stack);
            border.Child = grid;

            border.MouseLeftButtonDown += (_, _) =>
            {
                _appState.SelectedModelId = model.ModelId;
                RebuildModelCatalog();
            };

            BuiltInModelsPanel.Children.Add(border);
        }
    }

    private void CustomModelCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_appState == null || CustomModelCheckBox == null || CustomModelPanel == null) return;
        _appState.UseCustomModelId = CustomModelCheckBox.IsChecked ?? false;
        CustomModelPanel.Visibility = _appState.UseCustomModelId ? Visibility.Visible : Visibility.Collapsed;
        RebuildModelCatalog();
    }

    private void CustomModelInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_appState == null || CustomModelInput == null) return;
        _appState.CustomModelId = CustomModelInput.Text.Trim();
    }

    private void RebuildHotkeyPills()
    {
        HotkeyPillsPanel.Children.Clear();
        var options = new[] { HotkeyOption.RightAlt, HotkeyOption.LeftAlt, HotkeyOption.RightCtrl, HotkeyOption.CtrlSpace };

        foreach (var opt in options)
        {
            bool isSelected = (_appState.SelectedHotkey == opt);
            var btn = new Button
            {
                Content = opt.DisplayName(),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Padding = new Thickness(14, 7, 14, 7),
                Margin = new Thickness(0, 0, 8, 8),
                Cursor = Cursors.Hand,
                Background = isSelected ? new SolidColorBrush(Color.FromRgb(0x12, 0x12, 0x12)) : Brushes.White,
                Foreground = isSelected ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x1F, 0x1F, 0x1F)),
                BorderThickness = new Thickness(1),
                BorderBrush = isSelected ? Brushes.Transparent : new SolidColorBrush(Color.FromRgb(0xC4, 0xC7, 0xC5))
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(16));
            borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Button.Background)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding(nameof(Button.BorderBrush)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            borderFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding(nameof(Button.BorderThickness)) { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });

            var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentPresenter);

            template.VisualTree = borderFactory;
            btn.Template = template;

            btn.Click += (_, _) => _appState.SelectedHotkey = opt;

            HotkeyPillsPanel.Children.Add(btn);
        }
    }

    private void AutoPasteCheck_Changed(object sender, RoutedEventArgs e) =>
        _appState.AutoPasteIntoActiveApp = AutoPasteCheck.IsChecked ?? true;

    private void RestoreClipboardCheck_Changed(object sender, RoutedEventArgs e) =>
        _appState.RestoreClipboardAfterPaste = RestoreClipboardCheck.IsChecked ?? true;

    private void FloatingPillCheck_Changed(object sender, RoutedEventArgs e) =>
        _appState.ShowFloatingPill = FloatingPillCheck.IsChecked ?? true;
}
