using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.ViewManagement;

namespace Svaram.Design;

/// <summary>Semantic text roles aligned to Svaram's typography tokens in <c>SvaramTokens.xaml</c>.</summary>
public enum SvaramTextRole
{
    /// <summary>20 pt medium page title.</summary>
    PageTitle,

    /// <summary>15 pt medium section title.</summary>
    SectionTitle,

    /// <summary>14 pt medium card title.</summary>
    CardTitle,

    /// <summary>14 pt regular reading body (22 pt line height).</summary>
    Reading,

    /// <summary>13 pt regular body copy.</summary>
    Body,

    /// <summary>13 pt medium emphasized body copy.</summary>
    BodyStrong,

    /// <summary>12 pt regular UI control copy.</summary>
    Control,

    /// <summary>12 pt medium UI control copy.</summary>
    ControlStrong,

    /// <summary>11 pt regular caption or metadata.</summary>
    Caption,

    /// <summary>11 pt medium caption or badge label.</summary>
    CaptionStrong,

    /// <summary>20 pt medium tabular numeric figure.</summary>
    Figure,
}

/// <summary>
/// Resolves Svaram Warm Stone palette brushes, spacing, radii, typography, and Lucide icon geometries
/// in a theme-aware way for WinUI 3 controls and headless UI snapshots.
/// </summary>
public static class SvaramDesignResources
{
    /// <summary>Corner radius for main cards and panels (16 px).</summary>
    public const double RadiusCard = 16;

    /// <summary>Corner radius for standard inputs and panels (12 px).</summary>
    public const double RadiusControl = 12;

    /// <summary>Corner radius for compact buttons and chips (8 px).</summary>
    public const double RadiusCompact = 8;

    /// <summary>Corner radius for micro keycaps (4 px).</summary>
    public const double RadiusMicro = 4;

    /// <summary>Pill radius (999 px).</summary>
    public const double RadiusPill = 999;

    /// <summary>4 px spacing step.</summary>
    public const double SpaceXs = 4;

    /// <summary>8 px spacing step.</summary>
    public const double SpaceSm = 8;

    /// <summary>12 px spacing step.</summary>
    public const double SpaceMd = 12;

    /// <summary>16 px spacing step.</summary>
    public const double SpaceLg = 16;

    /// <summary>20 px spacing step.</summary>
    public const double SpaceXl = 20;

    /// <summary>24 px spacing step.</summary>
    public const double SpaceXxl = 24;

    /// <summary>32 px spacing step.</summary>
    public const double SpaceXxxl = 32;

    /// <summary>Default Lucide icon stroke thickness (1.5 px).</summary>
    public const double IconStroke = 1.5;

    /// <summary>Small Lucide icon frame size (14 px).</summary>
    public const double IconSmall = 14;

    /// <summary>Default Lucide icon frame size (16 px).</summary>
    public const double IconDefault = 16;

    private static readonly Lazy<FontFamily> CachedFontFamily = new(ResolveFontFamilyCore);
    private static readonly Lazy<FontFamily> CachedMonoFontFamily = new(static () => new FontFamily("Cascadia Mono, Consolas, Courier New"));
    private static readonly Lazy<AccessibilitySettings> CachedAccessibility = new(static () => new AccessibilitySettings());
    private static ResourceDictionary? s_fallbackIconDictionary;

