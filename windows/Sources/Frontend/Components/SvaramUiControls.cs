using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Svaram.Design;

namespace Svaram.Components;

/// <summary>Visual tone variants for Svaram WinUI buttons.</summary>
public enum SvaramButtonTone
{
    /// <summary>Surface fill with strong border and primary text.</summary>
    Surface,

    /// <summary>Inverted primary selection pill/button (<c>SvBgSelectedBrush</c> fill, <c>SvTextOnSelectedBrush</c> label).</summary>
    Inverse,

    /// <summary>Amber primary capture control (<c>SvAccentBaseBrush</c> fill, <c>SvTextOnAccentBrush</c> label).</summary>
    Capture,

    /// <summary>Borderless ghost/text action with secondary text.</summary>
    Text,

    /// <summary>Raised neutral surface button.</summary>
    Raised,

    /// <summary>Fixed dark HUD button used inside the floating pill.</summary>
    Hud,
}

/// <summary>Reusable Calm Stone button and segmented-track factories matching macOS component specs.</summary>
public static class SvaramUiControls
{
    /// <summary>Attached callback invoked whenever an element's theme changes or an explicit tree refresh runs.</summary>
    public static readonly DependencyProperty ThemeUpdaterProperty = DependencyProperty.RegisterAttached(
        "ThemeUpdater",
        typeof(Action),
        typeof(SvaramUiControls),
        new PropertyMetadata(null));

    private static readonly DependencyProperty ToneProperty = DependencyProperty.RegisterAttached(
        "SvaramTone",
        typeof(SvaramButtonTone),
        typeof(SvaramUiControls),
        new PropertyMetadata(SvaramButtonTone.Surface));

    private static readonly DependencyProperty ForegroundKeyProperty = DependencyProperty.RegisterAttached(
        "SvaramForegroundKey",
        typeof(string),
        typeof(SvaramUiControls),
        new PropertyMetadata(null));

    private static readonly DependencyProperty IsHoveredProperty = DependencyProperty.RegisterAttached(
        "SvaramIsHovered",
        typeof(bool),
        typeof(SvaramUiControls),
        new PropertyMetadata(false));

    private static readonly DependencyProperty IsSegmentSelectedProperty = DependencyProperty.RegisterAttached(
        "SvaramIsSegmentSelected",
        typeof(bool),
        typeof(SvaramUiControls),
        new PropertyMetadata(false));

    /// <summary>Registers a theme refresh callback invoked on <c>ActualThemeChanged</c>, <c>Loaded</c>, and <see cref="RefreshThemeTree"/>.</summary>
    public static void RegisterThemeUpdater(FrameworkElement element, Action updater)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(updater);

