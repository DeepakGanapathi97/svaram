using System.ComponentModel;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>Fixed-dark obsidian floating dictation status pill matching macOS <c>StatusPillView</c>.</summary>
public sealed class FloatingPillControl : UserControl
{
    private const double ActionButtonSize = 20;
    private const double CloseIconSize = 10;
    private const double DoneIconSize = 10;

    private readonly AppState _appState;
    private readonly Border _outerRim;
    private readonly Border _innerCapsule;
    private readonly StackPanel _contentRow;
    private AcousticLiveBars? _listeningBars;

    /// <summary>Initializes a new <see cref="FloatingPillControl"/> bound to <paramref name="appState"/>.</summary>
    public FloatingPillControl(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        RequestedTheme = ElementTheme.Dark;

        _contentRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };

        _innerCapsule = new Border
        {
            MinWidth = 112,
            MinHeight = 32,
            CornerRadius = new CornerRadius(17),
            Background = SvaramDesignResources.ResolveBrush(this, "SvHudBgBrush", opacity: 0.96),
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 6, SvaramDesignResources.SpaceMd, 6),
            Child = _contentRow,
        };

        _outerRim = new Border
        {
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(1),
            BorderBrush = SvaramDesignResources.ResolveBrush(this, "SvHudBorderStrongBrush"),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = _innerCapsule,
        };

        // A soft shadow lifts the capsule off whatever app sits behind it, as the macOS pill does.
        _outerRim.Shadow = new ThemeShadow();
        _outerRim.Translation = new Vector3(0f, 0f, ShadowElevation);
        _outerRim.SizeChanged += (_, e) =>
            _outerRim.CenterPoint = new Vector3((float)(e.NewSize.Width / 2.0), (float)(e.NewSize.Height / 2.0), 0f);
        SvaramMotion.AnimateOpacity(_contentRow);

        Content = _outerRim;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        Rebuild();
    }

    /// <summary>Elevation of the capsule's shadow, in DIPs.</summary>
    public const float ShadowElevation = 16f;

    /// <summary>Extra room the hosting window reserves around the capsule so the shadow is not clipped, in DIPs.</summary>
    public const int ShadowMargin = 24;

    private const float EntranceScale = 0.96f;

    /// <summary>Fades and scales the capsule in from <c>0.96</c> over <see cref="SvaramMotion.Standard"/>.</summary>
    public void AnimateIn()
    {
        _outerRim.OpacityTransition = null;
        _outerRim.ScaleTransition = null;
        if (!SvaramMotion.AnimationsEnabled)
        {
            _outerRim.Opacity = 1;
            _outerRim.Scale = Vector3.One;
            return;
        }

        _outerRim.Opacity = 0;
        _outerRim.Scale = new Vector3(EntranceScale, EntranceScale, 1f);
        DispatcherQueue.TryEnqueue(() =>
        {
            SvaramMotion.AnimateOpacity(_outerRim, SvaramMotion.Standard);
            SvaramMotion.AnimateScale(_outerRim, SvaramMotion.Standard);
            _outerRim.Opacity = 1;
            _outerRim.Scale = Vector3.One;
        });
    }

    /// <summary>
    /// Fades the capsule out over <see cref="SvaramMotion.Fast"/> and then runs <paramref name="completed"/>,
    /// which hides the window. Runs it at once when animation effects are off.
    /// </summary>
    public void AnimateOut(Action completed)
    {
        ArgumentNullException.ThrowIfNull(completed);
        if (!SvaramMotion.AnimationsEnabled)
        {
            completed();
            return;
        }

        SvaramMotion.AnimateOpacity(_outerRim, SvaramMotion.Fast);
        SvaramMotion.AnimateScale(_outerRim, SvaramMotion.Fast);
        _outerRim.Opacity = 0;
        _outerRim.Scale = new Vector3(EntranceScale, EntranceScale, 1f);

        Microsoft.UI.Dispatching.DispatcherQueueTimer timer = DispatcherQueue.CreateTimer();
        timer.Interval = SvaramMotion.Fast;
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            completed();
        };
        timer.Start();
    }

    /// <summary>Detaches event subscriptions from <see cref="AppState"/>.</summary>
    public void Detach() => _appState.PropertyChanged -= OnAppStatePropertyChanged;

    /// <summary>Normalizes status text cleanly for the pill by stripping trailing ellipses or exclamation marks.</summary>
    public static string DisplayLabel(string? text)
    {
        string clean = (text ?? string.Empty).Trim();
        while (clean.Length > 0)
        {
            if (clean.EndsWith("...", StringComparison.Ordinal))
            {
                clean = clean[..^3].TrimEnd();
            }
            else if (clean.EndsWith('…') || clean.EndsWith('!'))
            {
                clean = clean[..^1].TrimEnd();
            }
            else
            {
                break;
            }
        }

        return clean;
    }

    private (PillIndicatorState, OutputMode, bool)? _renderedSignature;

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppState.WaveformLevels))
        {
            if (_listeningBars is not null)
            {
                bool active = IsListeningCapturing();
                _listeningBars.Update(_appState.WaveformLevels, active);
            }

            return;
        }

        if (e.PropertyName is nameof(AppState.PillState)
            or nameof(AppState.SelectedMode)
            or nameof(AppState.CanRetryLastDictation)
            or nameof(AppState.IsRecording)
            or null)
        {
            Rebuild();
        }
    }

    private bool IsListeningCapturing()
    {
        if (!_appState.IsRecording)
        {
            return false;
        }

        double peak = 0.0;
        foreach (double level in _appState.WaveformLevels)
        {
            if (level > peak)
            {
                peak = level;
            }
        }

        return peak > 0.14;
    }

    /// <summary>
    /// Rebuilds the pill content only when what it shows changes, so the live bars keep
    /// their state when recording toggles inside the same listening phase.
    /// </summary>
    private void Rebuild()
    {
        PillIndicatorState state = _appState.PillState;
        (PillIndicatorState, OutputMode, bool) signature = (state, _appState.SelectedMode, _appState.CanRetryLastDictation);
        if (_renderedSignature is { } rendered && rendered.Equals(signature))
        {
            return;
        }

        bool wasShowing = _renderedSignature is { } previous && !previous.Item1.IsResting;
        _renderedSignature = signature;
        if (wasShowing && !state.IsResting && SvaramMotion.AnimationsEnabled)
        {
            // Phase changes (listening, processing, done) cross-fade their content instead of snapping.
            _contentRow.OpacityTransition = null;
            _contentRow.Opacity = 0;
            DispatcherQueue.TryEnqueue(() =>
            {
                SvaramMotion.AnimateOpacity(_contentRow);
                _contentRow.Opacity = 1;
            });
        }

        _contentRow.Children.Clear();
        _listeningBars = null;

        if (state.IsResting)
        {
            _outerRim.Visibility = Visibility.Collapsed;
            return;
        }

        _outerRim.Visibility = Visibility.Visible;

        if (state.IsListening)
        {
            _innerCapsule.Padding = new Thickness(6, 6, 6, 6);
            _contentRow.Spacing = SvaramDesignResources.SpaceMd;

            _contentRow.Children.Add(BuildCloseButton());

            StackPanel centerMeter = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = SvaramDesignResources.SpaceSm,
                VerticalAlignment = VerticalAlignment.Center,
            };
            centerMeter.Children.Add(new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = SvaramDesignResources.ResolveBrush(this, "SvAccentBaseBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            });

            _listeningBars = new AcousticLiveBars(
                barCount: 6,
                barWidth: 3,
                barSpacing: 3,
                maxHeight: 16,
                restingHeight: 4,
                highlightIndex: 4,
                onSurface: false);
            _listeningBars.Update(_appState.WaveformLevels, IsListeningCapturing());
            centerMeter.Children.Add(_listeningBars);
            _contentRow.Children.Add(centerMeter);

            _contentRow.Children.Add(BuildDoneButton());
            return;
        }

        _innerCapsule.Padding = new Thickness(SvaramDesignResources.SpaceMd, 6, SvaramDesignResources.SpaceMd, 6);
        _contentRow.Spacing = SvaramDesignResources.SpaceSm;

        if (state.IsProcessing)
        {
            string label = DisplayLabel(string.IsNullOrWhiteSpace(state.Message)
                ? _appState.SelectedMode.GetProcessingStatusText()
                : state.Message);
            _contentRow.Children.Add(new ProgressRing
            {
                Width = 12,
                Height = 12,
                IsActive = true,
                Foreground = SvaramDesignResources.ResolveBrush(this, "SvHudTextBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            });
            _contentRow.Children.Add(CreatePillText(label));
            _contentRow.Children.Add(BuildCloseButton());
            return;
        }

        if (state.IsCompleted)
        {
            bool isNoSpeech = state.Message.Contains("No speech", StringComparison.OrdinalIgnoreCase)
                || state.Message.Contains("Too short", StringComparison.OrdinalIgnoreCase)
                || state.Message.Contains("Didn't catch", StringComparison.OrdinalIgnoreCase);
            string label = DisplayLabel(string.IsNullOrWhiteSpace(state.Message)
                ? _appState.SelectedMode.GetCompletedStatusText()
                : state.Message);

            _contentRow.Children.Add(new SvaramIcon(
                isNoSpeech ? "waveform" : "check",
                size: 12,
                strokeWidth: 2.0,
                brushKey: isNoSpeech ? "SvHudTextMutedBrush" : "SvHudSuccessBrush"));
            _contentRow.Children.Add(CreatePillText(label));
            _contentRow.Children.Add(BuildCloseButton());
            return;
        }

        string errMsg = DisplayLabel(string.IsNullOrWhiteSpace(state.Message)
            ? "Connection unavailable"
            : state.Message);
        _contentRow.Children.Add(new SvaramIcon(
            "alert",
            size: 12,
            strokeWidth: 2.0,
            brushKey: "SvHudErrorBrush"));
        _contentRow.Children.Add(CreatePillText(errMsg));

        if (_appState.CanRetryLastDictation)
        {
            _contentRow.Children.Add(SvaramUiControls.CreateButton(
                "Retry",
                iconName: "retry",
                tone: SvaramButtonTone.Hud,
                height: ActionButtonSize,
                cornerRadius: ActionButtonSize / 2.0,
                horizontalPadding: SvaramDesignResources.SpaceSm,
                tooltip: "Send the same recording again",
                onClick: _appState.RetryLastFailedDictation));
        }

        _contentRow.Children.Add(BuildCloseButton());
    }

    private TextBlock CreatePillText(string text)
    {
        TextBlock block = SvaramDesignResources.CreateTextBlock(text, SvaramTextRole.Control, this, "SvHudTextBrush");
        block.VerticalAlignment = VerticalAlignment.Center;
        return block;
    }

    private Button BuildCloseButton() =>
        SvaramUiControls.CreateIconButton(
            "close",
            size: ActionButtonSize,
            iconSize: CloseIconSize,
            strokeWidth: 2.2,
            tone: SvaramButtonTone.Hud,
            circular: true,
            brushKey: "SvHudTextBrush",
            tooltip: "Cancel dictation",
            onClick: _appState.CancelVoiceSession);

    private Button BuildDoneButton() =>
        SvaramUiControls.CreateIconButton(
            "check",
            size: ActionButtonSize,
            iconSize: DoneIconSize,
            strokeWidth: 2.2,
            tone: SvaramButtonTone.Capture,
            circular: true,
            brushKey: "SvTextOnAccentBrush",
            tooltip: "Finish speaking and paste",
            onClick: _appState.FinishVoiceSession);
}
