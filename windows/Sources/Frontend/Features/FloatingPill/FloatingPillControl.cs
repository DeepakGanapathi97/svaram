using System.ComponentModel;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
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
    private const float CapsuleCornerRadius = 18f;
    private const float ShadowBlurRadius = 16f;
    private const float ShadowOffsetY = 3f;
    private const float ShadowOpacity = 0.50f;
    private const float EntranceScale = 0.96f;

    private readonly AppState _appState;
    private readonly Grid _capsuleContainer;
    private readonly Grid _shadowHost;
    private readonly Border _outerRim;
    private readonly Border _innerCapsule;
    private readonly StackPanel _contentRow;
    private AcousticLiveBars? _listeningBars;

    private SpriteVisual? _shadowVisual;
    private CompositionRoundedRectangleGeometry? _shadowMaskGeometry;
    private ShapeVisual? _shadowMaskVisual;
    private CompositionVisualSurface? _shadowMaskSurface;

    private DispatcherQueueTimer? _hideTimer;
    private RoutedEventHandler? _pendingLoadedHandler;
    private int _showGeneration;
    private int _hideGeneration;
    private bool _preparedForShow;
    private bool _isAnimatingOut;

    /// <summary>Initializes a new <see cref="FloatingPillControl"/> bound to <paramref name="appState"/>.</summary>
    public FloatingPillControl(AppState appState)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));

        RequestedTheme = ElementTheme.Dark;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;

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
            CornerRadius = new CornerRadius(CapsuleCornerRadius),
            BorderThickness = new Thickness(1),
            BorderBrush = SvaramDesignResources.ResolveBrush(this, "SvHudBorderStrongBrush"),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = _innerCapsule,
        };

        _shadowHost = new Grid
        {
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _shadowHost.SizeChanged += (_, e) => UpdateShadowSize(e.NewSize.Width, e.NewSize.Height);

        _capsuleContainer = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _capsuleContainer.Children.Add(_shadowHost);
        _capsuleContainer.Children.Add(_outerRim);
        _capsuleContainer.SizeChanged += (_, e) =>
            _capsuleContainer.CenterPoint = new Vector3((float)(e.NewSize.Width / 2.0), (float)(e.NewSize.Height / 2.0), 0f);

        SvaramMotion.AnimateOpacity(_contentRow);

        Content = _capsuleContainer;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        Rebuild();
    }

    /// <summary>Elevation of the capsule's shadow, in DIPs.</summary>
    public const float ShadowElevation = 16f;

    /// <summary>Extra room the hosting window reserves around the capsule so the shadow is not clipped, in DIPs.</summary>
    public const int ShadowMargin = 24;

    /// <summary>Ensures the pill visual tree matches the current <see cref="AppState"/> before measuring.</summary>
    public void SyncState() => Rebuild();

    /// <summary>
    /// Prepares the capsule's initial opacity and scale before the host window becomes visible,
    /// avoiding a flash or empty box before the entrance transition begins.
    /// </summary>
    public void PrepareForShow()
    {
        CancelPendingHide();
        DetachPendingLoadedHandler();
        unchecked
        {
            _showGeneration++;
        }

        _isAnimatingOut = false;
        _preparedForShow = true;
        _capsuleContainer.OpacityTransition = null;
        _capsuleContainer.ScaleTransition = null;
        _capsuleContainer.Visibility = Visibility.Visible;

        if (SvaramMotion.AnimationsEnabled)
        {
            _capsuleContainer.Opacity = 0;
            _capsuleContainer.Scale = new Vector3(EntranceScale, EntranceScale, 1f);
        }
        else
        {
            _capsuleContainer.Opacity = 1;
            _capsuleContainer.Scale = Vector3.One;
        }
    }

    /// <summary>Fades and scales the capsule in from <c>0.96</c> over <see cref="SvaramMotion.Standard"/>.</summary>
    public void AnimateIn()
    {
        CancelPendingHide();
        DetachPendingLoadedHandler();

        bool alreadyPrepared = _preparedForShow;
        _preparedForShow = false;
        _capsuleContainer.Visibility = Visibility.Visible;

        if (!SvaramMotion.AnimationsEnabled)
        {
            _isAnimatingOut = false;
            _capsuleContainer.OpacityTransition = null;
            _capsuleContainer.ScaleTransition = null;
            _capsuleContainer.Opacity = 1;
            _capsuleContainer.Scale = Vector3.One;
            return;
        }

        if (!alreadyPrepared && !_isAnimatingOut)
        {
            _capsuleContainer.OpacityTransition = null;
            _capsuleContainer.ScaleTransition = null;
            _capsuleContainer.Opacity = 0;
            _capsuleContainer.Scale = new Vector3(EntranceScale, EntranceScale, 1f);
        }

        _isAnimatingOut = false;
        int showGen = unchecked(++_showGeneration);

        void StartEntrance()
        {
            if (showGen != _showGeneration || _capsuleContainer.Visibility != Visibility.Visible)
            {
                return;
            }

            SvaramMotion.AnimateOpacity(_capsuleContainer, SvaramMotion.Standard);
            SvaramMotion.AnimateScale(_capsuleContainer, SvaramMotion.Standard);
            _capsuleContainer.Opacity = 1;
            _capsuleContainer.Scale = Vector3.One;
        }

        if (_capsuleContainer.IsLoaded)
        {
            DispatcherQueue.TryEnqueue(StartEntrance);
            return;
        }

        _pendingLoadedHandler = (_, _) =>
        {
            DetachPendingLoadedHandler();
            if (showGen == _showGeneration)
            {
                DispatcherQueue.TryEnqueue(StartEntrance);
            }
        };
        _capsuleContainer.Loaded += _pendingLoadedHandler;
    }

    /// <summary>
    /// Fades the capsule out over <see cref="SvaramMotion.Fast"/> and then runs <paramref name="completed"/>,
    /// which hides the window. Runs it at once when animation effects are off.
    /// </summary>
    public void AnimateOut(Action completed)
    {
        ArgumentNullException.ThrowIfNull(completed);
        _preparedForShow = false;
        DetachPendingLoadedHandler();
        unchecked
        {
            _showGeneration++;
        }

        CancelPendingHide();

        if (!SvaramMotion.AnimationsEnabled)
        {
            _isAnimatingOut = false;
            _capsuleContainer.OpacityTransition = null;
            _capsuleContainer.ScaleTransition = null;
            _capsuleContainer.Opacity = 0;
            completed();
            return;
        }

        _isAnimatingOut = true;
        int hideGen = _hideGeneration;

        SvaramMotion.AnimateOpacity(_capsuleContainer, SvaramMotion.Fast);
        SvaramMotion.AnimateScale(_capsuleContainer, SvaramMotion.Fast);
        _capsuleContainer.Opacity = 0;
        _capsuleContainer.Scale = new Vector3(EntranceScale, EntranceScale, 1f);

        DispatcherQueueTimer timer = DispatcherQueue.CreateTimer();
        timer.Interval = SvaramMotion.Fast;
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (ReferenceEquals(_hideTimer, timer))
            {
                _hideTimer = null;
            }

            if (hideGen != _hideGeneration)
            {
                return;
            }

            _isAnimatingOut = false;
            completed();
        };
        _hideTimer = timer;
        timer.Start();
    }

    /// <summary>Collapses and clears hidden pill visuals once the host window has been hidden.</summary>
    public void HideImmediate()
    {
        CancelPendingHide();
        DetachPendingLoadedHandler();
        unchecked
        {
            _showGeneration++;
        }

        _preparedForShow = false;
        _isAnimatingOut = false;
        _capsuleContainer.OpacityTransition = null;
        _capsuleContainer.ScaleTransition = null;
        _capsuleContainer.Visibility = Visibility.Collapsed;
        _contentRow.Children.Clear();
        _listeningBars = null;
        _renderedSignature = null;
    }

    /// <summary>Detaches event subscriptions from <see cref="AppState"/> and stops pending animations.</summary>
    public void Detach()
    {
        CancelPendingHide();
        DetachPendingLoadedHandler();
        unchecked
        {
            _showGeneration++;
        }

        _appState.PropertyChanged -= OnAppStatePropertyChanged;
    }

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

    private void CancelPendingHide()
    {
        unchecked
        {
            _hideGeneration++;
        }

        if (_hideTimer is not null)
        {
            _hideTimer.Stop();
            _hideTimer = null;
        }
    }

    private void DetachPendingLoadedHandler()
    {
        if (_pendingLoadedHandler is not null)
        {
            _capsuleContainer.Loaded -= _pendingLoadedHandler;
            _pendingLoadedHandler = null;
        }
    }

    private void UpdateShadowSize(double width, double height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (_shadowVisual is null)
        {
            Compositor compositor = ElementCompositionPreview.GetElementVisual(_shadowHost).Compositor;
            _shadowMaskGeometry = compositor.CreateRoundedRectangleGeometry();
            _shadowMaskGeometry.CornerRadius = new Vector2(CapsuleCornerRadius, CapsuleCornerRadius);

            CompositionSpriteShape maskShape = compositor.CreateSpriteShape(_shadowMaskGeometry);
            maskShape.FillBrush = compositor.CreateColorBrush(Microsoft.UI.Colors.Black);

            _shadowMaskVisual = compositor.CreateShapeVisual();
            _shadowMaskVisual.Shapes.Add(maskShape);

            _shadowMaskSurface = compositor.CreateVisualSurface();
            _shadowMaskSurface.SourceVisual = _shadowMaskVisual;

            // DropShadow renders directly onto the transparent DWM composition surface without needing
            // an opaque ThemeShadow receiver behind the capsule.
            DropShadow shadow = compositor.CreateDropShadow();
            shadow.BlurRadius = ShadowBlurRadius;
            shadow.Offset = new Vector3(0f, ShadowOffsetY, 0f);
            shadow.Color = Microsoft.UI.Colors.Black;
            shadow.Opacity = ShadowOpacity;
            shadow.Mask = compositor.CreateSurfaceBrush(_shadowMaskSurface);

            _shadowVisual = compositor.CreateSpriteVisual();
            _shadowVisual.Shadow = shadow;
            ElementCompositionPreview.SetElementChildVisual(_shadowHost, _shadowVisual);
        }

        Vector2 size = new((float)width, (float)height);
        _shadowMaskGeometry!.Size = size;
        _shadowMaskVisual!.Size = size;
        _shadowMaskSurface!.SourceSize = size;
        _shadowVisual.Size = size;
    }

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

        if (state.IsResting)
        {
            // Keep the last visible capsule rendered during AnimateOut so the fade-out animates
            // actual content rather than snapping to empty before the window hides.
            if (wasShowing && _capsuleContainer.Visibility == Visibility.Visible)
            {
                return;
            }

            _contentRow.Children.Clear();
            _listeningBars = null;
            _capsuleContainer.Visibility = Visibility.Collapsed;
            return;
        }

        if (wasShowing && SvaramMotion.AnimationsEnabled)
        {
            // Phase changes (listening, processing, done) cross-fade their content instead of snapping.
            _contentRow.OpacityTransition = null;
            _contentRow.Opacity = 0;
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_renderedSignature is { } current && !current.Item1.IsResting)
                {
                    SvaramMotion.AnimateOpacity(_contentRow);
                    _contentRow.Opacity = 1;
                }
            });
        }

        _contentRow.Children.Clear();
        _listeningBars = null;
        _capsuleContainer.Visibility = Visibility.Visible;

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
