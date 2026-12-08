using Xunit;

namespace Svaram.Tests;

/// <summary>Guards the Windows motion layer and the small parity fixes from the native-feel audit.</summary>
public sealed class MotionAndPolishSourceTests
{
    /// <summary>Tab swaps play the entrance motion and live bars ease on the compositor instead of resizing.</summary>
    [Fact]
    public void TabsEnterAndLiveBarsEase()
    {
        string shell = Read("Sources", "Frontend", "Features", "Shell", "HubShellView.cs");
        string bars = Read("Sources", "Frontend", "Components", "AcousticLiveBars.cs");

        Assert.Contains("SvaramMotion.PlayEntrance(nextView)", shell, StringComparison.Ordinal);
        Assert.Contains("SvaramMotion.AnimateScale(rect)", bars, StringComparison.Ordinal);
        Assert.DoesNotContain("_bars[i].Height =", bars, StringComparison.Ordinal);
    }

    /// <summary>Shared buttons carry Narrator names, the usage pill shows cost once, and the editor is leading-aligned.</summary>
    [Fact]
    public void AuditParityFixesStayInPlace()
    {
        string controls = Read("Sources", "Frontend", "Components", "SvaramUiControls.cs");
        string topBar = Read("Sources", "Frontend", "Features", "Shell", "TopCommandBarView.cs");
        string studio = Read("Sources", "Frontend", "Features", "Studio", "StudioView.cs");
        string appProject = Read("Sources", "App", "Svaram.App.csproj");

        Assert.Contains("AutomationProperties.SetName(button, name)", controls, StringComparison.Ordinal);
        Assert.DoesNotContain("TodayCostFormatted}", topBar, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment = HorizontalAlignment.Left,\n            VerticalAlignment = VerticalAlignment.Stretch,\n            MaxWidth = ReadingColumnWidth", studio.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("design-system/fonts", appProject, StringComparison.Ordinal);
        Assert.Contains("../Resources/Fonts/Inter-Variable.ttf", appProject, StringComparison.Ordinal);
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
