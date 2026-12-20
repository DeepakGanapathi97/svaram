using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Components;
using Svaram.Design;
using Svaram.Models;
using Svaram.State;

namespace Svaram.Features;

/// <summary>
/// Interactive inline hotkey recorder pill with physical keycaps, live capture preview,
/// clear button, validation feedback, and clickable suggested preset chips.
/// </summary>
public sealed class ShortcutRecorderControl : UserControl
{
    private readonly AppState _appState;
    private readonly bool _compact;
    private readonly StackPanel _root;
    private readonly StackPanel _pillRow;
    private readonly Button _recorderButton;
    private readonly Border _recorderChrome;
    private readonly Grid _recorderGrid;
    private readonly StackPanel _keycapContent;
    private readonly StackPanel _trailingStatus;
    private readonly Button _resetButton;
    private readonly Grid _errorRow;
    private readonly TextBlock _errorText;
    private readonly StackPanel _suggestionsRow;
    private Ellipse? _recordingDot;
    private UIElement? _rootPointerHost;
    private PointerEventHandler? _outsidePointerHandler;

    /// <summary>Initializes a new <see cref="ShortcutRecorderControl"/> bound to <paramref name="appState"/>.</summary>
    public ShortcutRecorderControl(AppState appState, bool compact = false)
    {
        _appState = appState ?? throw new ArgumentNullException(nameof(appState));
        _compact = compact;

        _root = new StackPanel
        {
            Spacing = compact ? 6 : SvaramDesignResources.SpaceSm,
            HorizontalAlignment = compact ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
        };

        _keycapContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _trailingStatus = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        _recorderGrid = new Grid
        {
            ColumnSpacing = compact ? SvaramDesignResources.SpaceSm : SvaramDesignResources.SpaceMd,
        };
        _recorderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _recorderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_keycapContent, 0);
        _recorderGrid.Children.Add(_keycapContent);
        Grid.SetColumn(_trailingStatus, 1);
        _recorderGrid.Children.Add(_trailingStatus);

        _recorderChrome = new Border
        {
            MinHeight = compact ? 34 : 38,
            Padding = new Thickness(
                SvaramDesignResources.SpaceMd,
                6,
                SvaramDesignResources.SpaceMd,
                6),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            BorderThickness = new Thickness(1),
            Child = _recorderGrid,
        };

        _recorderButton = new Button
        {
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = compact ? 222 : 0,
            MinHeight = 0,
            HorizontalAlignment = compact ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Content = _recorderChrome,
        };
        SvaramUiControls.StripNativeButtonChrome(_recorderButton, SvaramDesignResources.RadiusCompact);

        bool hovered = false;
        _recorderButton.PointerEntered += (_, _) =>
        {
            hovered = true;
            UpdateChromeVisuals(hovered);
        };
        _recorderButton.PointerExited += (_, _) =>
        {
            hovered = false;
            UpdateChromeVisuals(hovered);
        };
        _recorderButton.Click += (_, _) =>
        {
            if (_appState.IsRecordingShortcut)
            {
                _appState.CancelShortcutRecording();
            }
            else
            {
                _appState.BeginShortcutRecording();
            }
        };
        SvaramMotion.AttachPressSpring(_recorderButton, _recorderChrome, pressedScale: 0.985f);
        ToolTipService.SetToolTip(_recorderButton, "Click to press any key or chord for dictation");

        _resetButton = SvaramUiControls.CreateIconButton(
            "close",
            size: compact ? 28 : 32,
            iconSize: SvaramDesignResources.IconSmall,
            tone: SvaramButtonTone.Surface,
            circular: false,
            tooltip: "Reset to preset shortcut",
            onClick: _appState.ClearCustomHotkey);

        _pillRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = compact ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _pillRow.Children.Add(_recorderButton);
        _pillRow.Children.Add(_resetButton);

        if (!compact)
        {
            Grid pillGrid = new() { ColumnSpacing = 6 };
            pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _pillRow.Children.Clear();
            Grid.SetColumn(_recorderButton, 0);
            pillGrid.Children.Add(_recorderButton);
            Grid.SetColumn(_resetButton, 1);
            pillGrid.Children.Add(_resetButton);
            _root.Children.Add(pillGrid);
        }
        else
        {
            _root.Children.Add(_pillRow);
        }

