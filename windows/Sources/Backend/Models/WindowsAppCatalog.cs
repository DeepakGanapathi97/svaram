using System.Collections.Frozen;

namespace Svaram.Models;

// Windows: Consulted only after macOS keyword categorization returns "General" (and for
// Windows browser executable names) so macOS parity behavior is preserved and Windows .exe names map cleanly.
/// <summary>Maps Windows executable names to application categories and browser status.</summary>
public static class WindowsAppCatalog
{
    private static readonly FrozenDictionary<string, string> CategoryByExecutable =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["code.exe"] = "Code / IDE",
            ["cursor.exe"] = "Code / IDE",
            ["windsurf.exe"] = "Code / IDE",
            ["devenv.exe"] = "Code / IDE",
            ["idea64.exe"] = "Code / IDE",
            ["pycharm64.exe"] = "Code / IDE",
            ["webstorm64.exe"] = "Code / IDE",
            ["goland64.exe"] = "Code / IDE",
            ["rider64.exe"] = "Code / IDE",
            ["studio64.exe"] = "Code / IDE",
            ["windowsterminal.exe"] = "Code / IDE",
            ["wt.exe"] = "Code / IDE",
            ["powershell.exe"] = "Code / IDE",
            ["pwsh.exe"] = "Code / IDE",
            ["cmd.exe"] = "Code / IDE",
            ["wsl.exe"] = "Code / IDE",
            ["chatgpt.exe"] = "AI Assistant",
            ["claude.exe"] = "AI Assistant",
            ["perplexity.exe"] = "AI Assistant",
            ["copilot.exe"] = "AI Assistant",
            ["olk.exe"] = "Email",
            ["outlook.exe"] = "Email",
            ["thunderbird.exe"] = "Email",
            ["hxoutlook.exe"] = "Email",
            ["slack.exe"] = "Messaging / Chat",
            ["discord.exe"] = "Messaging / Chat",
            ["ms-teams.exe"] = "Messaging / Chat",
            ["teams.exe"] = "Messaging / Chat",
            ["whatsapp.exe"] = "Messaging / Chat",
            ["telegram.exe"] = "Messaging / Chat",
            ["signal.exe"] = "Messaging / Chat",
            ["notion.exe"] = "Notes / Docs",
            ["obsidian.exe"] = "Notes / Docs",
            ["onenote.exe"] = "Notes / Docs",
            ["winword.exe"] = "Notes / Docs",
            ["notepad.exe"] = "Notes / Docs",
            ["figma.exe"] = "Notes / Docs",
            ["linear.exe"] = "Notes / Docs",
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly FrozenSet<string> BrowserExecutableSet =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "chrome.exe",
            "msedge.exe",
            "firefox.exe",
            "brave.exe",
            "opera.exe",
            "vivaldi.exe",
            "arc.exe",
            "comet.exe",
        }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Gets the read-only lookup mapping lowercase Windows executable names to categories.</summary>
    public static IReadOnlyDictionary<string, string> ExecutableCategories => CategoryByExecutable;

    /// <summary>Gets the read-only set of lowercase Windows browser executable names.</summary>
    public static IReadOnlySet<string> BrowserExecutables => BrowserExecutableSet;

    /// <summary>Returns the Windows category for an executable bundle identifier or app name, or null if unknown.</summary>
    public static string? CategorizeExecutable(string? bundleId, string? appName)
    {
        if (TryNormalizeExecutableName(bundleId, out string exeFromBundle)
            && CategoryByExecutable.TryGetValue(exeFromBundle, out string? categoryFromBundle))
        {
            return categoryFromBundle;
        }

        if (TryNormalizeExecutableName(appName, out string exeFromApp)
            && CategoryByExecutable.TryGetValue(exeFromApp, out string? categoryFromApp))
        {
            return categoryFromApp;
        }

        return null;
    }

    /// <summary>Returns whether the executable bundle identifier or app name belongs to a known Windows browser.</summary>
    public static bool IsBrowserExecutable(string? bundleId, string? appName) =>
        (TryNormalizeExecutableName(bundleId, out string exeFromBundle) && BrowserExecutableSet.Contains(exeFromBundle))
        || (TryNormalizeExecutableName(appName, out string exeFromApp) && BrowserExecutableSet.Contains(exeFromApp));

    private static bool TryNormalizeExecutableName(string? candidate, out string executableName)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            executableName = string.Empty;
            return false;
        }

        string trimmed = candidate.Trim();
        int separatorIndex = trimmed.LastIndexOfAny(['/', '\\']);
        string fileName = separatorIndex >= 0 ? trimmed[(separatorIndex + 1)..] : trimmed;
        if (fileName.Length == 0)
        {
            executableName = string.Empty;
            return false;
        }

        executableName = fileName.ToLowerInvariant();
        return executableName.EndsWith(".exe", StringComparison.Ordinal);
    }
}
