using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Windows.Controls;

namespace Svaram.Windows.Views.Tabs;

public partial class StudioTabView : UserControl
{
    private static readonly Brush PresetSelectedBadgeBrush = CreateFrozenBrush(253, 230, 138);

    private readonly AppState _appState;
    private readonly List<(OutputMode Mode, Border TileBorder, SvaramIconView Icon, TextBlock Title, Border? ChevBadge, SvaramIconView? ChevIcon)> _modeTiles = new();
    private OutputMode _popoverMode = OutputMode.StructuredPrompt;
    private DictationRecord? _subscribedLatest;
    private int _lastTimerSecond = -1;
    private bool _needsFullRefresh = true;

    private Brush? _successBrush;
    private Brush? _amberBrush;
    private Brush? _borderObsBrush;
    private Brush? _mutedObsBrush;
    private Brush? _textMutedBrush;
    private Brush? _amberBrightBrush;
    private Brush? _textPrimaryBrush;
    private Brush? _bgSubtleBrush;
    private Brush? _bgSurfaceBrush;
    private Brush? _textSecondaryBrush;
    private Brush? _borderSubtleBrush;
    private Brush? _obsCtrlBrush;
    private Brush? _raisedBrush;
    private Brush? _amberWashBrush;
    private Brush? _amberInkBrush;
    private FontFamily? _fontSans;
    private FontFamily? _fontMono;