        element.SetValue(ThemeUpdaterProperty, updater);
        element.ActualThemeChanged += (_, _) => updater();
        element.Loaded += (_, _) => updater();
    }

    /// <summary>Recursively invokes registered theme callbacks across visual and cached child subtrees.</summary>
    public static void RefreshThemeTree(DependencyObject root)
    {
        ArgumentNullException.ThrowIfNull(root);
        HashSet<DependencyObject> visited = new();
        RefreshThemeNode(root, visited);
    }

    private static void RefreshThemeNode(DependencyObject node, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(node))
        {
            return;
        }

        if (node.GetValue(ThemeUpdaterProperty) is Action updater)
        {
            updater();
        }

        int childCount = VisualTreeHelper.GetChildrenCount(node);
        if (childCount > 0)
        {
            for (int i = 0; i < childCount; i++)
            {
                RefreshThemeNode(VisualTreeHelper.GetChild(node, i), visited);
            }

            return;
        }

        switch (node)
        {
            case Border { Child: { } borderChild }:
                RefreshThemeNode(borderChild, visited);
                break;
            case UserControl { Content: DependencyObject ucContent }:
                RefreshThemeNode(ucContent, visited);
                break;
            case ContentControl { Content: DependencyObject contentObj }:
                RefreshThemeNode(contentObj, visited);
                break;
            case Panel panel:
                foreach (UIElement child in panel.Children)
                {
                    RefreshThemeNode(child, visited);
                }

                break;
        }
    }

    /// <summary>Creates a flat WinUI <see cref="Button"/> styled with Svaram Warm Stone tokens.</summary>
    public static Button CreateButton(
        string? label,
        string? iconName = null,
        SvaramButtonTone tone = SvaramButtonTone.Surface,
        double height = 32,
        double cornerRadius = SvaramDesignResources.RadiusCompact,
        double horizontalPadding = SvaramDesignResources.SpaceMd,
        string? tooltip = null,
        Action? onClick = null)
    {
        Button button = new()
        {
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            CornerRadius = new CornerRadius(cornerRadius),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };

        button.Resources["ButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundDisabled"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBorderBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBorderThickness"] = new Thickness(0);

        Border chrome = BuildChrome(button, label, iconName, tone, height, cornerRadius, horizontalPadding);
        button.Content = chrome;
        button.SetValue(ToneProperty, tone);

        void Refresh() => ApplyTone(button, chrome);
        AttachHoverTracking(button, Refresh);
        RegisterThemeUpdater(button, Refresh);

        if (!string.IsNullOrWhiteSpace(tooltip))
        {
            ToolTipService.SetToolTip(button, tooltip);
        }

        if (onClick is not null)
        {
            button.Click += (_, _) => onClick();
        }

        Refresh();
        return button;
    }

    /// <summary>Creates an icon-only circular or compact square button.</summary>
    public static Button CreateIconButton(
        string iconName,
        double size = 28,
        double iconSize = 14,
        double strokeWidth = SvaramDesignResources.IconStroke,
        SvaramButtonTone tone = SvaramButtonTone.Text,
        bool circular = false,
        string? brushKey = null,
        string? tooltip = null,
        Action? onClick = null)
    {
        double radius = circular ? size / 2.0 : SvaramDesignResources.RadiusCompact;
        Button button = new()
        {
            Width = size,
            Height = size,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = size,
            MinHeight = size,
            CornerRadius = new CornerRadius(radius),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
        };

        button.Resources["ButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.Resources["ButtonBorderThickness"] = new Thickness(0);

        SvaramIcon icon = new(iconName, size: iconSize, strokeWidth: strokeWidth);
        Border chrome = new()
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(radius),
            Child = icon,
        };

        button.Content = chrome;
        button.SetValue(ToneProperty, tone);
        button.SetValue(ForegroundKeyProperty, brushKey);

        void Refresh() => ApplyTone(button, chrome);
        AttachHoverTracking(button, Refresh);
        RegisterThemeUpdater(button, Refresh);

        if (!string.IsNullOrWhiteSpace(tooltip))
        {
            ToolTipService.SetToolTip(button, tooltip);
        }

        if (onClick is not null)
        {
            button.Click += (_, _) => onClick();
        }

        Refresh();
        return button;
    }

    /// <summary>Changes the tone (and optional foreground token) of a button made by <see cref="CreateButton"/> or <see cref="CreateIconButton"/> without recreating it.</summary>
    public static void SetTone(Button button, SvaramButtonTone tone, string? foregroundKey = null)
    {
        ArgumentNullException.ThrowIfNull(button);
        if ((SvaramButtonTone)button.GetValue(ToneProperty) == tone &&
            string.Equals(button.GetValue(ForegroundKeyProperty) as string, foregroundKey, StringComparison.Ordinal))
        {
            return;
        }

        button.SetValue(ToneProperty, tone);
        button.SetValue(ForegroundKeyProperty, foregroundKey);
        InvokeRefresh(button);
    }

    /// <summary>Replaces the label and leading icon of a button made by <see cref="CreateButton"/> in place, keeping focus, hover, and pointer state.</summary>
    public static void SetLabel(Button button, string? label, string? iconName = null)
    {
        ArgumentNullException.ThrowIfNull(button);
        if (button.Content is not Border { Child: StackPanel stack })
        {
            return;
        }

        string? currentLabel = stack.Children.OfType<TextBlock>().FirstOrDefault()?.Text;
        string? currentIcon = stack.Children.OfType<SvaramIcon>().FirstOrDefault()?.IconName;
        if (string.Equals(currentLabel, string.IsNullOrWhiteSpace(label) ? null : label, StringComparison.Ordinal) &&
            string.Equals(currentIcon, string.IsNullOrWhiteSpace(iconName) ? null : iconName, StringComparison.Ordinal))
        {
            return;
        }

        FillChromeContent(stack, button, label, iconName, (SvaramButtonTone)button.GetValue(ToneProperty));
        InvokeRefresh(button);
    }

    /// <summary>Marks a segment made by <see cref="CreateSegmentButton"/> as selected or not without recreating it.</summary>
    public static void SetSegmentSelected(Button button, bool isSelected)
    {
        ArgumentNullException.ThrowIfNull(button);
        if ((bool)button.GetValue(IsSegmentSelectedProperty) == isSelected)
        {
            return;
        }

        button.SetValue(IsSegmentSelectedProperty, isSelected);
        InvokeRefresh(button);
    }

    /// <summary>Creates a subtle card container matching Svaram's card radius, surface fill, and 1px hairline border.</summary>
    public static Border CreateCard(UIElement child, Thickness? padding = null, double radius = SvaramDesignResources.RadiusCard, string backgroundKey = "SvBgSurfaceBrush")
    {
        Border card = new()
        {
            CornerRadius = new CornerRadius(radius),
            Padding = padding ?? new Thickness(SvaramDesignResources.SpaceLg),
            BorderThickness = new Thickness(1),
            Child = child,
        };

        void ApplyColors()
        {
            card.Background = SvaramDesignResources.ResolveBrush(card, backgroundKey);
            card.BorderBrush = SvaramDesignResources.ResolveBrush(card, "SvBorderHairlineBrush");
        }

        RegisterThemeUpdater(card, ApplyColors);
        ApplyColors();
        return card;
    }

    /// <summary>Creates a 1px horizontal divider using <c>SvBorderHairlineBrush</c>.</summary>
    public static Border CreateHairlineDivider(Thickness? margin = null)
    {
        Border line = new()
        {
            Height = 1,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = margin ?? new Thickness(0),
        };

        void ApplyColor() => line.Background = SvaramDesignResources.ResolveBrush(line, "SvBorderHairlineBrush");
        RegisterThemeUpdater(line, ApplyColor);
        ApplyColor();
        return line;
    }

    /// <summary>Creates a 1px vertical divider using <c>SvBorderHairlineBrush</c>.</summary>
    public static Border CreateVerticalDivider(double height = 20)
    {
        Border line = new()
        {
            Width = 1,
            Height = height,
            VerticalAlignment = VerticalAlignment.Center,
        };

        void ApplyColor() => line.Background = SvaramDesignResources.ResolveBrush(line, "SvBorderHairlineBrush");
        RegisterThemeUpdater(line, ApplyColor);
        ApplyColor();
        return line;
    }

    /// <summary>Creates a calm segmented track container hosting mutually exclusive option buttons.</summary>
    public static Border CreateSegmentedTrack(out StackPanel panel)
    {
        panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
        };

        Border track = new()
        {
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact),
            Padding = new Thickness(2),
            Child = panel,
        };

        void ApplyColors() => track.Background = SvaramDesignResources.ResolveBrush(track, "SvBgRaisedBrush");
        RegisterThemeUpdater(track, ApplyColors);
        ApplyColors();
        return track;
    }

    /// <summary>Creates one selectable segment button inside a segmented track and updates visuals on selection or theme change.</summary>
    public static Button CreateSegmentButton(string title, string? iconName, bool isSelected, Action onClick)
    {
        Button button = new()
        {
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

        SvaramIcon? icon = string.IsNullOrWhiteSpace(iconName)
            ? null
            : new SvaramIcon(iconName, size: SvaramDesignResources.IconSmall);
        if (icon is not null)
        {
            stack.Children.Add(icon);
        }

        TextBlock text = SvaramDesignResources.CreateTextBlock(title, SvaramTextRole.Control);
        stack.Children.Add(text);
        button.SetValue(IsSegmentSelectedProperty, isSelected);

        Border chrome = new()
        {
            Height = 28,
            Padding = new Thickness(SvaramDesignResources.SpaceMd, 0, SvaramDesignResources.SpaceMd, 0),
            CornerRadius = new CornerRadius(SvaramDesignResources.RadiusCompact - 2),
            BorderThickness = new Thickness(1),
            Child = stack,
        };
        button.Content = chrome;

        void Refresh()
        {
            bool selectedNow = (bool)button.GetValue(IsSegmentSelectedProperty);
            bool isHovered = (bool)button.GetValue(IsHoveredProperty);
            SvaramDesignResources.ApplyTypography(text, selectedNow ? SvaramTextRole.ControlStrong : SvaramTextRole.Control);
            string fgKey = selectedNow ? "SvTextPrimaryBrush" : "SvTextSecondaryBrush";
            Brush fg = SvaramDesignResources.ResolveBrush(button, fgKey);
            text.Foreground = fg;
            if (icon is not null)
            {
                icon.ExplicitBrush = fg;
            }

            if (selectedNow)
            {
                chrome.Background = SvaramDesignResources.ResolveBrush(button, "SvBgSurfaceBrush");
                chrome.BorderBrush = SvaramDesignResources.ResolveBrush(button, "SvBorderHairlineBrush");
            }
            else
            {
                chrome.Background = isHovered
                    ? SvaramDesignResources.ResolveBrush(button, "SvBgSurfaceBrush", opacity: 0.45)
                    : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                chrome.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            }
        }

        AttachHoverTracking(button, Refresh);
        RegisterThemeUpdater(button, Refresh);
        button.Click += (_, _) => onClick();

        Refresh();
        return button;
    }

    private static Border BuildChrome(
        FrameworkElement scope,
        string? label,
        string? iconName,
        SvaramButtonTone tone,
        double height,
        double cornerRadius,
        double horizontalPadding)
    {
        StackPanel stack = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        FillChromeContent(stack, scope, label, iconName, tone);

        Border border = new()
        {
            Height = height,
            Padding = new Thickness(horizontalPadding, 0, horizontalPadding, 0),
            CornerRadius = new CornerRadius(cornerRadius),
            BorderThickness = new Thickness(tone is SvaramButtonTone.Text or SvaramButtonTone.Capture or SvaramButtonTone.Inverse ? 0 : 1),
            Child = stack,
        };

        return border;
    }

    private static void FillChromeContent(StackPanel stack, FrameworkElement scope, string? label, string? iconName, SvaramButtonTone tone)
    {
        stack.Children.Clear();
        if (!string.IsNullOrWhiteSpace(iconName))
        {
            stack.Children.Add(new SvaramIcon(iconName, size: SvaramDesignResources.IconSmall));
        }

        if (!string.IsNullOrWhiteSpace(label))
        {
            SvaramTextRole role = tone is SvaramButtonTone.Inverse or SvaramButtonTone.Capture
                ? SvaramTextRole.ControlStrong
                : SvaramTextRole.Control;
            stack.Children.Add(SvaramDesignResources.CreateTextBlock(label, role, scope));
        }
    }

    private static void AttachHoverTracking(Button button, Action refresh)
    {
        button.PointerEntered += (_, _) =>
        {
            button.SetValue(IsHoveredProperty, true);
            refresh();
        };
        button.PointerExited += (_, _) =>
        {
            button.SetValue(IsHoveredProperty, false);
            refresh();
        };
        button.PointerCaptureLost += (_, _) =>
        {
            button.SetValue(IsHoveredProperty, false);
            refresh();
        };
    }

    private static void InvokeRefresh(Button button)
    {
        if (button.GetValue(ThemeUpdaterProperty) is Action refresh)
        {
            refresh();
        }
    }

    private static void ApplyTone(Button scope, Border chrome)
    {
        SvaramButtonTone tone = (SvaramButtonTone)scope.GetValue(ToneProperty);
        bool isHovered = (bool)scope.GetValue(IsHoveredProperty);
        string? customForegroundKey = scope.GetValue(ForegroundKeyProperty) as string;
        (string bgKey, string borderKey, string fgKey, double bgOpacity, bool hasBorder) = tone switch
        {
            SvaramButtonTone.Inverse => ("SvBgSelectedBrush", "SvBgSelectedBrush", "SvTextOnSelectedBrush", isHovered ? 0.90 : 1.0, false),
            SvaramButtonTone.Capture => ("SvAccentBaseBrush", "SvAccentBaseBrush", "SvTextOnAccentBrush", isHovered ? 0.90 : 1.0, false),
            SvaramButtonTone.Raised => ("SvBgRaisedBrush", "SvBorderHairlineBrush", "SvTextPrimaryBrush", 1.0, true),
            SvaramButtonTone.Hud => ("SvHudControlBrush", "SvHudBorderStrongBrush", "SvHudTextBrush", 1.0, true),
            SvaramButtonTone.Text => ("SvBgRaisedBrush", "SvBorderHairlineBrush", "SvTextSecondaryBrush", isHovered ? 0.70 : 0.0, false),
            _ => (isHovered ? "SvBgRaisedBrush" : "SvBgSurfaceBrush", "SvBorderStrongBrush", "SvTextPrimaryBrush", 1.0, true),
        };

        string effectiveFgKey = customForegroundKey ?? fgKey;
        Brush fg = SvaramDesignResources.ResolveBrush(scope, effectiveFgKey);

        chrome.Background = bgOpacity > 0
            ? SvaramDesignResources.ResolveBrush(scope, bgKey, opacity: bgOpacity)
            : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        chrome.BorderBrush = hasBorder
            ? SvaramDesignResources.ResolveBrush(scope, borderKey)
            : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        chrome.BorderThickness = hasBorder ? new Thickness(1) : new Thickness(0);

        if (chrome.Child is SvaramIcon directIcon)
        {
            directIcon.ExplicitBrush = fg;
        }
        else if (chrome.Child is Panel panel)
        {
            foreach (UIElement child in panel.Children)
            {
                if (child is SvaramIcon icon)
                {
                    icon.ExplicitBrush = fg;
                }
                else if (child is TextBlock text)
                {
                    text.Foreground = fg;
                }
            }
        }
    }
}
