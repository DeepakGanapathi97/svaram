using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Windows.Controls;

namespace Svaram.Windows.Views.Tabs;

public partial class PreferencesTabView : UserControl
{
    private readonly AppState _appState;
    private readonly List<(OutputMode Mode, Border PillBorder, SvaramIconView Icon, TextBlock Title, Ellipse StudioDot)> _modePills = new();
    private readonly List<(HistoryRetentionOption Option, Border PillBorder, TextBlock Label)> _retentionChips = new();
    private bool _syncingSwitches;
    private bool _syncingPromptEditor;
    private bool _needsRefresh = true;

    private Brush? _textPrimaryBrush;
    private Brush? _bgSurfaceBrush;
    private Brush? _subtleBgBrush;
    private Brush? _textSecondaryBrush;
    private Brush? _borderSubtleBrush;
    private Brush? _amberBrush;
    private Brush? _greenBrush;
    private Brush? _errBrush;
    private Brush? _okBgBrush;
    private Brush? _warnBgBrush;
    private Brush? _warnFgBrush;
    private Brush? _warnDotBrush;
    private FontFamily? _fontSans;

    public PreferencesTabView(AppState appState)
    {
        InitializeComponent();
        _appState = appState;
        CacheResources();
        InitializeAllModePills();
        InitializeRetentionChips();

        _appState.PropertyChanged += (_, e) =>
        {
            if (!IsVisible && IsLoaded)
            {
                _needsRefresh = true;
                return;
            }

            switch (e.PropertyName)
            {
                case nameof(AppState.IsApiKeySaved):
                case nameof(AppState.ApiKeyVerificationState):
                    Dispatcher.InvokeAsync(RefreshApiKeyCard);
                    break;

                case nameof(AppState.EditingMode):
                case nameof(AppState.SelectedMode):
                case nameof(AppState.EditingModePresets):
                case nameof(AppState.EditingModeActivePreset):
                case nameof(AppState.ActiveSelectedPresetLabel):
                case nameof(AppState.PromptStructurePreset):
                    Dispatcher.InvokeAsync(RefreshPromptInstructionsCard);
                    break;

                case nameof(AppState.DraftInstructionText):
                    Dispatcher.InvokeAsync(() =>
                    {
                        if (_appState.EditingMode != OutputMode.Direct
                            && PromptInstructionEditor.Text != _appState.DraftInstructionText)
                        {
                            _syncingPromptEditor = true;
                            PromptInstructionEditor.Text = _appState.DraftInstructionText;
                            _syncingPromptEditor = false;
                        }
                        RefreshDraftStatsOnly();
                    });
                    break;

                case nameof(AppState.DraftCharCount):
                case nameof(AppState.DraftWordCount):
                case nameof(AppState.IsEditingModeModified):
                    Dispatcher.InvokeAsync(RefreshDraftStatsOnly);
                    break;

                case nameof(AppState.SelectedCurrency):
                case nameof(AppState.UsdToInrRate):
                case nameof(AppState.TodayUsage):
                case nameof(AppState.TotalUsage):
                case nameof(AppState.ShowDailyStatistics):
                case nameof(AppState.IsFetchingExchangeRate):
                    Dispatcher.InvokeAsync(RefreshUsageCard);
                    break;

                case nameof(AppState.SelectedHotkey):
                case nameof(AppState.AutoPasteIntoActiveApp):
                case nameof(AppState.RestoreClipboardAfterPaste):
                case nameof(AppState.ShowFloatingPill):
                case nameof(AppState.IncludeCursorContext):
                case nameof(AppState.EnableDynamicPersona):
                case nameof(AppState.LaunchAtLogin):
                    Dispatcher.InvokeAsync(RefreshShortcutAndIntegrationCard);
                    break;

                case nameof(AppState.HistoryRetention):
                    Dispatcher.InvokeAsync(RefreshHistoryRetentionCard);
                    break;
            }
        };

        _appState.History.CollectionChanged += (_, _) =>
        {
            if (!IsVisible && IsLoaded)
            {
                _needsRefresh = true;
                return;
            }
            Dispatcher.InvokeAsync(RefreshHistoryRetentionCard);
        };

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _needsRefresh)
            {
                _needsRefresh = false;
                RefreshUi();
            }
        };
        Loaded += (_, _) =>
        {
            _needsRefresh = false;
            RefreshUi();
        };
    }

    private void CacheResources()
    {
        _textPrimaryBrush = (Brush)FindResource("BrushTextPrimary");
        _bgSurfaceBrush = (Brush)FindResource("BrushBgSurface");
        _subtleBgBrush = (Brush)FindResource("BrushBgSurfaceSubtle");
        _textSecondaryBrush = (Brush)FindResource("BrushTextSecondary");
        _borderSubtleBrush = (Brush)FindResource("BrushBorderSubtle");
        _amberBrush = (Brush)FindResource("BrushAccentAmber");
        _greenBrush = (Brush)FindResource("BrushStatusSuccess");
        _errBrush = (Brush)FindResource("BrushStatusError");
        _okBgBrush = (Brush)FindResource("BrushStatusSuccessWash");
        _warnBgBrush = (Brush)FindResource("BrushAccentAmberWash");
        _warnFgBrush = (Brush)FindResource("BrushAccentAmberInk");
        _warnDotBrush = (Brush)FindResource("BrushAccentPrimary");
        _fontSans = (FontFamily)FindResource("FontSans");
    }

    public void BringShortcutSectionIntoView() =>
        Dispatcher.InvokeAsync(() => ShortcutCardBorder.BringIntoView(), DispatcherPriority.Loaded);

    public void BringUsageSectionIntoView() =>
        Dispatcher.InvokeAsync(() => UsageCardBorder.BringIntoView(), DispatcherPriority.Loaded);

    public void RefreshShortcutSectionPublic() =>
        RefreshShortcutAndIntegrationCard();

    public void RefreshUi()
    {
        if (!IsVisible && IsLoaded)
        {
            _needsRefresh = true;
            return;
        }
        RefreshApiKeyCard();
        RefreshPromptInstructionsCard();
        RefreshUsageCard();
        RefreshShortcutAndIntegrationCard();
        RefreshHistoryRetentionCard();
    }

    private void RefreshApiKeyCard()
    {
        SavedKeyRow.Visibility = _appState.IsApiKeySaved ? Visibility.Visible : Visibility.Collapsed;
        UnsavedKeyRow.Visibility = _appState.IsApiKeySaved ? Visibility.Collapsed : Visibility.Visible;

        ApiKeyVerificationState st = _appState.ApiKeyVerificationState;
        VerifySaveKeyButton.IsEnabled = st.Kind != VerificationStateKind.Verifying;
        VerifySaveKeyLabel.Text = st.Kind == VerificationStateKind.Verifying ? "Verifying..." : "Save & Verify";

        if (st.Kind == VerificationStateKind.Idle)
        {
            KeyVerifyStatusRow.Visibility = Visibility.Collapsed;
        }
        else if (st.Kind == VerificationStateKind.Verifying)
        {
            KeyVerifyStatusRow.Visibility = Visibility.Visible;
            KeyVerifyIcon.IconKey = "IconRefresh";
            KeyVerifyIcon.IconBrush = _textSecondaryBrush!;
            KeyVerifyText.Foreground = _textSecondaryBrush!;
            KeyVerifyText.Text = "Verifying API key with Google Gemini API...";
        }
        else if (st.Kind == VerificationStateKind.Valid)
        {
            KeyVerifyStatusRow.Visibility = Visibility.Visible;
            KeyVerifyIcon.IconKey = "IconCheck";
            KeyVerifyIcon.IconBrush = _greenBrush!;
            KeyVerifyText.Foreground = _greenBrush!;
            KeyVerifyText.Text = $"Verified. Connected to Gemini API ({st.ModelCount} models available).";
        }
        else
        {
            KeyVerifyStatusRow.Visibility = Visibility.Visible;
            KeyVerifyIcon.IconKey = "IconAlert";
            KeyVerifyIcon.IconBrush = _errBrush!;
            KeyVerifyText.Foreground = _errBrush!;
            KeyVerifyText.Text = st.ErrorMessage;
        }
    }

    private void RefreshPromptInstructionsCard()
    {
        OutputMode mode = _appState.EditingMode;
        ModeStylePreset? activePreset = _appState.EditingModeActivePreset;
        bool isStudioActive = mode == _appState.SelectedMode;

        ActiveInStudioBadge.Visibility = isStudioActive ? Visibility.Visible : Visibility.Collapsed;
        SetActiveModeButton.Visibility = isStudioActive ? Visibility.Collapsed : Visibility.Visible;

        UpdateAllModePillsSelection();

        EditingModeHeading.Text = mode.Title();
        string badge = activePreset?.Badge ?? "";
        EditingPresetBadge.Visibility = string.IsNullOrEmpty(badge) ? Visibility.Collapsed : Visibility.Visible;
        EditingPresetBadgeText.Text = badge;

        IReadOnlyList<ModeStylePreset> presets = _appState.EditingModePresets;
        PresetPickerButton.Visibility = presets.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        string shortTitle = activePreset?.Title ?? "Preset";
        if (shortTitle.Contains('(')) shortTitle = shortTitle[..shortTitle.IndexOf('(')].Trim();
        PresetPickerLabel.Text = $"Style: {shortTitle}";

        EditingModeSubtitle.Text = !string.IsNullOrWhiteSpace(activePreset?.Subtitle)
            ? activePreset.Subtitle
            : mode.Summary();

        bool isDirect = mode == OutputMode.Direct;
        DirectTelemetryBox.Visibility = isDirect ? Visibility.Visible : Visibility.Collapsed;
        PromptEditorSection.Visibility = isDirect ? Visibility.Collapsed : Visibility.Visible;

        if (!isDirect)
        {
            if (PromptInstructionEditor.Text != _appState.DraftInstructionText)
            {
                _syncingPromptEditor = true;
                PromptInstructionEditor.Text = _appState.DraftInstructionText;
                _syncingPromptEditor = false;
            }
            string shape = activePreset?.PreviewExample ?? "";
            ExpectedShapeBox.Visibility = string.IsNullOrWhiteSpace(shape) ? Visibility.Collapsed : Visibility.Visible;
            ExpectedShapeText.Text = shape;
            RefreshDraftStatsOnly();
        }
    }

    private void RefreshDraftStatsOnly()
    {
        if (_appState.EditingMode == OutputMode.Direct) return;
        string modSuffix = _appState.IsEditingModeModified ? " · Custom" : "";
        PromptStatsLabel.Text = $"{_appState.DraftCharCount} chars · {_appState.DraftWordCount} words{modSuffix}";
    }

    private void InitializeAllModePills()
    {
        AllModesWrapPanel.Children.Clear();
        _modePills.Clear();
        Style flatBtnStyle = (Style)FindResource("SvaramFlatButton");

        foreach (OutputMode mode in OutputModeExtensions.All)
        {
            var btn = new Button
            {
                Style = flatBtnStyle,
                Margin = new Thickness(0, 0, 6, 6)
            };

            var iconView = new SvaramIconView
            {
                IconKey = mode.SvaramIconKey(),
                IconSize = 12.5,
                LineThickness = 1.85,
                Margin = new Thickness(0, 0, 5.5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var titleBlock = new TextBlock
            {
                Text = mode.Title(),
                FontFamily = _fontSans!,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            var studioDot = new Ellipse
            {
                Width = 5,
                Height = 5,
                Margin = new Thickness(5.5, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var stack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(iconView);
            stack.Children.Add(titleBlock);
            stack.Children.Add(studioDot);

            var pillBorder = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 6, 10, 6),
                BorderThickness = new Thickness(1),
                Child = stack
            };
            btn.Content = pillBorder;
            btn.Click += (_, _) => _appState.EditingMode = mode;
            AllModesWrapPanel.Children.Add(btn);
            _modePills.Add((mode, pillBorder, iconView, titleBlock, studioDot));
        }
        UpdateAllModePillsSelection();
    }

    private void UpdateAllModePillsSelection()
    {
        foreach ((OutputMode mode, Border pillBorder, SvaramIconView icon, TextBlock title, Ellipse studioDot) in _modePills)
        {
            bool isEditing = _appState.EditingMode == mode;
            bool isStudio = _appState.SelectedMode == mode;
            icon.IconBrush = isEditing ? _amberBrush! : _textSecondaryBrush!;
            title.FontWeight = isEditing ? FontWeights.SemiBold : FontWeights.Medium;
            title.Foreground = isEditing ? _bgSurfaceBrush : _textPrimaryBrush;
            studioDot.Visibility = isStudio ? Visibility.Visible : Visibility.Collapsed;
            studioDot.Fill = isEditing ? _amberBrush : _greenBrush;
            pillBorder.Background = isEditing ? _textPrimaryBrush : _subtleBgBrush;
            pillBorder.BorderBrush = isEditing ? _textPrimaryBrush : _borderSubtleBrush;
        }
    }

    private void RefreshUsageCard()
    {
        UsageCurrency curr = _appState.SelectedCurrency;
        double rate = _appState.UsdToInrRate;
        UsageSummary today = _appState.TodayUsage;
        UsageSummary total = _appState.TotalUsage;

        string regionPrefix = UsageCurrencyExtensions.IsDeviceInIndia() ? "Auto-Detected: India (en_IN) · " : "";
        CurrencyRateSubtitle.Text = curr == UsageCurrency.Inr
            ? $"{regionPrefix}1 USD ≈ \u20B9{rate.ToString("F2", CultureInfo.InvariantCulture)} INR"
            : "Estimated Gemini 3.5 Flash-Lite telemetry";
        RefreshFxButton.Visibility = curr == UsageCurrency.Inr ? Visibility.Visible : Visibility.Collapsed;
        RefreshFxButton.IsEnabled = !_appState.IsFetchingExchangeRate;
        RefreshFxButton.Opacity = _appState.IsFetchingExchangeRate ? 0.45 : 1.0;

        bool inrSel = curr == UsageCurrency.Inr;
        InrChipBg.Background = inrSel ? _textPrimaryBrush : Brushes.Transparent;
        InrChipText.Foreground = inrSel ? _bgSurfaceBrush : _textSecondaryBrush;
        InrChipText.FontWeight = inrSel ? FontWeights.SemiBold : FontWeights.Medium;
        UsdChipBg.Background = !inrSel ? _textPrimaryBrush : Brushes.Transparent;
        UsdChipText.Foreground = !inrSel ? _bgSurfaceBrush : _textSecondaryBrush;
        UsdChipText.FontWeight = !inrSel ? FontWeights.SemiBold : FontWeights.Medium;

        TodayTileTitle.Text = $"Today ({curr.Code()})";
        TodayCostValue.Text = today.FormattedCost(curr, rate);
        TodaySubValue.Text = $"{today.FormattedDuration} · {today.SessionCount} runs";

        TotalTileTitle.Text = $"All-Time ({curr.Code()})";
        TotalCostValue.Text = total.FormattedCost(curr, rate);
        TotalSubValue.Text = $"{total.FormattedDuration} · {total.SessionCount} sessions";

        PaceValue.Text = total.FormattedWpm;
        PaceWordsSub.Text = total.FormattedWords;

        _syncingSwitches = true;
        SwitchShowDailyStats.IsChecked = _appState.ShowDailyStatistics;
        _syncingSwitches = false;
    }

    private void RefreshShortcutAndIntegrationCard()
    {
        HotkeySelectedLabel.Text = _appState.SelectedHotkey.PillBadge();

        DiagnosticSnapshot diag = _appState.GetDiagnostics();
        MicBadge.Background = diag.MicPermissionGranted ? _okBgBrush : _warnBgBrush;
        MicDot.Fill = diag.MicPermissionGranted ? _greenBrush : _warnDotBrush;
        MicBadgeText.Foreground = diag.MicPermissionGranted ? _greenBrush : _warnFgBrush;
        MicBadgeText.Text = diag.MicPermissionGranted ? "Mic Ready" : "Mic Blocked";

        bool hookOk = diag.HotkeyHookActive && !diag.LastTargetElevated;
        HookBadge.Background = hookOk ? _okBgBrush : _warnBgBrush;
        HookDot.Fill = hookOk ? _greenBrush : _warnDotBrush;
        HookBadgeText.Foreground = hookOk ? _greenBrush : _warnFgBrush;
        HookBadgeText.Text = !diag.HotkeyHookActive
            ? "Hook Inactive"
            : diag.LastTargetElevated
                ? "Elevated Target (UIPI)"
                : "Hook & Paste Ready";
        HookBadge.ToolTip = diag.LastTargetElevated
            ? "Foreground target runs elevated (UIPI). Global hotkey pauses audio; Windows blocks synthesized Ctrl+V into admin windows unless Svaram runs elevated."
            : diag.LastPasteDiagnostic;

        DiagMicSummary.Text = $"Mic: {diag.DefaultMicName}";
        DiagPasteSummary.Text = $"Paste: {diag.LastPasteDiagnostic}";

        _syncingSwitches = true;
        SwitchAutoPaste.IsChecked = _appState.AutoPasteIntoActiveApp;
        SwitchRestoreClipboard.IsChecked = _appState.RestoreClipboardAfterPaste;
        SwitchShowPill.IsChecked = _appState.ShowFloatingPill;
        SwitchIncludeContext.IsChecked = _appState.IncludeCursorContext;
        SwitchDynamicPersona.IsChecked = _appState.EnableDynamicPersona;
        SwitchLaunchAtLogin.IsChecked = _appState.LaunchAtLogin;
        _syncingSwitches = false;
    }

    private void InitializeRetentionChips()
    {
        RetentionChipsPanel.Children.Clear();
        _retentionChips.Clear();
        Style flatBtnStyle = (Style)FindResource("SvaramFlatButton");

        foreach (HistoryRetentionOption option in HistoryRetentionExtensions.All)
        {
            var btn = new Button
            {
                Style = flatBtnStyle,
                Margin = new Thickness(0, 0, 7, 0)
            };
            var label = new TextBlock
            {
                Text = option.DisplayName(),
                FontFamily = _fontSans!,
                FontSize = 11.5
            };
            var border = new Border
            {
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(12, 5.5, 12, 5.5),
                BorderThickness = new Thickness(1),
                Child = label
            };
            btn.Content = border;
            btn.Click += (_, _) => _appState.HistoryRetention = option;
            RetentionChipsPanel.Children.Add(btn);
            _retentionChips.Add((option, border, label));
        }
        UpdateRetentionChipsSelection();
    }

    private void UpdateRetentionChipsSelection()
    {
        foreach ((HistoryRetentionOption option, Border border, TextBlock label) in _retentionChips)
        {
            bool isSel = _appState.HistoryRetention == option;
            border.Background = isSel ? _textPrimaryBrush : _subtleBgBrush;
            border.BorderBrush = isSel ? Brushes.Transparent : _borderSubtleBrush;
            label.FontWeight = isSel ? FontWeights.SemiBold : FontWeights.Medium;
            label.Foreground = isSel ? _bgSurfaceBrush : _textSecondaryBrush;
        }
    }

    private void RefreshHistoryRetentionCard()
    {
        int count = _appState.History.Count;
        ClearAllHistoryButton.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearAllLabel.Text = $"Clear All ({count})";
        ActiveHistoryCountLabel.Text = $"{count} active items";
        UpdateRetentionChipsSelection();
    }

    private void OnGetApiKeyClicked(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo("https://aistudio.google.com/app/apikey") { UseShellExecute = true });

    private void OnReplaceKeyClicked(object sender, RoutedEventArgs e)
    {
        ApiKeyInput.Password = "";
        ApiKeyPlaceholder.Visibility = Visibility.Visible;
        _appState.ReplaceApiKey();
        ApiKeyInput.Focus();
    }

    private void OnApiKeyPasswordChanged(object sender, RoutedEventArgs e)
    {
        ApiKeyPlaceholder.Visibility = string.IsNullOrEmpty(ApiKeyInput.Password) ? Visibility.Visible : Visibility.Collapsed;
        _appState.ApiKey = ApiKeyInput.Password;
    }

    private void OnPasteApiKeyClicked(object sender, RoutedEventArgs e)
    {
        if (Clipboard.ContainsText())
        {
            string trimmed = Clipboard.GetText().Trim();
            if (!string.IsNullOrEmpty(trimmed))
            {
                ApiKeyInput.Password = trimmed;
                _appState.ApiKey = trimmed;
                _ = _appState.VerifyAndSaveApiKeyAsync();
            }
        }
    }

    private void OnVerifySaveKeyClicked(object sender, RoutedEventArgs e)
    {
        _appState.ApiKey = ApiKeyInput.Password;
        _ = _appState.VerifyAndSaveApiKeyAsync();
    }

    private void OnSetEditingModeActiveClicked(object sender, RoutedEventArgs e) =>
        _appState.SelectedMode = _appState.EditingMode;

    private void OnOpenPresetMenuClicked(object sender, RoutedEventArgs e)
    {
        OutputMode mode = _appState.EditingMode;
        IReadOnlyList<ModeStylePreset> presets = _appState.EditingModePresets;
        string activeId = _appState.SelectedPresetId(mode);
        StylePresetPopupItems.Children.Clear();

        Brush amberWash = (Brush)FindResource("BrushAccentAmberWash");
        Brush amberInk = (Brush)FindResource("BrushAccentAmberInk");
        Brush textPrimary = (Brush)FindResource("BrushTextPrimary");
        FontFamily fontSans = (FontFamily)FindResource("FontSans");

        foreach (ModeStylePreset preset in presets)
        {
            bool isSel = preset.Id == activeId;
            var btn = new Button { Style = (Style)FindResource("SvaramFlatButton"), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var dock = new DockPanel { Margin = new Thickness(8, 6, 8, 6) };
            if (isSel)
            {
                var chk = new SvaramIconView { IconKey = "IconCheck", IconSize = 12, LineThickness = 2.2, IconBrush = amberInk };
                DockPanel.SetDock(chk, Dock.Right);
                dock.Children.Add(chk);
            }
            dock.Children.Add(new TextBlock
            {
                Text = preset.Title,
                FontFamily = fontSans,
                FontSize = 11.5,
                FontWeight = isSel ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isSel ? amberInk : textPrimary
            });
            btn.Content = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = isSel ? amberWash : Brushes.Transparent,
                Child = dock
            };
            btn.Click += (_, _) =>
            {
                _appState.SetPreset(preset.Id, mode);
                StylePresetPopup.IsOpen = false;
            };
            StylePresetPopupItems.Children.Add(btn);
        }

        StylePresetPopup.PlacementTarget = PresetPickerButton;
        StylePresetPopup.IsOpen = true;
    }

    private void OnPromptEditorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncingPromptEditor) return;
        _appState.DraftInstructionText = PromptInstructionEditor.Text;
    }

    private void OnResetPromptClicked(object sender, RoutedEventArgs e) =>
        _appState.ResetInstruction(_appState.EditingMode);

    private void OnSavePromptClicked(object sender, RoutedEventArgs e) =>
        _appState.SetInstruction(_appState.DraftInstructionText, _appState.EditingMode);

    private void OnRefreshFxClicked(object sender, RoutedEventArgs e) =>
        _ = _appState.RefreshExchangeRateAsync(force: true);

    private void OnSelectInrClicked(object sender, RoutedEventArgs e) =>
        _appState.SelectedCurrency = UsageCurrency.Inr;

    private void OnSelectUsdClicked(object sender, RoutedEventArgs e) =>
        _appState.SelectedCurrency = UsageCurrency.Usd;

    private void OnResetUsageClicked(object sender, RoutedEventArgs e) =>
        _appState.ResetUsage();

    private void OnOpenHotkeyMenuClicked(object sender, RoutedEventArgs e)
    {
        HotkeyPopupItems.Children.Clear();
        Brush amberWash = (Brush)FindResource("BrushAccentAmberWash");
        Brush amberInk = (Brush)FindResource("BrushAccentAmberInk");
        Brush textPrimary = (Brush)FindResource("BrushTextPrimary");
        FontFamily fontSans = (FontFamily)FindResource("FontSans");

        foreach (HotkeyOption hk in HotkeyOptionExtensions.All)
        {
            bool isSel = _appState.SelectedHotkey == hk;
            var btn = new Button { Style = (Style)FindResource("SvaramFlatButton"), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var dock = new DockPanel { Margin = new Thickness(8, 6, 8, 6) };
            if (isSel)
            {
                var chk = new SvaramIconView { IconKey = "IconCheck", IconSize = 12, LineThickness = 2.2, IconBrush = amberInk };
                DockPanel.SetDock(chk, Dock.Right);
                dock.Children.Add(chk);
            }
            dock.Children.Add(new TextBlock
            {
                Text = hk.DisplayName(),
                FontFamily = fontSans,
                FontSize = 11.5,
                FontWeight = isSel ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isSel ? amberInk : textPrimary
            });
            btn.Content = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = isSel ? amberWash : Brushes.Transparent,
                Child = dock
            };
            btn.Click += (_, _) =>
            {
                _appState.SelectedHotkey = hk;
                HotkeyDropdownPopup.IsOpen = false;
            };
            HotkeyPopupItems.Children.Add(btn);
        }

        HotkeyDropdownPopup.PlacementTarget = HotkeyDropdownButton;
        HotkeyDropdownPopup.IsOpen = true;
    }

    private void OnPreviewPillClicked(object sender, RoutedEventArgs e) =>
        _appState.PreviewFloatingPill(5.0);

    private void OnOpenDiagnosticsMenuClicked(object sender, RoutedEventArgs e)
    {
        RefreshShortcutAndIntegrationCard();
        DiagnosticsPopup.PlacementTarget = WinDiagnosticsButton;
        DiagnosticsPopup.IsOpen = true;
    }

    private void OnDiagRefreshClicked(object sender, RoutedEventArgs e)
    {
        _appState.AudioService.RefreshPermissionAndDeviceStatus();
        RefreshShortcutAndIntegrationCard();
        DiagnosticsPopup.IsOpen = false;
    }

    private void OnDiagRestartHookClicked(object sender, RoutedEventArgs e)
    {
        _appState.HotkeyService.RestartHook();
        RefreshShortcutAndIntegrationCard();
        DiagnosticsPopup.IsOpen = false;
    }

    private void OnDiagOpenMicPrivacyClicked(object sender, RoutedEventArgs e)
    {
        _appState.AudioService.OpenMicrophonePrivacySettings();
        DiagnosticsPopup.IsOpen = false;
    }

    private void OnShowDailyStatsToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncingSwitches) _appState.ShowDailyStatistics = SwitchShowDailyStats.IsChecked;
    }

    private void OnAutoPasteToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncingSwitches) _appState.AutoPasteIntoActiveApp = SwitchAutoPaste.IsChecked;
    }

    private void OnRestoreClipboardToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncingSwitches) _appState.RestoreClipboardAfterPaste = SwitchRestoreClipboard.IsChecked;
    }

    private void OnShowPillToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncingSwitches) _appState.ShowFloatingPill = SwitchShowPill.IsChecked;
    }

    private void OnIncludeContextToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncingSwitches) _appState.IncludeCursorContext = SwitchIncludeContext.IsChecked;
    }

    private void OnDynamicPersonaToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncingSwitches) _appState.EnableDynamicPersona = SwitchDynamicPersona.IsChecked;
    }

    private void OnLaunchAtLoginToggled(object sender, RoutedEventArgs e)
    {
        if (!_syncingSwitches) _appState.LaunchAtLogin = SwitchLaunchAtLogin.IsChecked;
    }

    private void OnClearAllHistoryClicked(object sender, RoutedEventArgs e) =>
        _appState.ClearHistory();
}
