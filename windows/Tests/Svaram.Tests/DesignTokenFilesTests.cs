using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Svaram.Tests;

/// <summary>Verifies generated WinUI 3 token and icon XAML dictionaries without reading design-system/.</summary>
public sealed partial class DesignTokenFilesTests
{
    private static readonly XNamespace PresentationNs = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XName KeyAttr = XamlNs + "Key";

    private static readonly string[] ExpectedSpacingKeys =
    [
        "SvSpacingXs",
        "SvSpacingSm",
        "SvSpacingMd",
        "SvSpacingLg",
        "SvSpacingXl",
        "SvSpacingXxl",
        "SvSpacingXxxl",
    ];

    private static readonly string[] ExpectedRadiusKeys =
    [
        "SvRadiusCard",
        "SvRadiusControl",
        "SvRadiusCompact",
        "SvRadiusMicro",
        "SvRadiusPill",
    ];

    private static readonly string[] ExpectedTypeRoles =
    [
        "PageTitle",
        "SectionTitle",
        "CardTitle",
        "Reading",
        "Body",
        "BodyStrong",
        "Control",
        "ControlStrong",
        "Caption",
        "CaptionStrong",
        "Figure",
    ];

    private static readonly string[] AllowedFontWeights = ["Normal", "Medium", "SemiBold"];

    private static readonly string[] ExpectedIconKeys =
    [
        "SvIconSun",
        "SvIconMoon",
        "SvIconMonitor",
        "SvIconRetry",
        "SvIconCircleCheck",
        "SvIconCircleAlert",
        "SvIconChevronRight",
        "SvIconEraser",
        "SvIconMic",
        "SvIconWaveform",
        "SvIconCompass",
        "SvIconTerminal",
        "SvIconFeather",
        "SvIconList",
        "SvIconBriefcase",
        "SvIconCompress",
        "SvIconExpand",
        "SvIconSliders",
    ];

