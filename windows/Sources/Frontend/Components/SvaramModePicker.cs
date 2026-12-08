using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Svaram.Design;
using Svaram.Models;

namespace Svaram.Components;

/// <summary>
/// Mode picker shared across Studio, Transcripts, and Preferences: Direct, Smart, Polish, and Prompt upfront,
/// Key Points, Formal, Short, and Long under <c>More</c>, and mode style presets in a <c>Style</c> menu.
/// </summary>
public sealed class SvaramModePicker : UserControl
{
    private readonly StackPanel _container;
    private readonly Border _modeTrack;
    private readonly StackPanel _modeTrackPanel;
    private readonly Dictionary<OutputMode, Button> _segmentButtons = new();

    private OutputMode _selectedMode = OutputMode.SmartContextual;
    private string? _selectedPresetId;
    private bool _isDisabled;
    private bool _stackStyleRow;
    private Button? _moreButton;
    private Button? _styleButton;
    private string? _menuSignature;

    /// <summary>Occurs when the user selects a primary or overflow <see cref="OutputMode"/>.</summary>
    public event Action<OutputMode>? ModeSelected;

    /// <summary>Occurs when the user picks a style preset inside the <c>Style</c> dropdown menu.</summary>
    public event Action<string>? PresetSelected;

    /// <summary>Initializes a new <see cref="SvaramModePicker"/> control.</summary>
    public SvaramModePicker()
    {
        _container = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = SvaramDesignResources.SpaceSm,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        _modeTrack = SvaramUiControls.CreateSegmentedTrack(out _modeTrackPanel);
        foreach (OutputMode mode in OutputModeExtensions.PrimaryPickerModes)
        {
            OutputMode captured = mode;
            Button btn = SvaramUiControls.CreateSegmentButton(
                mode.GetShortLabel(),
                mode.GetSvaramIconName(),
                isSelected: false,
                () =>
                {
                    if (!_isDisabled)
                    {
                        ModeSelected?.Invoke(captured);
                    }
                });
            ToolTipService.SetToolTip(btn, mode.GetPickerDescription());
            _segmentButtons[mode] = btn;
            _modeTrackPanel.Children.Add(btn);
        }

        _container.Children.Add(_modeTrack);
        Content = _container;

        SvaramUiControls.RegisterThemeUpdater(this, RefreshMenus);
        Apply(forceMenus: true);
    }

    /// <summary>Updates the picker selection, active preset id (pass null to hide the Style menu), disabled state, and wrapping.</summary>
    /// <remarks>Primary segments are kept alive and only change state, so focus, hover, and pointer capture survive updates.</remarks>
    public void Update(
        OutputMode selectedMode,
        string? selectedPresetId = null,
        bool disabled = false,
        bool stackStyleRow = false)
    {
        if (_selectedMode == selectedMode &&
            string.Equals(_selectedPresetId, selectedPresetId, StringComparison.Ordinal) &&
            _isDisabled == disabled &&
            _stackStyleRow == stackStyleRow)
        {
            return;
        }

        _selectedMode = selectedMode;
        _selectedPresetId = selectedPresetId;
        _isDisabled = disabled;
        _stackStyleRow = stackStyleRow;
        Apply(forceMenus: false);
    }

    /// <summary>
    /// Returns the width the picker needs to sit on one row (mode track plus Style menu), so the host
    /// can stack the Style menu under the modes when that row would collide with its neighbours.
    /// </summary>
    public double MeasureSingleRowWidth()
    {
        double total = 0;
        int count = 0;
        foreach (UIElement child in _container.Children)
        {
            if (child.Visibility != Visibility.Visible)
            {
                continue;
            }

            child.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            total += child.DesiredSize.Width;
            count++;
        }

        return total + (Math.Max(0, count - 1) * _container.Spacing);
    }

    private void Apply(bool forceMenus)
    {
        _container.Orientation = _stackStyleRow ? Orientation.Vertical : Orientation.Horizontal;
        _container.VerticalAlignment = _stackStyleRow ? VerticalAlignment.Top : VerticalAlignment.Center;

        foreach ((OutputMode mode, Button btn) in _segmentButtons)
        {
            SvaramUiControls.SetSegmentSelected(btn, _selectedMode == mode);
            btn.IsEnabled = !_isDisabled;
        }

        string signature = string.Join(
            '|',
            _selectedMode,
            _selectedPresetId ?? "-",
            _isDisabled,
            _stackStyleRow);
        if (forceMenus || !string.Equals(signature, _menuSignature, StringComparison.Ordinal))
        {
            _menuSignature = signature;
            RebuildMenus();
        }
    }

    private void RefreshMenus() => RebuildMenus();

    private void RebuildMenus()
    {
        if (_moreButton is not null)
        {
            _modeTrackPanel.Children.Remove(_moreButton);
        }

        _moreButton = BuildMoreMenuButton();
        _modeTrackPanel.Children.Add(_moreButton);

        if (_styleButton is not null)
        {
            _container.Children.Remove(_styleButton);
            _styleButton = null;
        }

        if (_selectedPresetId is not null)
        {
            _styleButton = BuildStyleMenuButton();
            _container.Children.Add(_styleButton);
        }
    }

