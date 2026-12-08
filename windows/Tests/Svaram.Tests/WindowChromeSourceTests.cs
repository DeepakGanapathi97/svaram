using Xunit;

namespace Svaram.Tests;

/// <summary>
/// Guards the Windows 11 window integration: Mica and a merged title bar on the hub window, and a
/// transparent, borderless, shadowed floating pill on the monitor of the app being dictated into.
/// </summary>
public sealed class WindowChromeSourceTests
{
    /// <summary>The hub window extends into the title bar, applies Mica, and keeps top bar controls clickable.</summary>
    [Fact]
    public void HubWindowUsesMicaAndMergedTitleBar()
    {
        string controller = Read("Sources", "Frontend", "Features", "Shell", "WindowChromeController.cs");
        string mainWindow = Read("Sources", "App", "MainWindow.xaml.cs");

        Assert.Contains("new WindowChromeController(this, _shellView)", mainWindow, StringComparison.Ordinal);
        Assert.Contains("ExtendsContentIntoTitleBar = true", controller, StringComparison.Ordinal);
        Assert.Contains("MicaController.IsSupported()", controller, StringComparison.Ordinal);
        Assert.Contains("new MicaBackdrop", controller, StringComparison.Ordinal);
        Assert.Contains("SetTitleBar(", controller, StringComparison.Ordinal);
        Assert.Contains("NonClientRegionKind.Passthrough", controller, StringComparison.Ordinal);
        Assert.Contains("RightInset", controller, StringComparison.Ordinal);
        Assert.Contains("ButtonHoverBackgroundColor", controller, StringComparison.Ordinal);
    }

    /// <summary>The pill window is transparent and borderless, casts a shadow, animates, and follows the foreground monitor.</summary>
    [Fact]
    public void FloatingPillFloatsAsTransparentShadowedCapsule()
    {
        string window = Read("Sources", "App", "FloatingPillWindow.xaml.cs");
        string control = Read("Sources", "Frontend", "Features", "FloatingPill", "FloatingPillControl.cs");
        string helper = Read("Sources", "Backend", "Platform", "FloatingWindowHelper.cs");

        Assert.Contains("SystemBackdrop = new TransparentBackdrop()", window, StringComparison.Ordinal);
        Assert.Contains("AnimateIn()", window, StringComparison.Ordinal);
        Assert.Contains("AnimateOut(", window, StringComparison.Ordinal);
        Assert.Contains("new ThemeShadow()", control, StringComparison.Ordinal);
        Assert.Contains("DWMWCP_DONOTROUND", helper, StringComparison.Ordinal);
        Assert.Contains("DWMWA_BORDER_COLOR", helper, StringComparison.Ordinal);
        Assert.Contains("GetForegroundWindow()", helper, StringComparison.Ordinal);
    }

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindWindowsRoot(), .. parts]));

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