        _errorRow = new Grid
        {
            ColumnSpacing = 6,
            Visibility = Visibility.Collapsed,
        };
        _errorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _errorRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        SvaramIcon alertIcon = new("circle.alert", size: 13, brushKey: "SvStatusErrorInkBrush")
        {
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0),
        };
        Grid.SetColumn(alertIcon, 0);
        _errorRow.Children.Add(alertIcon);
        _errorText = SvaramDesignResources.CreateTextBlock(
            string.Empty,
            SvaramTextRole.Caption,
            this,
            "SvStatusErrorInkBrush",
            wrap: true);
        Grid.SetColumn(_errorText, 1);
        _errorRow.Children.Add(_errorText);
        _root.Children.Add(_errorRow);

        _suggestionsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = compact ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _root.Children.Add(_suggestionsRow);

        Content = _root;

        _appState.PropertyChanged += OnAppStatePropertyChanged;
        SvaramUiControls.RegisterThemeUpdater(this, Refresh);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        Refresh();
    }

    /// <summary>Gets or sets the control to monitor for outside clicks while shortcut capture is active.</summary>
    public bool ShowSuggestionsRow { get; set; } = true;

    /// <summary>Detaches <see cref="AppState"/> and root pointer subscriptions.</summary>
    public void Detach()
    {
        _appState.PropertyChanged -= OnAppStatePropertyChanged;
        DetachOutsidePointerWatcher();
        if (_recordingDot is not null)
        {
            SvaramMotion.SetBreathingPulse(_recordingDot, false);
        }
    }

    /// <summary>Updates all child visuals to match current <see cref="AppState"/> hotkey state and theme.</summary>
    public void Refresh()
    {
        UpdateChromeVisuals(isHovered: false);
        RebuildKeycapContent();
        RebuildTrailingStatus();
        RebuildSuggestions();

        _resetButton.Visibility = _appState.IsUsingCustomHotkey && !_appState.IsRecordingShortcut
            ? Visibility.Visible
            : Visibility.Collapsed;

        string? err = _appState.ShortcutRecordingError;
        if (!string.IsNullOrWhiteSpace(err))
        {
            _errorText.Text = err;
            _errorText.Foreground = SvaramDesignResources.ResolveBrush(this, "SvStatusErrorInkBrush");
            _errorRow.Visibility = Visibility.Visible;
        }
        else
        {
            _errorRow.Visibility = Visibility.Collapsed;
        }

        _suggestionsRow.Visibility = ShowSuggestionsRow ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => AttachOutsidePointerWatcher();

    private void OnUnloaded(object sender, RoutedEventArgs e) => DetachOutsidePointerWatcher();

    private void AttachOutsidePointerWatcher()
    {
        DetachOutsidePointerWatcher();
        if (XamlRoot?.Content is not UIElement rootContent)
        {
            return;
        }

        _outsidePointerHandler ??= OnRootPointerPressed;
        _rootPointerHost = rootContent;
        _rootPointerHost.AddHandler(UIElement.PointerPressedEvent, _outsidePointerHandler, handledEventsToo: true);
    }

    private void DetachOutsidePointerWatcher()
    {
        if (_rootPointerHost is not null && _outsidePointerHandler is not null)
        {
            _rootPointerHost.RemoveHandler(UIElement.PointerPressedEvent, _outsidePointerHandler);
            _rootPointerHost = null;
        }
    }

    private void OnRootPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!_appState.IsRecordingShortcut)
        {
            return;
        }

        try
        {
            PointerPoint pt = e.GetCurrentPoint(_recorderButton);
            double x = pt.Position.X;
            double y = pt.Position.Y;
            if (x >= 0 && y >= 0 && x <= _recorderButton.ActualWidth && y <= _recorderButton.ActualHeight)
            {
                return;
            }
        }
        catch
        {
        }

        _appState.CancelShortcutRecording();
    }

    private void OnAppStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.SelectedHotkey)
            or nameof(AppState.CustomHotkey)
            or nameof(AppState.IsUsingCustomHotkey)
            or nameof(AppState.ActiveHotkeyDisplayName)
            or nameof(AppState.ActiveHotkeyPillBadge)
            or nameof(AppState.ActiveHotkeyKeyCapLabels)
            or nameof(AppState.IsRecordingShortcut)
            or nameof(AppState.ShortcutRecordingLiveKeys)
            or nameof(AppState.ShortcutRecordingError)
            or nameof(AppState.ShortcutSavedFeedback)
            or null)
        {
            Refresh();
        }
    }

    private void UpdateChromeVisuals(bool isHovered)
    {
        bool recording = _appState.IsRecordingShortcut;
        if (recording)
        {
            _recorderChrome.Background = SvaramDesignResources.ResolveBrush(this, "SvAccentWashBrush");
            _recorderChrome.BorderBrush = SvaramDesignResources.ResolveBrush(this, "SvAccentStrongBrush");
            _recorderChrome.BorderThickness = new Thickness(1.5);
        }
        else
        {
            _recorderChrome.Background = SvaramDesignResources.ResolveBrush(
                this,
                isHovered ? "SvBgRaisedBrush" : "SvBgInsetBrush");
            _recorderChrome.BorderBrush = SvaramDesignResources.ResolveBrush(
                this,
                isHovered ? "SvAccentRingBrush" : "SvBorderStrongBrush");
            _recorderChrome.BorderThickness = new Thickness(1);
        }
    }

    private void RebuildKeycapContent()
    {
        if (_recordingDot is not null)
        {
            SvaramMotion.SetBreathingPulse(_recordingDot, false);
            _recordingDot = null;
        }

        _keycapContent.Children.Clear();

        if (_appState.IsRecordingShortcut)
        {
            _recordingDot = new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = SvaramDesignResources.ResolveBrush(this, "SvAccentBaseBrush"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            _keycapContent.Children.Add(_recordingDot);
            SvaramMotion.SetBreathingPulse(_recordingDot, true);

            IReadOnlyList<string> live = _appState.ShortcutRecordingLiveKeys;
            if (live.Count > 0)
            {
                AddKeycaps(_keycapContent, live, accented: true);
            }
            else
            {
                _keycapContent.Children.Add(SvaramDesignResources.CreateTextBlock(
                    _compact ? "Press key or chord" : "Press a key or combination",
                    SvaramTextRole.ControlStrong,
                    this,
                    "SvAccentInkBrush"));
            }

            return;
        }

        AddKeycaps(_keycapContent, _appState.ActiveHotkeyKeyCapLabels, accented: false);
    }

    private void RebuildTrailingStatus()
    {
        _trailingStatus.Children.Clear();

        if (_appState.IsRecordingShortcut)
        {
            _trailingStatus.Children.Add(SvaramDesignResources.CreateTextBlock(
                "Esc",
                SvaramTextRole.Caption,
                this,
                "SvAccentInkBrush"));
            return;
        }

        if (_appState.ShortcutSavedFeedback)
        {
            _trailingStatus.Children.Add(new SvaramIcon(
                "check",
                size: 13,
                strokeWidth: 2.0,
                brushKey: "SvStatusSuccessInkBrush"));
            _trailingStatus.Children.Add(SvaramDesignResources.CreateTextBlock(
                "Saved",
                SvaramTextRole.CaptionStrong,
                this,
                "SvStatusSuccessInkBrush"));
            return;
        }

        _trailingStatus.Children.Add(new SvaramIcon(
            "keyboard",
            size: 13,
            brushKey: "SvTextMutedBrush"));
        if (!_compact)
        {
            _trailingStatus.Children.Add(SvaramDesignResources.CreateTextBlock(
                "Click to record",
                SvaramTextRole.Caption,
                this,
                "SvTextMutedBrush"));
        }
    }

    private void RebuildSuggestions()
    {
        _suggestionsRow.Children.Clear();
        if (!ShowSuggestionsRow)
        {
            return;
        }

        _suggestionsRow.Children.Add(SvaramDesignResources.CreateTextBlock(
            "Suggested",
            SvaramTextRole.Caption,
            this,
            "SvTextMutedBrush"));

        foreach (HotkeyOption option in HotkeyOptionExtensions.AllCases)
        {
            HotkeyOption captured = option;
            bool isSelectedPreset = !_appState.IsUsingCustomHotkey && _appState.SelectedHotkey == option;
            Button chip = SvaramUiControls.CreateButton(
                option.GetPillBadge(),
                tone: isSelectedPreset ? SvaramButtonTone.Raised : SvaramButtonTone.Text,
                height: 24,
                cornerRadius: 6,
                horizontalPadding: SvaramDesignResources.SpaceSm,
                foregroundBrushKey: isSelectedPreset ? "SvTextPrimaryBrush" : "SvTextSecondaryBrush",
                tooltip: $"Use {option.GetDisplayName()}",
                onClick: () =>
                {
                    _appState.CancelShortcutRecording();
                    _appState.SelectedHotkey = captured;
                });
            _suggestionsRow.Children.Add(chip);
        }
    }

    private void AddKeycaps(StackPanel container, IReadOnlyList<string> labels, bool accented)
    {
        for (int i = 0; i < labels.Count; i++)
        {
            if (i > 0)
            {
                container.Children.Add(SvaramDesignResources.CreateTextBlock(
                    "+",
                    SvaramTextRole.Caption,
                    this,
                    accented ? "SvAccentInkBrush" : "SvTextMutedBrush"));
            }

            Border cap = CreateCompactKeycap(labels[i], accented);
            container.Children.Add(cap);
        }
    }

    private Border CreateCompactKeycap(string label, bool accented)
    {
        TextBlock text = SvaramDesignResources.CreateTextBlock(
            label,
            SvaramTextRole.ControlStrong,
            this,
            accented ? "SvAccentInkBrush" : "SvTextPrimaryBrush",
            tabularDigits: true);

        return new Border
        {
            Height = 22,
            Padding = new Thickness(7, 0, 7, 0),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusMicro),
            BorderThickness = new Thickness(1),
            Background = SvaramDesignResources.ResolveBrush(this, accented ? "SvAccentWashStrongBrush" : "SvBgSurfaceBrush"),
            BorderBrush = SvaramDesignResources.ResolveBrush(this, accented ? "SvAccentStrongBrush" : "SvBorderStrongBrush"),
            VerticalAlignment = VerticalAlignment.Center,
            Child = text,
        };
    }
}
