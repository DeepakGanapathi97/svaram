using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Win32.Shell;
using Svaram.Windows.Controls;
using Svaram.Windows.Views.Tabs;

namespace Svaram.Windows.Views;

/// <summary>
/// Warm Stone Light Hub shell hosting the 54 DIP TopCommandBar and 5 workspace views.
/// </summary>
public partial class HubMainWindow : Window
{
    private readonly AppState _appState;
    private readonly StudioTabView _studioView;
    private readonly TranscriptsTabView _transcriptsView;
    private readonly VocabularyTabView _vocabularyView;
    private readonly PreferencesTabView _preferencesView;
    private readonly HowItWorksTabView _howItWorksView;
    private readonly System.Collections.Generic.List<(HubTab Tab, Border Pill, Border AccentBar, SvaramIconView Icon, TextBlock Label)> _topTabViews = new();

    private Brush? _bgSurface;
    private Brush? _borderStrong;
    private Brush? _textPrimary;
    private Brush? _textSecondary;
    private Brush? _statusSuccess;
    private Brush? _accentPrimary;
    private Brush? _accentAmberWash;
    private Brush? _accentAmber;
    private Brush? _borderSubtle;
    private Brush? _accentAmberInk;

    public bool AllowProcessExit { get; set; }

    public HubMainWindow(AppState appState)
    {
        InitializeComponent();
        _appState = appState;

        _studioView = new StudioTabView(appState);
        _transcriptsView = new TranscriptsTabView(appState);
        _vocabularyView = new VocabularyTabView(appState);
        _preferencesView = new PreferencesTabView(appState);
        _howItWorksView = new HowItWorksTabView(appState);

        CacheResources();
        InitializeTopTabs();

        _appState.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.SelectedTab) or nameof(AppState.PendingDeleteRecordId))
            {
                Dispatcher.InvokeAsync(SyncTopBarAndTab);
            }
            else if (e.PropertyName is nameof(AppState.SelectedHotkey)
                or nameof(AppState.IsApiKeySaved)
                or nameof(AppState.ShowDailyStatistics)
                or nameof(AppState.SelectedCurrency)
                or nameof(AppState.UsdToInrRate)
                or nameof(AppState.TodayUsage))
            {
                Dispatcher.InvokeAsync(SyncTopBarTelemetryAndRecordState);
            }
        };

        _appState.AudioService.RecordingStateChanged += _ => Dispatcher.InvokeAsync(SyncTopBarTelemetryAndRecordState);
        _appState.ShortcutSettingsRequested += () => Dispatcher.InvokeAsync(() =>
        {
            _appState.SelectedTab = HubTab.Preferences;
            _preferencesView.BringShortcutSectionIntoView();
        }, DispatcherPriority.Loaded);
        _appState.UsageSettingsRequested += () => Dispatcher.InvokeAsync(() =>
        {
            _appState.SelectedTab = HubTab.Preferences;
            _preferencesView.BringUsageSectionIntoView();
        }, DispatcherPriority.Loaded);

        StateChanged += (_, _) =>
        {
            RootChromeGrid.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        };
        Loaded += (_, _) => SyncTopBarAndTab();
    }

    private void CacheResources()
    {
        _bgSurface = (Brush)FindResource("BrushBgSurface");
        _borderStrong = (Brush)FindResource("BrushBorderStrong");
        _textPrimary = (Brush)FindResource("BrushTextPrimary");
        _textSecondary = (Brush)FindResource("BrushTextSecondary");
        _statusSuccess = (Brush)FindResource("BrushStatusSuccess");
        _accentPrimary = (Brush)FindResource("BrushAccentPrimary");
        _accentAmberWash = (Brush)FindResource("BrushAccentAmberWash");
        _accentAmber = (Brush)FindResource("BrushAccentAmber");
        _borderSubtle = (Brush)FindResource("BrushBorderSubtle");
        _accentAmberInk = (Brush)FindResource("BrushAccentAmberInk");
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        MonitorDpiHelper.ApplyWindows11RoundedCorners(hwnd);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowProcessExit)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    public void SyncTopBarAndTab()
    {
        RebuildTopTabs();
        SyncTopBarTelemetryAndRecordState();

        object targetView = _appState.SelectedTab switch
        {
            HubTab.Studio => _studioView,
            HubTab.Transcripts => _transcriptsView,
            HubTab.Vocabulary => _vocabularyView,
            HubTab.Preferences => _preferencesView,
            HubTab.HowItWorks => _howItWorksView,
            _ => _studioView
        };

        if (!ReferenceEquals(TabContentHost.Content, targetView))
        {
            TabContentHost.Content = targetView;
        }

        DeleteConfirmModal.Visibility = _appState.PendingDeleteRecordId.HasValue
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void SyncTopBarTelemetryAndRecordState()
    {
        bool isRecording = _appState.AudioService.IsRecording;
        TopBarFinishButton.Visibility = isRecording ? Visibility.Visible : Visibility.Collapsed;
        TopBarHotkeyButton.Visibility = isRecording ? Visibility.Collapsed : Visibility.Visible;

        TopBarKeyDot.Fill = _appState.IsApiKeySaved ? _statusSuccess! : _accentPrimary!;
        TopBarHotkeyText.Text = _appState.SelectedHotkey.PillBadge();

        TopBarStatsButton.Visibility = _appState.ShowDailyStatistics ? Visibility.Visible : Visibility.Collapsed;
        if (_appState.ShowDailyStatistics)
        {
            UsageSummary today = _appState.TodayUsage;
            string cost = today.FormattedCost(_appState.SelectedCurrency, _appState.UsdToInrRate);
            TopBarStatsText.Text = $"{cost} · {today.FormattedWpm}";
        }

        bool isHelp = _appState.SelectedTab == HubTab.HowItWorks;
        TopBarHelpBg.Background = isHelp ? _accentAmberWash! : _bgSurface!;
        TopBarHelpBg.BorderBrush = isHelp ? _accentAmber! : _borderSubtle!;
        TopBarHelpIcon.IconBrush = isHelp ? _accentAmberInk! : _textSecondary!;
    }

    private void InitializeTopTabs()
    {
        TopTabsPanel.Children.Clear();
        _topTabViews.Clear();

        (HubTab Tab, string Title, string Icon, string AutoId)[] items =
        [
            (HubTab.Studio, "Studio", "IconMic", "NavTabStudio"),
            (HubTab.Transcripts, "Transcripts", "IconHistory", "NavTabTranscripts"),
            (HubTab.Vocabulary, "Vocabulary", "IconBook", "NavTabVocabulary"),
            (HubTab.Preferences, "Preferences", "IconSliders", "NavTabPreferences")
        ];

        FontFamily fontSans = (FontFamily)FindResource("FontSans");
        Brush accentPrimary = (Brush)FindResource("BrushAccentPrimary");
        Brush textSecondary = (Brush)FindResource("BrushTextSecondary");

        foreach ((HubTab tab, string title, string iconKey, string autoId) in items)
        {
            var btn = new Button
            {
                Style = (Style)FindResource("SvaramFlatButton"),
                Margin = new Thickness(2, 0, 2, 0)
            };
            AutomationProperties.SetAutomationId(btn, autoId);

            var accentBar = new Border
            {
                Width = 3,
                Height = 12,
                CornerRadius = new CornerRadius(1.5),
                Background = accentPrimary,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var icon = new SvaramIconView
            {
                IconKey = iconKey,
                IconSize = 13.5,
                LineThickness = 1.85,
                IconBrush = textSecondary,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var label = new TextBlock
            {
                Text = title,
                FontFamily = fontSans,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };

            var stack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(accentBar);
            stack.Children.Add(icon);
            stack.Children.Add(label);

            var pill = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 6, 12, 6),
                BorderThickness = new Thickness(0.9),
                Child = stack
            };

            btn.Content = pill;
            btn.Click += (_, _) => _appState.SelectedTab = tab;
            TopTabsPanel.Children.Add(btn);
            _topTabViews.Add((tab, pill, accentBar, icon, label));
        }
    }

    private void RebuildTopTabs()
    {
        Brush bgSurface = _bgSurface!;
        Brush borderStrong = _borderStrong!;
        Brush textPrimary = _textPrimary!;
        Brush textSecondary = _textSecondary!;

        foreach ((HubTab tab, Border pill, Border accentBar, SvaramIconView icon, TextBlock label) in _topTabViews)
        {
            bool isSelected = _appState.SelectedTab == tab;
            accentBar.Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed;
            icon.Visibility = isSelected ? Visibility.Collapsed : Visibility.Visible;
            label.FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium;
            label.Foreground = isSelected ? textPrimary : textSecondary;
            pill.Background = isSelected ? bgSurface : Brushes.Transparent;
            pill.BorderBrush = isSelected ? borderStrong : Brushes.Transparent;
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _appState.PendingDeleteRecordId.HasValue)
        {
            _appState.PendingDeleteRecordId = null;
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.W)
            {
                Hide();
                e.Handled = true;
            }
            else if (e.Key == Key.M)
            {
                WindowState = WindowState.Minimized;
                e.Handled = true;
            }
        }
    }

    private void OnDeleteBackdropClicked(object sender, MouseButtonEventArgs e)
    {
        _appState.PendingDeleteRecordId = null;
        e.Handled = true;
    }

    private void OnDeleteCardMouseDown(object sender, MouseButtonEventArgs e) =>
        e.Handled = true;

    public void RefreshDiagnosticsOnActivation()
    {
        if (_appState.SelectedTab == HubTab.Preferences)
        {
            _preferencesView.RefreshShortcutSectionPublic();
        }
    }

    private void OnBrandClicked(object sender, RoutedEventArgs e) => _appState.SelectedTab = HubTab.Studio;
    private void OnTopBarFinishClicked(object sender, RoutedEventArgs e) => _ = _appState.FinishVoiceSessionAsync();
    private void OnTopBarHotkeyClicked(object sender, RoutedEventArgs e) => _appState.NavigateToShortcutSettings();
    private void OnTopBarStatsClicked(object sender, RoutedEventArgs e) => _appState.NavigateToUsageSettings();
    private void OnHelpClicked(object sender, RoutedEventArgs e) =>
        _appState.SelectedTab = _appState.SelectedTab == HubTab.HowItWorks ? HubTab.Studio : HubTab.HowItWorks;

    private void OnMinimizeClicked(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeRestoreClicked(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnCloseToTrayClicked(object sender, RoutedEventArgs e) => Hide();

    private void OnCancelDeleteClicked(object sender, RoutedEventArgs e) =>
        _appState.PendingDeleteRecordId = null;

    private void OnConfirmDeleteClicked(object sender, RoutedEventArgs e)
    {
        if (_appState.PendingDeleteRecordId.HasValue)
        {
            _appState.DeleteHistoryRecord(_appState.PendingDeleteRecordId.Value);
            _appState.PendingDeleteRecordId = null;
        }
    }
}
