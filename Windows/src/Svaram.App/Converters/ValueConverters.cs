using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Svaram.Core.Models;

namespace Svaram.App.Converters;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not true;
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Visibility.Visible;
}

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Visibility.Collapsed;
}

public sealed class StringNotEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string s && !string.IsNullOrWhiteSpace(s) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null || parameter == null)
        {
            return false;
        }
        return value.Equals(parameter) ||
               string.Equals(value.ToString(), parameter.ToString(), StringComparison.Ordinal);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class MultiValueCardPillActiveConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length == 2)
        {
            return Equals(values[0], values[1]);
        }
        if (values.Length >= 3 &&
            values[0] is not null &&
            values[1] is bool isShowingOriginal)
        {
            return !isShowingOriginal && Equals(values[0], values[2]);
        }
        return false;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        Array.Empty<object>();
}

public sealed class BoolToPillBackgroundConverter : IValueConverter
{
    private static readonly SolidColorBrush ActiveDarkBrush = new((Color)ColorConverter.ConvertFromString("#121212"));
    private static readonly SolidColorBrush ActiveBlueBrush = new((Color)ColorConverter.ConvertFromString("#C2E7FF"));

    public bool UseSidebarBlue { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool isActive = value is true;
        if (!isActive)
        {
            return UseSidebarBlue ? Brushes.Transparent : Brushes.White;
        }
        return UseSidebarBlue ? ActiveBlueBrush : ActiveDarkBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class BoolToPillForegroundConverter : IValueConverter
{
    private static readonly SolidColorBrush PrimaryInk = new((Color)ColorConverter.ConvertFromString("#1F1F1F"));
    private static readonly SolidColorBrush SidebarActiveInk = new((Color)ColorConverter.ConvertFromString("#001D35"));
    private static readonly SolidColorBrush SidebarInactiveInk = new((Color)ColorConverter.ConvertFromString("#575B61"));

    public bool UseSidebarColors { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool isActive = value is true;
        if (UseSidebarColors)
        {
            return isActive ? SidebarActiveInk : SidebarInactiveInk;
        }
        return isActive ? Brushes.White : PrimaryInk;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class BoolToPillBorderBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush PillBorder = new((Color)ColorConverter.ConvertFromString("#C4C7C5"));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Brushes.Transparent : PillBorder;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class WaveformBarHeightConverter : IValueConverter
{
    public double MaxBarHeight { get; set; } = 32.0;
    public double MinBarHeight { get; set; } = 4.0;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double level = value is double d ? Math.Clamp(d, 0.0, 1.0) : 0.14;
        return Math.Max(MinBarHeight, level * MaxBarHeight);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class OutputModeDisplayConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is OutputMode mode ? mode.DisplayName() : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class OutputModeIconGeometryConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not OutputMode mode)
        {
            return null;
        }

        string key = mode switch
        {
            OutputMode.Transcript => "IconWaveform",
            OutputMode.SmartContextual => "IconSparkles",
            OutputMode.PromptStructuring => "IconSparklesRectangleStackFill",
            OutputMode.Polish => "IconWandAndStars",
            OutputMode.Summary => "IconListBulletIndent",
            OutputMode.Email => "IconBriefcaseFill",
            OutputMode.Concise => "IconArrowDownRightAndArrowUpLeft",
            OutputMode.Expand => "IconTextAlignleft",
            _ => "IconSparkles"
        };

        return Application.Current?.TryFindResource(key) as Geometry;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class HotkeyDisplayNameConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is HotkeyOption option ? option.DisplayName() : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class HistoryRetentionDisplayConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is HistoryRetentionOption option ? option.Title() : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class UsageCurrencyDisplayConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is UsageCurrency currency ? currency.DisplayName() : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PillBorderGradientConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not PillIndicatorState state)
        {
            return new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#475569"),
                (Color)ColorConverter.ConvertFromString("#334155"),
                new Point(0, 0),
                new Point(1, 0));
        }

        Color start = (Color)ColorConverter.ConvertFromString(state.GradientStartHex);
        Color end = (Color)ColorConverter.ConvertFromString(state.GradientEndHex);
        return new LinearGradientBrush(start, end, new Point(0, 0), new Point(1, 0));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PillAccentBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not PillIndicatorState state)
        {
            return Brushes.White;
        }
        Color accent = (Color)ColorConverter.ConvertFromString(state.AccentHex);
        return new SolidColorBrush(accent);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}

public sealed class PillStatusKindEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not PillIndicatorState state || parameter == null)
        {
            return Visibility.Collapsed;
        }
        return Enum.TryParse(parameter.ToString(), ignoreCase: true, out PillStatusKind expected) && state.Kind == expected
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