    /// <summary>Asserts both generated XAML files exist and parse as well-formed ResourceDictionary documents.</summary>
    [Fact]
    public void GeneratedXamlFilesExistAndAreWellFormed()
    {
        foreach (string path in new[] { TokensXamlPath(), IconsXamlPath() })
        {
            Assert.True(File.Exists(path), $"Expected generated XAML file '{path}' to exist.");
            XDocument doc = XDocument.Load(path);
            Assert.NotNull(doc.Root);
            Assert.Equal(PresentationNs + "ResourceDictionary", doc.Root.Name);
            Assert.Equal(XamlNs.NamespaceName, doc.Root.GetNamespaceOfPrefix("x")?.NamespaceName);

            string commentText = string.Join("\n", doc.Nodes().OfType<XComment>().Select(c => c.Value));
            Assert.Contains("GENERATED FILE", commentText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("DO NOT EDIT", commentText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("sync-tokens.mjs", commentText, StringComparison.Ordinal);
        }
    }

    /// <summary>Asserts Light, Dark, HighContrast, and fixed HUD color tokens satisfy parity and naming rules.</summary>
    [Fact]
    [Trait("Parity", "DesignSystemTests.adaptiveColors")]
    public void ThemeDictionariesHaveMatchingKeysValidHexAndHighContrastCoverage()
    {
        XDocument doc = LoadTokensDocument();
        Dictionary<string, XElement> themes = LoadThemeDictionaries(doc);

        Assert.True(themes.ContainsKey("Light"), "ThemeDictionaries must contain 'Light'.");
        Assert.True(themes.ContainsKey("Dark"), "ThemeDictionaries must contain 'Dark'.");
        Assert.True(themes.ContainsKey("HighContrast"), "ThemeDictionaries must contain 'HighContrast'.");

        Dictionary<string, XElement> lightEntries = ReadKeyedElements(themes["Light"]);
        Dictionary<string, XElement> darkEntries = ReadKeyedElements(themes["Dark"]);
        Dictionary<string, XElement> highContrastEntries = ReadKeyedElements(themes["HighContrast"]);

        Assert.NotEmpty(lightEntries);
        Assert.Equal(
            lightEntries.Keys.OrderBy(k => k, StringComparer.Ordinal),
            darkEntries.Keys.OrderBy(k => k, StringComparer.Ordinal));

        foreach (string key in lightEntries.Keys)
        {
            Assert.Matches(ThemeColorOrBrushKeyPattern(), key);
        }

        foreach (string key in highContrastEntries.Keys)
        {
            Assert.Matches(ThemeColorOrBrushKeyPattern(), key);
        }

        string[] lightColorKeys = lightEntries.Keys.Where(k => k.EndsWith("Color", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        string[] lightBrushKeys = lightEntries.Keys.Where(k => k.EndsWith("Brush", StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        Assert.NotEmpty(lightColorKeys);
        Assert.Equal(
            lightColorKeys.Select(k => k[..^"Color".Length]),
            lightBrushKeys.Select(k => k[..^"Brush".Length]));

        Assert.Equal(
            lightBrushKeys,
            highContrastEntries.Keys.OrderBy(k => k, StringComparer.Ordinal));

        foreach (string key in lightColorKeys)
        {
            (byte aL, byte rL, byte gL, byte bL) = ParseXamlHexColor(lightEntries[key].Value.Trim());
            (byte aD, byte rD, byte gD, byte bD) = ParseXamlHexColor(darkEntries[key].Value.Trim());

            string brushKey = key[..^"Color".Length] + "Brush";
            Assert.Equal("SolidColorBrush", lightEntries[brushKey].Name.LocalName);
            Assert.Equal("SolidColorBrush", darkEntries[brushKey].Name.LocalName);

            string? lightBrushColor = lightEntries[brushKey].Attribute("Color")?.Value.Trim();
            string? darkBrushColor = darkEntries[brushKey].Attribute("Color")?.Value.Trim();
            Assert.NotNull(lightBrushColor);
            Assert.NotNull(darkBrushColor);
            Assert.Equal((aL, rL, gL, bL), ParseXamlHexColor(lightBrushColor));
            Assert.Equal((aD, rD, gD, bD), ParseXamlHexColor(darkBrushColor));
        }

        foreach (string brushKey in lightBrushKeys)
        {
            XElement hc = highContrastEntries[brushKey];
            Assert.Equal("SolidColorBrush", hc.Name.LocalName);
            string? hcColor = hc.Attribute("Color")?.Value.Trim();
            Assert.NotNull(hcColor);
            Assert.Matches(HighContrastSystemColorPattern(), hcColor);
        }

        // Verify adaptive contrast between Light and Dark for core surfaces/text matching Swift test.
        foreach (string key in new[] { "SvBgCanvasColor", "SvBgSurfaceColor", "SvTextPrimaryColor", "SvTextMutedColor", "SvBgSelectedColor" })
        {
            (_, byte rL, byte gL, byte bL) = ParseXamlHexColor(lightEntries[key].Value.Trim());
            (_, byte rD, byte gD, byte bD) = ParseXamlHexColor(darkEntries[key].Value.Trim());
            Assert.NotEqual((rL, gL, bL), (rD, gD, bD));
        }

        (_, byte crL, byte cgL, byte cbL) = ParseXamlHexColor(lightEntries["SvBgCanvasColor"].Value.Trim());
        (_, byte crD, byte cgD, byte cbD) = ParseXamlHexColor(darkEntries["SvBgCanvasColor"].Value.Trim());
        Assert.True(Math.Max(crL, Math.Max(cgL, cbL)) / 255.0 > 0.9);
        Assert.True(Math.Max(crD, Math.Max(cgD, cbD)) / 255.0 < 0.1);

        // Verify alpha-bearing tokens preserve #AARRGGBB byte ordering (not #RRGGBBAA).
        foreach (string alphaKey in new[] { "SvBorderHairlineColor", "SvBorderStrongColor", "SvAccentRingColor" })
        {
            Assert.True(lightEntries.ContainsKey(alphaKey), $"Expected alpha color '{alphaKey}'.");
            string lightHex = lightEntries[alphaKey].Value.Trim();
            string darkHex = darkEntries[alphaKey].Value.Trim();
            Assert.Equal(9, lightHex.Length);
            Assert.Equal(9, darkHex.Length);
            (byte aL, byte rL, byte gL, byte bL) = ParseXamlHexColor(lightHex);
            (byte aD, byte rD, byte gD, byte bD) = ParseXamlHexColor(darkHex);
            Assert.InRange(aL, (byte)1, (byte)254);
            Assert.InRange(aD, (byte)1, (byte)254);

            string baseColorKey = alphaKey.StartsWith("SvBorder", StringComparison.Ordinal)
                ? "SvTextPrimaryColor"
                : "SvAccentStrongColor";
            (_, byte brL, byte bgL, byte bbL) = ParseXamlHexColor(lightEntries[baseColorKey].Value.Trim());
            (_, byte brD, byte bgD, byte bbD) = ParseXamlHexColor(darkEntries[baseColorKey].Value.Trim());
            Assert.Equal((brL, bgL, bbL), (rL, gL, bL));
            Assert.Equal((brD, bgD, bbD), (rD, gD, bD));
        }

        // Fixed HUD colors live outside ThemeDictionaries so the floating pill stays dark in all themes.
        Dictionary<string, XElement> topLevel = ReadTopLevelResources(doc);
        string[] hudColorKeys = topLevel.Keys
            .Where(k => k.StartsWith("SvHud", StringComparison.Ordinal) && k.EndsWith("Color", StringComparison.Ordinal))
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToArray();
        Assert.True(hudColorKeys.Length >= 12, "Expected at least 12 fixed HUD Color tokens.");
        Assert.Contains("SvHudBgColor", hudColorKeys);
        Assert.Contains("SvHudBgBrush", topLevel.Keys);
        foreach (string hudColorKey in hudColorKeys)
        {
            string hudBrushKey = hudColorKey[..^"Color".Length] + "Brush";
            Assert.True(topLevel.ContainsKey(hudBrushKey), $"Missing HUD brush '{hudBrushKey}'.");
            Assert.Equal(
                ParseXamlHexColor(topLevel[hudColorKey].Value.Trim()),
                ParseXamlHexColor(topLevel[hudBrushKey].Attribute("Color")?.Value.Trim() ?? string.Empty));
        }
    }

    /// <summary>Asserts radii, spacing, icon metrics, motion durations, easing, and Inter typography resources are valid.</summary>
    [Fact]
    [Trait("Parity", "DesignSystemTests.interFont")]
    public void NonColorTokensAndTypographyResourcesArePresentAndValid()
    {
        XDocument doc = LoadTokensDocument();
        Dictionary<string, XElement> topLevel = ReadTopLevelResources(doc);

        string header = string.Join("\n", doc.Nodes().OfType<XComment>().Select(c => c.Value));
        Assert.Matches(TokensVersionPattern(), header);

        foreach (string radiusKey in ExpectedRadiusKeys)
        {
            Assert.True(topLevel.TryGetValue(radiusKey, out XElement? el), $"Missing radius '{radiusKey}'.");
            Assert.Equal("CornerRadius", el.Name.LocalName);
            double value = double.Parse(el.Value.Trim(), CultureInfo.InvariantCulture);
            Assert.True(value > 0 && double.IsFinite(value), $"Invalid radius '{radiusKey}': {el.Value}");
        }

        double previousSpace = 0;
        foreach (string spaceKey in ExpectedSpacingKeys)
        {
            Assert.True(topLevel.TryGetValue(spaceKey, out XElement? el), $"Missing spacing '{spaceKey}'.");
            Assert.Equal(XamlNs + "Double", el.Name);
            double value = double.Parse(el.Value.Trim(), CultureInfo.InvariantCulture);
            Assert.True(value > previousSpace && double.IsFinite(value), $"Spacing '{spaceKey}' must strictly increase.");
            previousSpace = value;
        }

        Assert.Equal(1.5, ReadDoubleResource(topLevel, "SvIconStroke"));
        double iconSmall = ReadDoubleResource(topLevel, "SvIconSmall");
        double iconDefault = ReadDoubleResource(topLevel, "SvIconDefault");
        Assert.True(iconSmall > 0 && iconSmall < iconDefault);

        TimeSpan fast = ReadMotionDuration(topLevel, "SvMotionFast");
        TimeSpan standard = ReadMotionDuration(topLevel, "SvMotionStandard");
        TimeSpan smooth = ReadMotionDuration(topLevel, "SvMotionSmooth");
        Assert.True(fast > TimeSpan.Zero && fast < standard && standard < smooth);

        double x1 = ReadDoubleResource(topLevel, "SvMotionEaseX1");
        double y1 = ReadDoubleResource(topLevel, "SvMotionEaseY1");
        double x2 = ReadDoubleResource(topLevel, "SvMotionEaseX2");
        double y2 = ReadDoubleResource(topLevel, "SvMotionEaseY2");
        Assert.InRange(x1, 0.0, 1.0);
        Assert.InRange(x2, 0.0, 1.0);
        Assert.True(double.IsFinite(y1) && double.IsFinite(y2));

        Assert.True(topLevel.TryGetValue("SvFontFamily", out XElement? fontFamily), "Missing SvFontFamily.");
        Assert.Equal("FontFamily", fontFamily.Name.LocalName);
        Assert.Equal("ms-appx:///Fonts/Inter-Variable.ttf#Inter", fontFamily.Value.Trim());

        string bundledFontPath = Path.Combine(FindWindowsRoot(), "Sources", "Resources", "Fonts", "Inter-Variable.ttf");
        Assert.True(File.Exists(bundledFontPath), $"Expected bundled font at '{bundledFontPath}'.");

        foreach (string role in ExpectedTypeRoles)
        {
            double size = ReadDoubleResource(topLevel, $"SvType{role}Size");
            double lineHeight = ReadDoubleResource(topLevel, $"SvType{role}LineHeight");
            Assert.True(size > 0 && lineHeight >= size, $"Invalid size/lineHeight for role '{role}'.");

            string weightKey = $"SvType{role}Weight";
            Assert.True(topLevel.TryGetValue(weightKey, out XElement? weightEl), $"Missing '{weightKey}'.");
            Assert.Equal("FontWeight", weightEl.Name.LocalName);
            string weight = weightEl.Value.Trim();
            Assert.Contains(weight, AllowedFontWeights);
        }

        Assert.Equal(22.0, ReadDoubleResource(topLevel, "SvTypeReadingLineHeight"));
    }

    /// <summary>Asserts every icon in SvaramIcons.xaml matches naming, valid path geometry, and header count parity.</summary>
    [Fact]
    [Trait("Parity", "DesignSystemTests.lucideIcons")]
    public void IconsDictionaryHasValidPathCommandsAndMatchesHeaderCount()
    {
        XDocument doc = LoadIconsDocument();
        string header = string.Join("\n", doc.Nodes().OfType<XComment>().Select(c => c.Value));
        Assert.Contains("lucide-static@", header, StringComparison.Ordinal);
        Assert.Contains("ISC", header, StringComparison.Ordinal);

        Match countMatch = HeaderIconCountPattern().Match(header);
        Assert.True(countMatch.Success, "Icons header comment must state '<count> icons'.");
        int declaredCount = int.Parse(countMatch.Groups[1].Value, CultureInfo.InvariantCulture);

        Dictionary<string, XElement> entries = ReadTopLevelResources(doc);
        Assert.Equal(declaredCount, entries.Count);
        Assert.True(entries.Count >= 43, $"Expected at least 43 icons, found {entries.Count}.");

        foreach ((string key, XElement el) in entries)
        {
            Assert.Matches(IconKeyPattern(), key);
            Assert.Equal(XamlNs + "String", el.Name);
            string pathData = el.Value.Trim();
            Assert.True(
                TryValidatePathData(pathData, out string? error),
                $"Icon '{key}' has invalid path data: {error}");
        }

        foreach (string expected in ExpectedIconKeys)
        {
            Assert.True(entries.ContainsKey(expected), $"Missing expected icon '{expected}'.");
        }
    }

    /// <summary>Verifies the XAML path validator rejects empty, non-M, malformed, arc, and Unicode inputs.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("L 10 10")]
    [InlineData("M 10")]
    [InlineData("M 10 10 C 1 2 3 4 5")]
    [InlineData("M 10 10 A 4 4 0 0 1 18 10")]
    [InlineData("M 10 10 Q 12 14 16 10")]
    [InlineData("M 10 10 Z 42")]
    [InlineData("M NaN 10")]
    [InlineData("नमस्ते తెలుగు 🎙️ e\u0301")]
    public void PathDataValidatorRejectsInvalidOrNonNormalizedInputs(string pathData)
    {
        bool ok = TryValidatePathData(pathData, out _);
        Assert.False(ok);
    }

    /// <summary>Verifies the XAML path validator never throws and is stable on arbitrary and large inputs.</summary>
    [Fact]
    public void PathDataValidatorIsDeterministicAndNeverThrowsOnArbitraryInputs()
    {
        const string alphabet = "MLCZ 0123456789.-+eNaNनमस्तेతెలుగు\u0301";
        var rng = new Random(20261130);
        for (int i = 0; i < 1000; i++)
        {
            int length = rng.Next(0, 64);
            char[] buffer = new char[length];
            for (int j = 0; j < length; j++)
            {
                buffer[j] = alphabet[rng.Next(alphabet.Length)];
            }

            string candidate = new(buffer);
            bool first = TryValidatePathData(candidate, out string? err1);
            bool second = TryValidatePathData(candidate, out string? err2);
            Assert.Equal(first, second);
            Assert.Equal(err1, err2);
        }

        string longValid = string.Join(" ", Enumerable.Repeat("M 2 2 L 22 22 C 18 4 6 20 12 12 Z", 200));
        Assert.True(TryValidatePathData(longValid, out string? longErr), longErr);
    }

    private static bool TryValidatePathData(string pathData, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(pathData))
        {
            error = "Path data is empty.";
            return false;
        }

        string[] tokens = pathData.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0 || !string.Equals(tokens[0], "M", StringComparison.Ordinal))
        {
            error = "Path data must start with an absolute 'M' command.";
            return false;
        }

        int i = 0;
        while (i < tokens.Length)
        {
            string cmd = tokens[i++];
            int argCount = cmd switch
            {
                "M" => 2,
                "L" => 2,
                "C" => 6,
                "Z" => 0,
                _ => -1,
            };

            if (argCount < 0)
            {
                error = $"Unsupported command or unexpected token '{cmd}'.";
                return false;
            }

            if (i + argCount > tokens.Length)
            {
                error = $"Command '{cmd}' expected {argCount} numeric coordinates.";
                return false;
            }

            for (int j = 0; j < argCount; j++)
            {
                if (!double.TryParse(tokens[i++], NumberStyles.Float, CultureInfo.InvariantCulture, out double coord) ||
                    !double.IsFinite(coord))
                {
                    error = $"Invalid coordinate for command '{cmd}'.";
                    return false;
                }

                if (coord is < -8.0 or > 32.0)
                {
                    error = $"Coordinate {coord} outside 24x24 Lucide icon grid bounds.";
                    return false;
                }
            }
        }

        return true;
    }

    private static XDocument LoadTokensDocument() => XDocument.Load(TokensXamlPath());

    private static XDocument LoadIconsDocument() => XDocument.Load(IconsXamlPath());

    private static string TokensXamlPath() =>
        Path.Combine(FindWindowsRoot(), "Sources", "Frontend", "Design", "SvaramTokens.xaml");

    private static string IconsXamlPath() =>
        Path.Combine(FindWindowsRoot(), "Sources", "Frontend", "Design", "SvaramIcons.xaml");

    private static Dictionary<string, XElement> LoadThemeDictionaries(XDocument doc)
    {
        XElement root = doc.Root ?? throw new InvalidOperationException("Missing root ResourceDictionary.");
        XElement? container = root.Element(PresentationNs + "ResourceDictionary.ThemeDictionaries");
        Assert.NotNull(container);

        var dict = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (XElement themeDict in container.Elements(PresentationNs + "ResourceDictionary"))
        {
            string? key = themeDict.Attribute(KeyAttr)?.Value;
            Assert.False(string.IsNullOrWhiteSpace(key), "ThemeDictionary must specify x:Key.");
            Assert.True(dict.TryAdd(key!, themeDict), $"Duplicate ThemeDictionary '{key}'.");
        }

        return dict;
    }

    private static Dictionary<string, XElement> ReadTopLevelResources(XDocument doc)
    {
        XElement root = doc.Root ?? throw new InvalidOperationException("Missing root ResourceDictionary.");
        return ReadKeyedElements(root, ignoreElementName: PresentationNs + "ResourceDictionary.ThemeDictionaries");
    }

    private static Dictionary<string, XElement> ReadKeyedElements(XElement container, XName? ignoreElementName = null)
    {
        var dict = new Dictionary<string, XElement>(StringComparer.Ordinal);
        foreach (XElement el in container.Elements())
        {
            if (ignoreElementName is not null && el.Name == ignoreElementName)
            {
                continue;
            }

            string? key = el.Attribute(KeyAttr)?.Value;
            Assert.False(string.IsNullOrWhiteSpace(key), $"Element <{el.Name.LocalName}> is missing x:Key.");
            Assert.True(dict.TryAdd(key!, el), $"Duplicate x:Key '{key}'.");
        }

        return dict;
    }

    private static (byte A, byte R, byte G, byte B) ParseXamlHexColor(string hex)
    {
        Assert.Matches(HexColorPattern(), hex);
        string digits = hex[1..];
        if (digits.Length == 6)
        {
            return (
                255,
                byte.Parse(digits[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(digits[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(digits[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        return (
            byte.Parse(digits[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(digits[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(digits[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(digits[6..8], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    private static double ReadDoubleResource(Dictionary<string, XElement> resources, string key)
    {
        Assert.True(resources.TryGetValue(key, out XElement? el), $"Missing x:Double resource '{key}'.");
        Assert.Equal(XamlNs + "Double", el.Name);
        double value = double.Parse(el.Value.Trim(), CultureInfo.InvariantCulture);
        Assert.True(double.IsFinite(value), $"Resource '{key}' must be finite.");
        return value;
    }

    private static TimeSpan ReadMotionDuration(Dictionary<string, XElement> resources, string key)
    {
        Assert.True(resources.TryGetValue(key, out XElement? el), $"Missing motion string resource '{key}'.");
        Assert.Equal(XamlNs + "String", el.Name);
        string raw = el.Value.Trim();
        Assert.Matches(TimeSpanStringPattern(), raw);
        Assert.True(TimeSpan.TryParse(raw, CultureInfo.InvariantCulture, out TimeSpan parsed));
        return parsed;
    }

    private static string FindWindowsRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Svaram.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate 'Svaram.slnx' walking up from '{AppContext.BaseDirectory}'.");
    }

    [GeneratedRegex("^Sv[A-Z][A-Za-z0-9]*(Color|Brush)$")]
    private static partial Regex ThemeColorOrBrushKeyPattern();

    [GeneratedRegex(@"^\{ThemeResource SystemColor(Window|WindowText|Highlight|HighlightText|GrayText|ButtonFace)Color\}$")]
    private static partial Regex HighContrastSystemColorPattern();

    [GeneratedRegex("^#([0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$")]
    private static partial Regex HexColorPattern();

    [GeneratedRegex(@"^SvIcon[A-Z][A-Za-z0-9]*$")]
    private static partial Regex IconKeyPattern();

    [GeneratedRegex(@"v\d+\.\d+\.\d+")]
    private static partial Regex TokensVersionPattern();

    [GeneratedRegex(@"(\d+)\s+icons")]
    private static partial Regex HeaderIconCountPattern();

    [GeneratedRegex(@"^\d+:\d+:\d+\.\d{3}$")]
    private static partial Regex TimeSpanStringPattern();
}