    public StudioTabView(AppState appState)
    {
        InitializeComponent();
        _appState = appState;
        CacheResources();
        InitializeModeMatrix();

        _appState.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.SelectedMode) or nameof(AppState.ActiveSelectedPresetLabel))
            {
                Dispatcher.InvokeAsync(UpdateModeMatrixSelection);
            }
            else if (e.PropertyName == nameof(AppState.SelectedHotkey))
            {
                Dispatcher.InvokeAsync(() =>
                {
                    RefreshCaptureCard();
                    if (_appState.LatestRecord == null)
                    {
                        EmptyHintLabel.Text = $"Press {_appState.SelectedHotkey.PillBadge()} anywhere on Windows, or click Start Studio Capture on the left.";
                    }
                });
            }
            else if (e.PropertyName is nameof(AppState.QuickComposeText) or nameof(AppState.IsQuickTransforming))
            {
                Dispatcher.InvokeAsync(RefreshQuickCompose);
            }
            else if (e.PropertyName is nameof(AppState.LatestRecord)
                or nameof(AppState.CopiedRecordId)
                or nameof(AppState.EnhancingRecordId)
                or nameof(AppState.IsTransformingRecord))
            {
                Dispatcher.InvokeAsync(RefreshLatestOutput);
            }
        };

        _appState.History.CollectionChanged += (_, _) => Dispatcher.InvokeAsync(RefreshLatestOutput);
        _appState.AudioService.RecordingStateChanged += _ => Dispatcher.InvokeAsync(RefreshCaptureCard);
        _appState.AudioService.WaveformUpdated += levels =>
        {
            if (!IsVisible || !_appState.AudioService.IsRecording) return;
            Dispatcher.InvokeAsync(() => StudioWaveBars.UpdateState(levels, true));
        };
        _appState.AudioService.DurationUpdated += secs =>
        {
            if (!IsVisible || !_appState.AudioService.IsRecording) return;
            int total = (int)Math.Max(0, Math.Floor(secs));
            if (total == _lastTimerSecond) return;
            _lastTimerSecond = total;
            Dispatcher.InvokeAsync(() => UpdateCaptureDuration(total));
        };

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _needsFullRefresh)
            {
                _needsFullRefresh = false;
                RefreshUi();
            }
        };
        Loaded += (_, _) =>
        {
            _needsFullRefresh = false;
            RefreshUi();
        };
    }

    private void CacheResources()
    {
        _successBrush = (Brush)FindResource("BrushStatusSuccess");
        _amberBrush = (Brush)FindResource("BrushAccentAmber");
        _borderObsBrush = (Brush)FindResource("BrushBorderObsidian");
        _mutedObsBrush = (Brush)FindResource("BrushTextOnObsidianMuted");
        _textMutedBrush = (Brush)FindResource("BrushTextMuted");
        _amberBrightBrush = (Brush)FindResource("BrushAccentAmberBright");
        _textPrimaryBrush = (Brush)FindResource("BrushTextPrimary");
        _bgSubtleBrush = (Brush)FindResource("BrushBgSurfaceSubtle");
        _bgSurfaceBrush = (Brush)FindResource("BrushBgSurface");
        _textSecondaryBrush = (Brush)FindResource("BrushTextSecondary");
        _borderSubtleBrush = (Brush)FindResource("BrushBorderSubtle");
        _obsCtrlBrush = (Brush)FindResource("BrushBgObsidianControl");
        _raisedBrush = (Brush)FindResource("BrushBgSurfaceRaised");
        _amberWashBrush = (Brush)FindResource("BrushAccentAmberWash");
        _amberInkBrush = (Brush)FindResource("BrushAccentAmberInk");
        _fontSans = (FontFamily)FindResource("FontSans");
        _fontMono = (FontFamily)FindResource("FontMono");
    }

    public void RefreshUi()
    {
        if (!IsVisible && IsLoaded)
        {
            _needsFullRefresh = true;
            return;
        }
        RefreshCaptureCard();
        UpdateModeMatrixSelection();
        RefreshQuickCompose();
        RefreshLatestOutput();
    }

    private void RefreshCaptureCard()
    {
        bool isLive = _appState.AudioService.IsRecording;

        CaptureStatusDot.Fill = isLive ? _amberBrush : _successBrush;
        CaptureStatusHeader.Text = isLive ? "ACOUSTIC CAPTURE · LIVE" : "ACOUSTIC CAPTURE · IDLE";
        MeterBayBorder.BorderBrush = isLive ? _amberBrush : _borderObsBrush;

        string badge = _appState.SelectedHotkey.PillBadge();
        CaptureHintPrimary.Text = isLive
            ? "Listening hands-free · Speak naturally"
            : $"Standing by · Press {badge} anywhere to talk";
        CaptureHintSecondary.Text = isLive
            ? $"Press {badge} again when finished to format & paste"
            : "Audio meter activates when capture begins";
        CaptureHintSecondary.Foreground = isLive ? _mutedObsBrush : _textMutedBrush;

        CaptureButtonIcon.IconKey = isLive ? "IconCheck" : "IconMic";
        CaptureButtonLabel.Text = isLive ? "Done Speaking & Paste" : "Start Studio Capture";
        CaptureCancelButton.Visibility = isLive ? Visibility.Visible : Visibility.Collapsed;
        CaptureTimerLabel.Foreground = isLive ? _amberBrightBrush : _mutedObsBrush;

        if (!isLive)
        {
            _lastTimerSecond = -1;
            CaptureTimerLabel.Text = "00:00";
            StudioWaveBars.UpdateState(_appState.AudioService.WaveformLevels, false);
        }
        else
        {
            int total = (int)Math.Max(0, Math.Floor(_appState.AudioService.RecordingDurationSeconds));
            _lastTimerSecond = total;
            CaptureTimerLabel.Text = $"{total / 60:D2}:{total % 60:D2}";
            StudioWaveBars.UpdateState(_appState.AudioService.WaveformLevels, true);
        }
    }

    private void UpdateCaptureDuration(int totalSeconds)
    {
        if (!_appState.AudioService.IsRecording) return;
        CaptureTimerLabel.Text = $"{totalSeconds / 60:D2}:{totalSeconds % 60:D2}";
    }

    private void InitializeModeMatrix()
    {
        ModeMatrixGrid.Children.Clear();
        _modeTiles.Clear();
        Style flatBtnStyle = (Style)FindResource("SvaramFlatButton");

        foreach (OutputMode mode in OutputModeExtensions.All)
        {
            var tileBorder = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Margin = new Thickness(4)
            };

            var tileGrid = new Grid();
            tileGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tileGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var mainBtn = new Button
            {
                Style = flatBtnStyle,
                Padding = new Thickness(10, 8.5, 4, 8.5),
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            AutomationProperties.SetAutomationId(mainBtn, $"ModeTile_{mode}");

            var iconView = new SvaramIconView
            {
                IconKey = mode.SvaramIconKey(),
                IconSize = 14,
                LineThickness = 1.85,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var titleBlock = new TextBlock
            {
                Text = mode.Title(),
                FontFamily = _fontSans!,
                FontSize = 12,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };

            var mainRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            mainRow.Children.Add(iconView);
            mainRow.Children.Add(titleBlock);
            mainBtn.Content = mainRow;
            mainBtn.Click += (_, _) => _appState.SelectedMode = mode;

            Grid.SetColumn(mainBtn, 0);
            tileGrid.Children.Add(mainBtn);

            Border? chevBadge = null;
            SvaramIconView? chevIcon = null;
            if (mode.HasSubPresets())
            {
                var chevronBtn = new Button
                {
                    Style = flatBtnStyle,
                    Margin = new Thickness(0, 0, 5, 0),
                    ToolTip = $"Choose {mode.Title()} preset style"
                };
                AutomationProperties.SetAutomationId(chevronBtn, $"ModeChevron_{mode}");

                chevIcon = new SvaramIconView
                {
                    IconKey = "IconChevronDown",
                    IconSize = 12,
                    LineThickness = 2.0,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                chevBadge = new Border
                {
                    Width = 24,
                    Height = 24,
                    CornerRadius = new CornerRadius(7),
                    Child = chevIcon
                };
                chevronBtn.Content = chevBadge;
                chevronBtn.Click += (_, _) => OpenPresetPopover(mode, tileBorder);

                Grid.SetColumn(chevronBtn, 1);
                tileGrid.Children.Add(chevronBtn);
            }

            tileBorder.Child = tileGrid;
            ModeMatrixGrid.Children.Add(tileBorder);
            _modeTiles.Add((mode, tileBorder, iconView, titleBlock, chevBadge, chevIcon));
        }
        UpdateModeMatrixSelection();
    }

    private void UpdateModeMatrixSelection()
    {
        foreach ((OutputMode mode, Border tileBorder, SvaramIconView icon, TextBlock title, Border? chevBadge, SvaramIconView? chevIcon) in _modeTiles)
        {
            bool isSelected = _appState.SelectedMode == mode;
            tileBorder.Background = isSelected ? _textPrimaryBrush : _bgSubtleBrush;
            tileBorder.BorderBrush = isSelected ? _textPrimaryBrush : _borderSubtleBrush;
            icon.IconBrush = isSelected ? _amberBrush! : _textSecondaryBrush!;
            title.FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium;
            title.Foreground = isSelected ? _bgSurfaceBrush : _textPrimaryBrush;
            if (chevBadge != null && chevIcon != null)
            {
                chevBadge.Background = isSelected ? _obsCtrlBrush : _raisedBrush;
                chevIcon.IconBrush = isSelected ? _amberBrush! : _textMutedBrush!;
            }
        }
    }

    private void OpenPresetPopover(OutputMode mode, UIElement placementTarget)
    {
        _popoverMode = mode;
        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(mode);
        string activeId = _appState.SelectedPresetId(mode);

        PopoverModeTitle.Text = $"{mode.Title().ToUpperInvariant()} STYLE";
        PopoverPresetCount.Text = $"1-{presets.Count}";
        PopoverPresetItems.Children.Clear();

        Brush amberWash = (Brush)FindResource("BrushAccentAmberWash");
        Brush amberInk = (Brush)FindResource("BrushAccentAmberInk");
        Brush textPrimary = (Brush)FindResource("BrushTextPrimary");
        Brush textSecondary = (Brush)FindResource("BrushTextSecondary");
        Brush textMuted = (Brush)FindResource("BrushTextMuted");
        Brush raised = (Brush)FindResource("BrushBgSurfaceRaised");
        FontFamily fontSans = (FontFamily)FindResource("FontSans");
        FontFamily fontMono = (FontFamily)FindResource("FontMono");

        foreach (ModeStylePreset preset in presets)
        {
            bool isSel = preset.Id == activeId;
            string shortTitle = preset.Title.Contains('(')
                ? preset.Title[..preset.Title.IndexOf('(')].Trim()
                : preset.Title;

            var rowBtn = new Button
            {
                Style = (Style)FindResource("SvaramFlatButton"),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, 3)
            };

            var rowCard = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 7, 9, 7),
                Background = isSel ? amberWash : Brushes.Transparent
            };

            var dock = new DockPanel();
            if (isSel)
            {
                var checkIcon = new SvaramIconView
                {
                    IconKey = "IconCheck",
                    IconSize = 12,
                    LineThickness = 2.2,
                    IconBrush = amberInk,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(6, 2, 0, 0)
                };
                DockPanel.SetDock(checkIcon, Dock.Right);
                dock.Children.Add(checkIcon);
            }

            var leftStack = new StackPanel();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
            titleRow.Children.Add(new TextBlock
            {
                Text = shortTitle,
                FontFamily = fontSans,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = isSel ? amberInk : textPrimary
            });

            if (!string.IsNullOrEmpty(preset.Badge))
            {
                titleRow.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = isSel ? PresetSelectedBadgeBrush : _raisedBrush!,
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    Margin = new Thickness(6, 0, 0, 0),
                    Child = new TextBlock
                    {
                        Text = preset.Badge,
                        FontFamily = _fontMono!,
                        FontSize = 9.5,
                        FontWeight = FontWeights.Medium,
                        Foreground = isSel ? _amberInkBrush : _textMutedBrush
                    }
                });
            }

            leftStack.Children.Add(titleRow);
            leftStack.Children.Add(new TextBlock
            {
                Text = preset.Subtitle,
                FontFamily = _fontSans!,
                FontSize = 10.5,
                Foreground = isSel ? _amberInkBrush : _textSecondaryBrush,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });

            dock.Children.Add(leftStack);
            rowCard.Child = dock;
            rowBtn.Content = rowCard;
            rowBtn.Click += (_, _) =>
            {
                _appState.SelectedMode = mode;
                _appState.SetPreset(preset.Id, mode);
                PresetPopover.IsOpen = false;
            };
            PopoverPresetItems.Children.Add(rowBtn);
        }

        PresetPopover.PlacementTarget = placementTarget;
        PresetPopover.IsOpen = true;
    }

    private void RefreshQuickCompose()
    {
        if (QuickComposeInput.Text != _appState.QuickComposeText)
        {
            QuickComposeInput.Text = _appState.QuickComposeText;
        }
        QuickComposePlaceholder.Visibility = string.IsNullOrEmpty(QuickComposeInput.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        QuickFormatLabel.Text = _appState.IsQuickTransforming ? "Formatting..." : "Format";
        QuickFormatButton.IsEnabled = !_appState.IsQuickTransforming;
    }

    private void RefreshLatestOutput()
    {
        DictationRecord? latest = _appState.LatestRecord;
        if (!ReferenceEquals(_subscribedLatest, latest))
        {
            if (_subscribedLatest != null)
            {
                _subscribedLatest.PropertyChanged -= OnLatestRecordPropertyChanged;
            }
            _subscribedLatest = latest;
            if (_subscribedLatest != null)
            {
                _subscribedLatest.PropertyChanged += OnLatestRecordPropertyChanged;
            }
        }

        if (latest == null)
        {
            LatestEmptyState.Visibility = Visibility.Visible;
            LatestPopulatedPanel.Visibility = Visibility.Collapsed;
            EmptyHintLabel.Text = $"Press {_appState.SelectedHotkey.PillBadge()} anywhere on Windows, or click Start Studio Capture on the left.";
            return;
        }

        LatestEmptyState.Visibility = Visibility.Collapsed;
        LatestPopulatedPanel.Visibility = Visibility.Visible;

        string wordSuffix = latest.WordCount > 0 ? $" · {latest.WordCount}w" : "";
        LatestMetaLabel.Text = $"{latest.FormattedTimeAndDuration}{wordSuffix}";

        if (latest.WordsPerMinute > 0)
        {
            LatestWpmBadge.Visibility = Visibility.Visible;
            LatestWpmLabel.Text = $"{latest.WordsPerMinute} WPM";
        }
        else
        {
            LatestWpmBadge.Visibility = Visibility.Collapsed;
        }

        if (!string.IsNullOrWhiteSpace(latest.TargetAppName))
        {
            LatestAppBadge.Visibility = Visibility.Visible;
            LatestAppLabel.Text = latest.TargetAppName;
        }
        else
        {
            LatestAppBadge.Visibility = Visibility.Collapsed;
        }

        bool isCopied = _appState.CopiedRecordId == latest.Id;
        LatestCopyIcon.IconKey = isCopied ? "IconCheck" : "IconCopy";
        LatestCopyText.Text = isCopied ? "Copied" : "Copy";
        Brush copyBrush = isCopied ? _successBrush! : _textPrimaryBrush!;
        LatestCopyIcon.IconBrush = copyBrush;
        LatestCopyText.Foreground = copyBrush;

        bool isEnhancing = _appState.EnhancingRecordId == latest.Id;
        LatestEnhanceBg.Background = isEnhancing ? _amberWashBrush! : _textPrimaryBrush!;
        LatestEnhanceIcon.IconKey = isEnhancing ? "IconWaveform" : "IconMicPlus";
        LatestEnhanceIcon.IconBrush = isEnhancing ? _amberInkBrush! : _amberBrush!;
        LatestEnhanceText.Text = isEnhancing ? "Finish Enhance" : "Enhance";
        LatestEnhanceText.Foreground = isEnhancing ? _amberInkBrush! : _bgSurfaceBrush!;

        bool isTransforming = _appState.IsTransformingRecord(latest.Id);
        LatestTransformingRow.Visibility = isTransforming ? Visibility.Visible : Visibility.Collapsed;
        LatestEnhancingRow.Visibility = (!isTransforming && isEnhancing) ? Visibility.Visible : Visibility.Collapsed;
        LatestMarkdownViewer.Visibility = (!isTransforming && !isEnhancing) ? Visibility.Visible : Visibility.Collapsed;
        LatestMarkdownViewer.MarkdownText = latest.DisplayedText;

        bool showRaw = !string.IsNullOrWhiteSpace(latest.OriginalTranscript)
            && !string.Equals(latest.OriginalTranscript, latest.DisplayedText, StringComparison.Ordinal);
        LatestRawSection.Visibility = showRaw ? Visibility.Visible : Visibility.Collapsed;
        LatestOriginalQuote.Text = $"\"{latest.OriginalTranscript}\"";
    }

    private void OnLatestRecordPropertyChanged(object? sender, PropertyChangedEventArgs e) =>
        Dispatcher.InvokeAsync(RefreshLatestOutput);

    private static Brush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private void OnCaptureToggleClicked(object sender, RoutedEventArgs e) =>
        _appState.ToggleVoiceSessionFromUi();

    private void OnCaptureCancelClicked(object sender, RoutedEventArgs e) =>
        _appState.CancelVoiceSession();

    private void OnCustomizeFromPopoverClicked(object sender, RoutedEventArgs e)
    {
        PresetPopover.IsOpen = false;
        _appState.SelectedMode = _popoverMode;
        _appState.EditingMode = _popoverMode;
        _appState.SelectedTab = HubTab.Preferences;
    }

    private void OnQuickComposeTextChanged(object sender, TextChangedEventArgs e)
    {
        _appState.QuickComposeText = QuickComposeInput.Text;
        QuickComposePlaceholder.Visibility = string.IsNullOrEmpty(QuickComposeInput.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnQuickComposeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            _ = _appState.CreateCardFromQuickTextAsync();
        }
    }

    private void OnQuickFormatClicked(object sender, RoutedEventArgs e) =>
        _ = _appState.CreateCardFromQuickTextAsync();

    private void OnLatestCopyClicked(object sender, RoutedEventArgs e)
    {
        if (_appState.LatestRecord != null)
        {
            _appState.CopyRecord(_appState.LatestRecord);
        }
    }

    private void OnLatestEnhanceClicked(object sender, RoutedEventArgs e)
    {
        if (_appState.LatestRecord != null)
        {
            _appState.ToggleEnhancePrompt(_appState.LatestRecord.Id);
        }
    }
}
