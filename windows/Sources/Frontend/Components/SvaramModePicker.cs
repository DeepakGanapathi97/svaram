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

    private OutputMode _selectedMode = OutputMode.SmartContextual;
    private string? _selectedPresetId;
    private bool _isDisabled;
    private bool _stackStyleRow;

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
        };

        _modeTrack = SvaramUiControls.CreateSegmentedTrack(out _modeTrackPanel);
        Content = _container;

        SvaramUiControls.RegisterThemeUpdater(this, Rebuild);
        Rebuild();
    }

    /// <summary>Updates the picker selection, active preset id (pass null to hide the Style menu), disabled state, and wrapping.</summary>
    public void Update(
        OutputMode selectedMode,
        string? selectedPresetId = null,
        bool disabled = false,
        bool stackStyleRow = false)
    {
        _selectedMode = selectedMode;
        _selectedPresetId = selectedPresetId;
        _isDisabled = disabled;
        _stackStyleRow = stackStyleRow;
        Rebuild();
    }

    private void Rebuild()
    {
        _container.Children.Clear();
        _modeTrackPanel.Children.Clear();
        _container.Orientation = _stackStyleRow ? Orientation.Vertical : Orientation.Horizontal;
        _container.HorizontalAlignment = HorizontalAlignment.Left;
        _container.VerticalAlignment = _stackStyleRow ? VerticalAlignment.Top : VerticalAlignment.Center;

        foreach (OutputMode mode in OutputModeExtensions.PrimaryPickerModes)
        {
            bool selected = _selectedMode == mode;
            Button btn = SvaramUiControls.CreateSegmentButton(
                mode.GetShortLabel(),
                mode.GetSvaramIconName(),
                selected,
                () =>
                {
                    if (!_isDisabled)
                    {
                        ModeSelected?.Invoke(mode);
                    }
                });
            btn.IsEnabled = !_isDisabled;
            ToolTipService.SetToolTip(btn, mode.GetPickerDescription());
            _modeTrackPanel.Children.Add(btn);
        }

        _modeTrackPanel.Children.Add(BuildMoreMenuButton());
        _container.Children.Add(_modeTrack);

        if (_selectedPresetId is not null && ModeStylePreset.PresetsFor(_selectedMode).Count > 1)
        {
            _container.Children.Add(BuildStyleMenuButton());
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
        button.Resources["ButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBorderThickness"] = new Thickness(0);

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
        button.Content = chrome;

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

        string rawTitle = string.Equals(_selectedPresetId, "custom_template", StringComparison.Ordinal)
            ? "Custom"
            : (current?.Title ?? "Style");
        string styleLabel = ModeStylePreset.ShortTitle(rawTitle);
        if (styleLabel.Length == 0)
        {
            styleLabel = "Style";
        }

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
        if (!string.Equals(rawTitle, styleLabel, StringComparison.Ordinal))
        {
            ToolTipService.SetToolTip(button, rawTitle);
        }
        button.Resources["ButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBorderThickness"] = new Thickness(0);

        StackPanel stack = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        stack.Children.Add(SvaramDesignResources.CreateTextBlock("Style", SvaramTextRole.Control, this, "SvTextMutedBrush"));
        TextBlock labelBlock = SvaramDesignResources.CreateTextBlock(styleLabel, SvaramTextRole.ControlStrong, this, "SvTextPrimaryBrush");
        labelBlock.MaxWidth = _stackStyleRow ? 360 : 185;
        labelBlock.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(labelBlock);
        if (hasMultiple)
        {
            stack.Children.Add(new SvaramIcon("chevron.down", size: 12, brushKey: "SvTextSecondaryBrush"));
        }

        button.Content = new Border
        {
            Height = 32,
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceMd, 0),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            Background = SvaramDesignResources.ResolveBrush(this, "SvBgSurfaceBrush"),
            BorderBrush = SvaramDesignResources.ResolveBrush(this, "SvBorderStrongBrush"),
            BorderThickness = new Thickness(1),
            Child = stack,
        };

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