    private static readonly Dictionary<string, string> IconNameToResourceKey = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mic"] = "SvIconMic",
        ["history"] = "SvIconHistory",
        ["book"] = "SvIconBook",
        ["sliders"] = "SvIconSliders",
        ["help"] = "SvIconHelp",
        ["waveform"] = "SvIconWaveform",
        ["compass"] = "SvIconCompass",
        ["terminal"] = "SvIconTerminal",
        ["feather"] = "SvIconFeather",
        ["list"] = "SvIconList",
        ["briefcase"] = "SvIconBriefcase",
        ["compress"] = "SvIconCompress",
        ["expand"] = "SvIconExpand",
        ["stop"] = "SvIconStop",
        ["check"] = "SvIconCheck",
        ["close"] = "SvIconClose",
        ["copy"] = "SvIconCopy",
        ["clipboard"] = "SvIconClipboard",
        ["mic.plus"] = "SvIconMicPlus",
        ["micPlus"] = "SvIconMicPlus",
        ["trash"] = "SvIconTrash",
        ["search"] = "SvIconSearch",
        ["plus"] = "SvIconPlus",
        ["keyboard"] = "SvIconKeyboard",
        ["globe"] = "SvIconGlobe",
        ["shield.check"] = "SvIconShieldCheck",
        ["shieldCheck"] = "SvIconShieldCheck",
        ["alert"] = "SvIconAlert",
        ["refresh"] = "SvIconRefresh",
        ["chevron.down"] = "SvIconChevronDown",
        ["chevronDown"] = "SvIconChevronDown",
        ["external"] = "SvIconExternal",
        ["pill"] = "SvIconPill",
        ["bolt"] = "SvIconBolt",
        ["sun"] = "SvIconSun",
        ["moon"] = "SvIconMoon",
        ["monitor"] = "SvIconMonitor",
        ["ellipsis"] = "SvIconEllipsis",
        ["chevron.right"] = "SvIconChevronRight",
        ["chevronRight"] = "SvIconChevronRight",
        ["circle.check"] = "SvIconCircleCheck",
        ["circleCheck"] = "SvIconCircleCheck",
        ["circle.alert"] = "SvIconCircleAlert",
        ["circleAlert"] = "SvIconCircleAlert",
        ["retry"] = "SvIconRetry",
        ["eraser"] = "SvIconEraser",
        ["info"] = "SvIconInfo",
        ["lock"] = "SvIconLock",
        ["document"] = "SvIconDocument",
    };

    private static readonly Dictionary<string, Color> LightFallbackColors = new(StringComparer.Ordinal)
    {
        ["SvBgCanvasBrush"] = ParseHex("#F7F6F3"),
        ["SvBgSurfaceBrush"] = ParseHex("#FFFFFF"),
        ["SvBgRaisedBrush"] = ParseHex("#EFEDE8"),
        ["SvBgInsetBrush"] = ParseHex("#F3F2EE"),
        ["SvBgSelectedBrush"] = ParseHex("#1C1B19"),
        ["SvTextPrimaryBrush"] = ParseHex("#1C1B19"),
        ["SvTextSecondaryBrush"] = ParseHex("#5A5751"),
        ["SvTextMutedBrush"] = ParseHex("#6F6B64"),
        ["SvTextOnSelectedBrush"] = ParseHex("#FFFFFF"),
        ["SvTextOnAccentBrush"] = ParseHex("#1C1B19"),
        ["SvBorderHairlineBrush"] = ParseHex("#141C1B19"),
        ["SvBorderStrongBrush"] = ParseHex("#241C1B19"),
        ["SvAccentBaseBrush"] = ParseHex("#F59E0B"),
        ["SvAccentStrongBrush"] = ParseHex("#C2650A"),
        ["SvAccentInkBrush"] = ParseHex("#9A4A0C"),
        ["SvAccentWashBrush"] = ParseHex("#FDF0D5"),
        ["SvAccentWashStrongBrush"] = ParseHex("#FBE2AE"),
        ["SvAccentRingBrush"] = ParseHex("#80C2650A"),
        ["SvStatusSuccessBrush"] = ParseHex("#059669"),
        ["SvStatusSuccessInkBrush"] = ParseHex("#047857"),
        ["SvStatusSuccessWashBrush"] = ParseHex("#ECFDF5"),
        ["SvStatusErrorBrush"] = ParseHex("#DC2626"),
        ["SvStatusErrorInkBrush"] = ParseHex("#B91C1C"),
        ["SvStatusErrorWashBrush"] = ParseHex("#FEF2F2"),
        ["SvStatusWarningBrush"] = ParseHex("#C2650A"),
        ["SvHudBgBrush"] = ParseHex("#151412"),
        ["SvHudBayBrush"] = ParseHex("#1D1B18"),
        ["SvHudControlBrush"] = ParseHex("#282520"),
        ["SvHudMutedBrush"] = ParseHex("#4A4740"),
        ["SvHudBorderBrush"] = ParseHex("#2E2B25"),
        ["SvHudBorderStrongBrush"] = ParseHex("#3D3931"),
        ["SvHudTextBrush"] = ParseHex("#F5F3EE"),
        ["SvHudTextMutedBrush"] = ParseHex("#A8A296"),
        ["SvHudLiveBrush"] = ParseHex("#F59E0B"),
        ["SvHudLiveBrightBrush"] = ParseHex("#FBBF24"),
        ["SvHudSuccessBrush"] = ParseHex("#34D399"),
        ["SvHudErrorBrush"] = ParseHex("#FCA5A5"),
    };

    private static readonly Dictionary<string, Color> DarkFallbackColors = new(StringComparer.Ordinal)
    {
        ["SvBgCanvasBrush"] = ParseHex("#141312"),
        ["SvBgSurfaceBrush"] = ParseHex("#1C1B19"),
        ["SvBgRaisedBrush"] = ParseHex("#262422"),
        ["SvBgInsetBrush"] = ParseHex("#181715"),
        ["SvBgSelectedBrush"] = ParseHex("#EDEBE7"),
        ["SvTextPrimaryBrush"] = ParseHex("#EDEBE7"),
        ["SvTextSecondaryBrush"] = ParseHex("#A9A49C"),
        ["SvTextMutedBrush"] = ParseHex("#8F8A82"),
        ["SvTextOnSelectedBrush"] = ParseHex("#141312"),
        ["SvTextOnAccentBrush"] = ParseHex("#1C1B19"),
        ["SvBorderHairlineBrush"] = ParseHex("#17EDEBE7"),
        ["SvBorderStrongBrush"] = ParseHex("#29EDEBE7"),
        ["SvAccentBaseBrush"] = ParseHex("#F59E0B"),
        ["SvAccentStrongBrush"] = ParseHex("#F59E0B"),
        ["SvAccentInkBrush"] = ParseHex("#F7B955"),
        ["SvAccentWashBrush"] = ParseHex("#3A2C14"),
        ["SvAccentWashStrongBrush"] = ParseHex("#4A3818"),
        ["SvAccentRingBrush"] = ParseHex("#80F59E0B"),
        ["SvStatusSuccessBrush"] = ParseHex("#34D399"),
        ["SvStatusSuccessInkBrush"] = ParseHex("#6EE7B7"),
        ["SvStatusSuccessWashBrush"] = ParseHex("#0F2A20"),
        ["SvStatusErrorBrush"] = ParseHex("#F87171"),
        ["SvStatusErrorInkBrush"] = ParseHex("#FCA5A5"),
        ["SvStatusErrorWashBrush"] = ParseHex("#3B1615"),
        ["SvStatusWarningBrush"] = ParseHex("#F59E0B"),
        ["SvHudBgBrush"] = ParseHex("#151412"),
        ["SvHudBayBrush"] = ParseHex("#1D1B18"),
        ["SvHudControlBrush"] = ParseHex("#282520"),
        ["SvHudMutedBrush"] = ParseHex("#4A4740"),
        ["SvHudBorderBrush"] = ParseHex("#2E2B25"),
        ["SvHudBorderStrongBrush"] = ParseHex("#3D3931"),
        ["SvHudTextBrush"] = ParseHex("#F5F3EE"),
        ["SvHudTextMutedBrush"] = ParseHex("#A8A296"),
        ["SvHudLiveBrush"] = ParseHex("#F59E0B"),
        ["SvHudLiveBrightBrush"] = ParseHex("#FBBF24"),
        ["SvHudSuccessBrush"] = ParseHex("#34D399"),
        ["SvHudErrorBrush"] = ParseHex("#FCA5A5"),
    };

    /// <summary>Gets Svaram's bundled Inter variable font family (falling back cleanly if unpackaged fonts directory is absent).</summary>
    public static FontFamily FontFamily => CachedFontFamily.Value;

    /// <summary>Gets Svaram's monospace metadata font family.</summary>
    public static FontFamily MonoFontFamily => CachedMonoFontFamily.Value;

    /// <summary>Resolves a theme-aware <see cref="SolidColorBrush"/> matching the supplied <paramref name="scope"/> element's actual theme.</summary>
    public static SolidColorBrush ResolveBrush(FrameworkElement? scope, string brushKey, double opacity = 1.0)
    {
        ElementTheme effectiveTheme = ResolveEffectiveTheme(scope);
        Color color = ResolveColor(effectiveTheme, brushKey);
        if (opacity < 1.0)
        {
            byte scaledAlpha = (byte)Math.Clamp(Math.Round(color.A * opacity), 0, 255);
            color = Color.FromArgb(scaledAlpha, color.R, color.G, color.B);
        }

        return new SolidColorBrush(color);
    }

    /// <summary>Resolves the effective color for <paramref name="brushKey"/> under <paramref name="theme"/>.</summary>
    public static Color ResolveColor(ElementTheme theme, string brushKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(brushKey);

        if (TryLookupApplicationColor(theme, brushKey, out Color appColor))
        {
            return appColor;
        }

        Dictionary<string, Color> table = theme == ElementTheme.Dark
            ? DarkFallbackColors
            : LightFallbackColors;

        return table.TryGetValue(brushKey, out Color fallback)
            ? fallback
            : Color.FromArgb(255, 0, 0, 0);
    }

    /// <summary>Determines the effective Light or Dark theme for <paramref name="scope"/>.</summary>
    public static ElementTheme ResolveEffectiveTheme(FrameworkElement? scope)
    {
        DependencyObject? cursor = scope;
        while (cursor is not null)
        {
            if (cursor is FrameworkElement fe && fe.RequestedTheme is ElementTheme.Dark or ElementTheme.Light)
            {
                return fe.RequestedTheme;
            }

            cursor = VisualTreeHelper.GetParent(cursor) ?? (cursor as FrameworkElement)?.Parent;
        }

        if (scope is not null && scope.ActualTheme is ElementTheme.Dark or ElementTheme.Light)
        {
            return scope.ActualTheme;
        }

        return Application.Current?.RequestedTheme == ApplicationTheme.Dark
            ? ElementTheme.Dark
            : ElementTheme.Light;
    }

    /// <summary>Creates a styled <see cref="TextBlock"/> matching a semantic <see cref="SvaramTextRole"/>.</summary>
    public static TextBlock CreateTextBlock(
        string text,
        SvaramTextRole role,
        FrameworkElement? themeScope = null,
        string brushKey = "SvTextPrimaryBrush",
        bool monospace = false,
        bool tabularDigits = false,
        bool wrap = false)
    {
        TextBlock block = new()
        {
            Text = text,
            FontFamily = monospace ? MonoFontFamily : FontFamily,
            Foreground = ResolveBrush(themeScope, brushKey),
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
        };

        ApplyTypography(block, role, monospace, tabularDigits);
        return block;
    }

    /// <summary>Applies typographic scale, weight, and line height for <paramref name="role"/> to <paramref name="block"/>.</summary>
    public static void ApplyTypography(
        TextBlock block,
        SvaramTextRole role,
        bool monospace = false,
        bool tabularDigits = false)
    {
        ArgumentNullException.ThrowIfNull(block);
        block.FontFamily = monospace ? MonoFontFamily : FontFamily;

        (double size, FontWeight weight, double lineHeight) = role switch
        {
            SvaramTextRole.PageTitle => (20, FontWeights.Medium, 26),
            SvaramTextRole.SectionTitle => (15, FontWeights.Medium, 20),
            SvaramTextRole.CardTitle => (14, FontWeights.Medium, 20),
            SvaramTextRole.Reading => (14, FontWeights.Normal, 22),
            SvaramTextRole.Body => (13, FontWeights.Normal, 18),
            SvaramTextRole.BodyStrong => (13, FontWeights.Medium, 18),
            SvaramTextRole.Control => (12, FontWeights.Normal, 16),
            SvaramTextRole.ControlStrong => (12, FontWeights.Medium, 16),
            SvaramTextRole.Caption => (11, FontWeights.Normal, 14),
            SvaramTextRole.CaptionStrong => (11, FontWeights.Medium, 14),
            SvaramTextRole.Figure => (20, FontWeights.Medium, 24),
            _ => (13, FontWeights.Normal, 18),
        };

        block.FontSize = size;
        block.FontWeight = weight;
        block.LineHeight = lineHeight;
        if (tabularDigits || role == SvaramTextRole.Figure)
        {
            Typography.SetNumeralAlignment(block, FontNumeralAlignment.Tabular);
        }
    }

    /// <summary>Maps a Svaram icon identifier (for example <c>"mic"</c> or <c>"chevron.down"</c>) to its SVG path string in <c>SvaramIcons.xaml</c>.</summary>
    public static string? ResolveIconPathData(string? iconName)
    {
        if (string.IsNullOrWhiteSpace(iconName))
        {
            return null;
        }

        string trimmed = iconName.Trim();
        string resourceKey = IconNameToResourceKey.TryGetValue(trimmed, out string? mapped)
            ? mapped
            : trimmed;

        if (Application.Current?.Resources is { } resources &&
            resources.TryGetValue(resourceKey, out object? rawValue) &&
            rawValue is string pathData &&
            !string.IsNullOrWhiteSpace(pathData))
        {
            return pathData;
        }

        try
        {
            s_fallbackIconDictionary ??= new ResourceDictionary
            {
                Source = new Uri("ms-appx:///Svaram.Design/SvaramIcons.xaml"),
            };

            if (s_fallbackIconDictionary.TryGetValue(resourceKey, out object? fallbackValue) &&
                fallbackValue is string fallbackPath &&
                !string.IsNullOrWhiteSpace(fallbackPath))
            {
                return fallbackPath;
            }
        }
        catch
        {
        }

        return null;
    }

    private static bool TryLookupApplicationColor(ElementTheme theme, string brushKey, out Color color)
    {
        color = default;
        if (Application.Current?.Resources is not { } resources)
        {
            return false;
        }

        if (CachedAccessibility.Value.HighContrast &&
            TryLookupInThemeDictionaries(resources, "HighContrast", brushKey, out color))
        {
            return true;
        }

        string themeKey = theme == ElementTheme.Dark ? "Dark" : "Light";
        return TryLookupInThemeDictionaries(resources, themeKey, brushKey, out color);
    }

    private static bool TryLookupInThemeDictionaries(
        ResourceDictionary dict,
        string themeKey,
        string brushKey,
        out Color color)
    {
        if (dict.ThemeDictionaries.TryGetValue(themeKey, out object? dictObj) &&
            dictObj is ResourceDictionary themeDict &&
            TryExtractColor(themeDict, brushKey, out color))
        {
            return true;
        }

        foreach (ResourceDictionary merged in dict.MergedDictionaries)
        {
            if (TryLookupInThemeDictionaries(merged, themeKey, brushKey, out color))
            {
                return true;
            }
        }

        color = default;
        return false;
    }

    private static bool TryExtractColor(ResourceDictionary dict, string key, out Color color)
    {
        color = default;
        if (!dict.TryGetValue(key, out object? value))
        {
            return false;
        }

        if (value is SolidColorBrush brush)
        {
            color = brush.Color;
            return true;
        }

        if (value is Color directColor)
        {
            color = directColor;
            return true;
        }

        return false;
    }

    private static readonly object s_fontRegistrationLock = new();
    private static bool s_fontRegistered;

    [DllImport("gdi32.dll", EntryPoint = "AddFontResourceExW", CharSet = CharSet.Unicode)]
    private static extern int AddFontResourceEx(string name, uint fl, nint res);

    private static void EnsurePrivateFontRegistered(string fontPath)
    {
        if (s_fontRegistered)
        {
            return;
        }

        lock (s_fontRegistrationLock)
        {
            if (s_fontRegistered)
            {
                return;
            }

            const uint FrPrivate = 0x10;
            _ = AddFontResourceEx(fontPath, FrPrivate, nint.Zero);
            s_fontRegistered = true;
        }
    }

    private static FontFamily ResolveFontFamilyCore()
    {
        string bundledPath = Path.Combine(AppContext.BaseDirectory, "Fonts", "Inter-Variable.ttf");
        if (File.Exists(bundledPath))
        {
            EnsurePrivateFontRegistered(bundledPath);
            string fileUri = $"{new Uri(bundledPath).AbsoluteUri}#Inter";
            return new FontFamily($"{fileUri}, ms-appx:///Fonts/Inter-Variable.ttf#Inter, Inter, Segoe UI Variable Text, Segoe UI");
        }

        try
        {
            if (Application.Current?.Resources is { } resources &&
                resources.TryGetValue("SvFontFamily", out object? res) &&
                res is FontFamily configured)
            {
                return configured;
            }
        }
        catch
        {
        }

        return new FontFamily("Segoe UI Variable Text, Segoe UI");
    }

    private static Color ParseHex(string hex)
    {
        ReadOnlySpan<char> span = hex.AsSpan().TrimStart('#');
        if (span.Length == 6)
        {
            return Color.FromArgb(
                255,
                byte.Parse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        if (span.Length == 8)
        {
            return Color.FromArgb(
                byte.Parse(span[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(span.Slice(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(span.Slice(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(span.Slice(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        throw new FormatException($"Unsupported hex color format: '{hex}'.");
    }
}