    private Button BuildMoreMenuButton()
    {
        bool moreSelected = OutputModeExtensions.MorePickerModes.Contains(_selectedMode);
        string title = moreSelected ? _selectedMode.GetShortLabel() : "More";
        string icon = moreSelected ? _selectedMode.GetSvaramIconName() : "ellipsis";

        Button button = new()
        {
            IsEnabled = !_isDisabled,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact - 2),
        };
        SvaramUiControls.ApplyFlatChrome(button);

        StackPanel stack = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Brush fg = SvaramDesignResources.ResolveBrush(
            this,
            moreSelected ? "SvTextPrimaryBrush" : "SvTextSecondaryBrush");

        stack.Children.Add(new SvaramIcon(icon, size: SvaramDesignResources.IconSmall, explicitBrush: fg));
        stack.Children.Add(SvaramDesignResources.CreateTextBlock(
            title,
            moreSelected ? SvaramTextRole.ControlStrong : SvaramTextRole.Control,
            this,
            moreSelected ? "SvTextPrimaryBrush" : "SvTextSecondaryBrush"));
        stack.Children.Add(new SvaramIcon("chevron.down", size: 12, explicitBrush: fg));

        Border chrome = new()
        {
            Height = 28,
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceMd, 0),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact - 2),
            BorderThickness = new Thickness(1),
            Background = moreSelected
                ? SvaramDesignResources.ResolveBrush(this, "SvBgSurfaceBrush")
                : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderBrush = moreSelected
                ? SvaramDesignResources.ResolveBrush(this, "SvBorderHairlineBrush")
                : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Child = stack,
        };
        SvaramMotion.AnimateBackground(chrome);
        button.Content = chrome;
        SvaramUiControls.AttachInteractionStates(button, () =>
        {
            chrome.Opacity = button.IsEnabled ? 1.0 : SvaramUiControls.DisabledOpacity;
            if (!moreSelected)
            {
                chrome.Background = button.IsPointerOver && button.IsEnabled
                    ? SvaramDesignResources.ResolveBrush(button, "SvBgSurfaceBrush", opacity: 0.45)
                    : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            }
        });

        MenuFlyout flyout = new();
        foreach (OutputMode mode in OutputModeExtensions.MorePickerModes)
        {
            ToggleMenuFlyoutItem item = new()
            {
                Text = mode.GetTitle(),
                IsChecked = _selectedMode == mode,
            };
            OutputMode captured = mode;
            item.Click += (_, _) => ModeSelected?.Invoke(captured);
            flyout.Items.Add(item);
        }

        button.Flyout = flyout;
        return button;
    }

    private Button BuildStyleMenuButton()
    {
        IReadOnlyList<ModeStylePreset> presets = ModeStylePreset.PresetsFor(_selectedMode);
        bool hasMultiple = presets.Count > 1;
        ModeStylePreset? current = presets.FirstOrDefault(p => string.Equals(p.Id, _selectedPresetId, StringComparison.Ordinal))
            ?? (presets.Count > 0 ? presets[0] : null);

        string styleLabel = string.Equals(_selectedPresetId, "custom_template", StringComparison.Ordinal)
            ? "Custom"
            : (current?.Title ?? "Style");

        Button button = new()
        {
            IsEnabled = !_isDisabled && hasMultiple,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            Opacity = hasMultiple ? 1.0 : 0.65,
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
        };
        SvaramUiControls.ApplyFlatChrome(button);

        StackPanel stack = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        stack.Children.Add(SvaramDesignResources.CreateTextBlock("Style:", SvaramTextRole.Control, this, "SvTextMutedBrush"));
        TextBlock labelBlock = SvaramDesignResources.CreateTextBlock(styleLabel, SvaramTextRole.ControlStrong, this, "SvTextPrimaryBrush");
        labelBlock.MaxWidth = _stackStyleRow ? 360 : 210;
        labelBlock.TextTrimming = TextTrimming.CharacterEllipsis;
        ToolTipService.SetToolTip(button, styleLabel);
        stack.Children.Add(labelBlock);
        if (hasMultiple)
        {
            stack.Children.Add(new SvaramIcon("chevron.down", size: 12, brushKey: "SvTextSecondaryBrush"));
        }

        Border styleChrome = new()
        {
            Height = 32,
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceMd, 0),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            Background = SvaramDesignResources.ResolveBrush(this, "SvBgSurfaceBrush"),
            BorderBrush = SvaramDesignResources.ResolveBrush(this, "SvBorderStrongBrush"),
            BorderThickness = new Thickness(1),
            Child = stack,
        };
        SvaramMotion.AnimateBackground(styleChrome);
        button.Content = styleChrome;
        SvaramUiControls.AttachInteractionStates(button, () =>
            styleChrome.Background = button.IsPointerOver && button.IsEnabled
                ? SvaramUiControls.BlendBrush(button, "SvBgSurfaceBrush", "SvTextPrimaryBrush", 0.05)
                : SvaramDesignResources.ResolveBrush(button, "SvBgSurfaceBrush"));

        if (hasMultiple)
        {
            MenuFlyout flyout = new();
            foreach (ModeStylePreset preset in presets)
            {
                ToggleMenuFlyoutItem item = new()
                {
                    Text = preset.Title,
                    IsChecked = string.Equals(_selectedPresetId, preset.Id, StringComparison.Ordinal),
                };
                string capturedId = preset.Id;
                item.Click += (_, _) => PresetSelected?.Invoke(capturedId);
                flyout.Items.Add(item);
            }

            button.Flyout = flyout;
        }

        return button;
    }
}
