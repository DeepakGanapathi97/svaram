using Svaram.Models;
using Xunit;

namespace Svaram.Tests.Models;

/// <summary>Verifies the Windows executable categorization and browser lookup table.</summary>
public sealed class WindowsAppCatalogTests
{
    /// <summary>Asserts every Windows executable maps to its expected category.</summary>
    [Theory]
    [InlineData("code.exe", "Code / IDE")]
    [InlineData("cursor.exe", "Code / IDE")]
    [InlineData("windsurf.exe", "Code / IDE")]
    [InlineData("devenv.exe", "Code / IDE")]
    [InlineData("idea64.exe", "Code / IDE")]
    [InlineData("pycharm64.exe", "Code / IDE")]
    [InlineData("webstorm64.exe", "Code / IDE")]
    [InlineData("goland64.exe", "Code / IDE")]
    [InlineData("rider64.exe", "Code / IDE")]
    [InlineData("studio64.exe", "Code / IDE")]
    [InlineData("windowsterminal.exe", "Code / IDE")]
    [InlineData("wt.exe", "Code / IDE")]
    [InlineData("powershell.exe", "Code / IDE")]
    [InlineData("pwsh.exe", "Code / IDE")]
    [InlineData("cmd.exe", "Code / IDE")]
    [InlineData("wsl.exe", "Code / IDE")]
    [InlineData("chatgpt.exe", "AI Assistant")]
    [InlineData("claude.exe", "AI Assistant")]
    [InlineData("perplexity.exe", "AI Assistant")]
    [InlineData("copilot.exe", "AI Assistant")]
    [InlineData("olk.exe", "Email")]
    [InlineData("outlook.exe", "Email")]
    [InlineData("thunderbird.exe", "Email")]
    [InlineData("hxoutlook.exe", "Email")]
    [InlineData("slack.exe", "Messaging / Chat")]
    [InlineData("discord.exe", "Messaging / Chat")]
    [InlineData("ms-teams.exe", "Messaging / Chat")]
    [InlineData("teams.exe", "Messaging / Chat")]
    [InlineData("whatsapp.exe", "Messaging / Chat")]
    [InlineData("telegram.exe", "Messaging / Chat")]
    [InlineData("signal.exe", "Messaging / Chat")]
    [InlineData("notion.exe", "Notes / Docs")]
    [InlineData("obsidian.exe", "Notes / Docs")]
    [InlineData("onenote.exe", "Notes / Docs")]
    [InlineData("winword.exe", "Notes / Docs")]
    [InlineData("notepad.exe", "Notes / Docs")]
    [InlineData("figma.exe", "Notes / Docs")]
    [InlineData("linear.exe", "Notes / Docs")]
    public void WindowsExecutablesMapToExpectedCategory(string exeName, string expectedCategory)
    {
        Assert.Equal(expectedCategory, ActiveAppContext.Categorize(exeName, "Window App"));
        Assert.Equal(expectedCategory, WindowsAppCatalog.CategorizeExecutable(exeName, string.Empty));
        Assert.Equal(expectedCategory, ActiveAppContext.Categorize(exeName.ToUpperInvariant(), string.Empty));
        Assert.Equal(expectedCategory, ActiveAppContext.Categorize($"C:\\Program Files\\Vendor\\{exeName}", string.Empty));
    }

    /// <summary>Asserts every Windows browser executable is recognized by IsBrowserApp and WindowsAppCatalog.</summary>
    [Theory]
    [InlineData("chrome.exe")]
    [InlineData("msedge.exe")]
    [InlineData("firefox.exe")]
    [InlineData("brave.exe")]
    [InlineData("opera.exe")]
    [InlineData("vivaldi.exe")]
    [InlineData("arc.exe")]
    [InlineData("comet.exe")]
    public void WindowsBrowserExecutablesAreRecognized(string exeName)
    {
        ActiveAppContext context = new(appName: "Browser", bundleId: exeName);
        Assert.True(context.IsBrowserApp);
        Assert.True(WindowsAppCatalog.IsBrowserExecutable(exeName, string.Empty));
    }

    /// <summary>Asserts unknown executables and non-exe names stay General.</summary>
    [Theory]
    [InlineData("unknownapp.exe", "Unknown App")]
    [InlineData("calc.exe", "Calculator")]
    [InlineData("explorer.exe", "File Explorer")]
    [InlineData("winword", "Word")]
    [InlineData("notepad", "Notepad")]
    [InlineData("msedge", "Microsoft Edge")]
    [InlineData("code", "Code")]
    [InlineData("", "")]
    public void UnknownExecutablesStayGeneral(string bundleId, string appName)
    {
        Assert.Equal("General", ActiveAppContext.Categorize(bundleId, appName));
        Assert.Null(WindowsAppCatalog.CategorizeExecutable(bundleId, appName));
    }

    /// <summary>Asserts macOS keyword categorization always takes precedence over the Windows executable table.</summary>
    [Theory]
    [InlineData("com.apple.mail", "notepad.exe", "Email")]
    [InlineData("com.tinyspeck.slackmacgap", "winword.exe", "Messaging / Chat")]
    [InlineData("com.google.antigravity", "code.exe", "AI Assistant")]
    [InlineData("com.microsoft.VSCode", "outlook.exe", "Code / IDE")]
    [InlineData("notion.id", "cmd.exe", "Notes / Docs")]
    public void MacOSCategorizeAnswersAreNeverOverridden(string bundleId, string appName, string expected)
    {
        Assert.Equal(expected, ActiveAppContext.Categorize(bundleId, appName));
    }

    /// <summary>Asserts non-browser Windows executables without macOS keywords are not treated as browsers.</summary>
    [Theory]
    [InlineData("notepad.exe", "Notepad")]
    [InlineData("msedge", "Edge")]
    [InlineData("olk.exe", "Outlook")]
    public void NonBrowserExecutablesReturnFalseForIsBrowserApp(string bundleId, string appName)
    {
        ActiveAppContext context = new(appName: appName, bundleId: bundleId);
        Assert.False(context.IsBrowserApp);
    }
}
