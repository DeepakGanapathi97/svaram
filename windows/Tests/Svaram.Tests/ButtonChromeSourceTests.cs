using System.Text.RegularExpressions;
using Xunit;

namespace Svaram.Tests;

/// <summary>
/// Guards the shared Svaram button chrome on Windows: one place clears the default WinUI
/// button visuals, buttons show hover, press, disabled, and keyboard focus like macOS,
/// and motion reads the design tokens and honors the system animation setting.
/// </summary>
public sealed class ButtonChromeSourceTests
{
    /// <summary>No view outside the shared helper overrides WinUI button brush resources.</summary>
    [Fact]
    public void OnlySharedChromeHelperOverridesWinUiButtonBrushes()
    {
        string frontend = Path.Combine(FindWindowsRoot(), "Sources", "Frontend");
        string helper = Path.Combine(frontend, "Components", "SvaramUiControls.cs");

        List<string> offenders = Directory
            .EnumerateFiles(frontend, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => !string.Equals(path, helper, StringComparison.Ordinal))
            .Where(path => File.ReadAllText(path).Contains("Resources[\"Button", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(frontend, path))
            .ToList();

        Assert.True(offenders.Count == 0, $"Use SvaramUiControls.ApplyFlatChrome instead of button resource overrides in: {string.Join(", ", offenders)}");
    }

    /// <summary>The shared helper clears the theme border thickness and every state brush.</summary>
    [Fact]
    public void SharedChromeClearsBorderThicknessAndEveryStateBrush()
    {
        string source = ReadHelper();

        Assert.Contains("public static void ApplyFlatChrome(", source, StringComparison.Ordinal);
        Assert.Contains("ButtonBorderThemeThickness", source, StringComparison.Ordinal);
        foreach (string state in new[] { string.Empty, "PointerOver", "Pressed", "Disabled" })
        {
            Assert.Contains($"\"ButtonBackground{state}\"", source, StringComparison.Ordinal);
            Assert.Contains($"\"ButtonBorderBrush{state}\"", source, StringComparison.Ordinal);
        }
    }

    /// <summary>Buttons react to hover, press, disabled, and keyboard focus like the macOS button style.</summary>
    [Fact]
    public void ButtonsTrackPointerPressAndKeyboardFocusLikeMacOS()
    {
        string source = ReadHelper();

        Assert.Contains("ButtonBase.IsPointerOverProperty", source, StringComparison.Ordinal);
        Assert.Contains("ButtonBase.IsPressedProperty", source, StringComparison.Ordinal);
        Assert.Contains("IsEnabledChanged", source, StringComparison.Ordinal);
        Assert.Contains("FocusVisualPrimaryBrush", source, StringComparison.Ordinal);
        Assert.Contains("SvAccentRingBrush", source, StringComparison.Ordinal);
        Assert.Contains("PressedScale = 0.98f", source, StringComparison.Ordinal);
        Assert.DoesNotContain("PointerEntered", source, StringComparison.Ordinal);
    }

    /// <summary>Motion durations come from the tokens and honor the Windows animation setting.</summary>
    [Fact]
    public void MotionDurationsMatchTokensAndRespectSystemAnimationSetting()
    {
        string windowsRoot = FindWindowsRoot();
        string tokens = File.ReadAllText(Path.Combine(windowsRoot, "Sources", "Frontend", "Design", "SvaramTokens.xaml"));
        string motion = File.ReadAllText(Path.Combine(windowsRoot, "Sources", "Frontend", "Design", "SvaramMotion.cs"));

        foreach ((string key, string constant) in new[]
        {
            ("SvMotionFast", "Fast"),
            ("SvMotionStandard", "Standard"),
            ("SvMotionSmooth", "Smooth"),
        })
        {
            Match token = Regex.Match(tokens, $"x:Key=\"{key}\">0:0:0\\.(\\d+)<");
            Assert.True(token.Success, $"Missing {key} in SvaramTokens.xaml.");
            int milliseconds = int.Parse(token.Groups[1].Value.PadRight(3, '0')[..3], System.Globalization.CultureInfo.InvariantCulture);
            Assert.Contains($"{constant} = TimeSpan.FromMilliseconds({milliseconds})", motion, StringComparison.Ordinal);
        }

        Assert.Contains("AnimationsEnabled", motion, StringComparison.Ordinal);
    }

    private static string ReadHelper() =>
        File.ReadAllText(Path.Combine(FindWindowsRoot(), "Sources", "Frontend", "Components", "SvaramUiControls.cs"));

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

        throw new InvalidOperationException($"Could not locate 'Svaram.slnx' walking up from '{AppContext.BaseDirectory}'.");
    }
}
