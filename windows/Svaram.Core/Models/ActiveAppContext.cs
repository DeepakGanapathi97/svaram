using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Svaram.Core.Models;

/// <summary>
/// Active window and accessibility context captured around the user's cursor.
/// </summary>
public sealed record ActiveAppContext(
    string AppName = "Windows",
    string ProcessName = "",
    string Category = "General",
    string WindowTitle = "",
    string DocumentName = "",
    string SelectedText = "",
    string SurroundingText = "",
    bool IsSecureField = false,
    bool IsElevated = false,
    int ProcessId = 0)
{
    public static readonly ActiveAppContext Empty = new();

    private static readonly string[] BrowserTokens =
    [
        "chrome", "msedge", "microsoft edge", "firefox", "brave", "opera",
        "vivaldi", "arc", "dia", "orion", "zen"
    ];

    private static readonly string[] TerminalProcesses =
    [
        "windowsterminal", "wt", "cmd", "powershell", "pwsh", "mintty",
        "conhost", "wsl", "wezterm-gui", "alacritty", "kitty", "warp"
    ];

    private static readonly Regex TokenSplitRegex = new(@"[\s\-_./\\()\[\]]+", RegexOptions.Compiled);
    private static readonly Regex CodeExtensionRegex = new(@"\.(swift|cs|xaml|axaml|ts|tsx|js|jsx|py|go|rs|kt|kts|cpp|c|h|json|sql|ps1)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public ActiveAppContext WithoutCursorContext() => this with
    {
        WindowTitle = "",
        DocumentName = "",
        SelectedText = "",
        SurroundingText = "",
        IsSecureField = false
    };

    public bool IsBrowserApp
    {
        get
        {
            string combined = $"{ProcessName} {AppName}".ToLowerInvariant();
            string[] tokens = TokenSplitRegex.Split(combined);
            foreach (string browser in BrowserTokens)
            {
                if (browser.Contains(' '))
                {
                    if (combined.Contains(browser, StringComparison.Ordinal)) return true;
                }
                else
                {
                    foreach (string token in tokens)
                    {
                        if (token == browser) return true;
                    }
                }
            }
            return false;
        }
    }

    public bool IsTerminalProcess
    {
        get
        {
            string proc = ProcessName.Trim().ToLowerInvariant();
            string app = AppName.Trim().ToLowerInvariant();
            foreach (string t in TerminalProcesses)
            {
                if (proc == t || app == t) return true;
            }
            return false;
        }
    }

    public string EffectiveCategory
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Category) && !string.Equals(Category, "General", StringComparison.OrdinalIgnoreCase))
            {
                return Category;
            }

            string signal = $"{WindowTitle} {DocumentName}".Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(signal))
            {
                return string.IsNullOrWhiteSpace(Category) ? "General" : Category;
            }

            if (signal.Contains("gmail") || signal.Contains("outlook") || signal.Contains("fastmail")
                || signal.Contains("superhuman") || signal.Contains("inbox") || signal.Contains("compose mail"))
            {
                return "Email";
            }

            if (signal.Contains("antigravity") || signal.Contains("chatgpt") || signal.Contains("claude")
                || signal.Contains("gemini") || signal.Contains("ai studio") || signal.Contains("perplexity"))
            {
                return "AI Assistant";
            }

            if (signal.Contains("github") || signal.Contains("gitlab") || signal.Contains("bitbucket")
                || signal.Contains("pull request") || signal.Contains("merge request")
                || signal.Contains("stack overflow") || signal.Contains("localhost")
                || signal.Contains("127.0.0.1") || signal.Contains("visual studio")
                || signal.Contains("vscode") || CodeExtensionRegex.IsMatch(signal))
            {
                return "Code / IDE";
            }

            if (signal.Contains("slack") || signal.Contains("discord")
                || signal.Contains("microsoft teams") || signal.Contains("whatsapp")
                || signal.Contains("telegram"))
            {
                return "Messaging / Chat";
            }

            if (signal.Contains("notion") || signal.Contains("google docs") || signal.Contains("google sheets")
                || signal.Contains("confluence") || signal.Contains("linear") || signal.Contains("jira")
                || signal.Contains("obsidian") || signal.Contains("figma"))
            {
                return "Notes / Docs";
            }

            return string.IsNullOrWhiteSpace(Category) ? "General" : Category;
        }
    }

    public string InferredSurface
    {
        get
        {
            string cat = EffectiveCategory;
            string app = string.IsNullOrWhiteSpace(AppName) ? "Active Application" : AppName;
            if (IsBrowserApp && !string.Equals(cat, "General", StringComparison.Ordinal))
            {
                string trimmedTitle = WindowTitle.Trim();
                return !string.IsNullOrEmpty(trimmedTitle)
                    ? $"{app} [Browser Tab: {trimmedTitle}] ({cat})"
                    : $"{app} [Web App] ({cat})";
            }
            if (!string.IsNullOrWhiteSpace(DocumentName))
            {
                return $"{app} - editing {DocumentName} ({cat})";
            }
            return $"{app} ({cat})";
        }
    }

    public static string Categorize(string processName, string appName)
    {
        string lower = $"{processName} {appName}".ToLowerInvariant();
        string appLower = appName.Trim().ToLowerInvariant();

        if (ContainsAny(lower, "cursor", "code", "windsurf", "devenv", "rider", "windowsterminal", "wt",
            "powershell", "pwsh", "cmd", "mintty", "zed", "alacritty", "kitty", "jetbrains",
            "intellij", "pycharm", "webstorm", "goland", "android studio"))
        {
            return "Code / IDE";
        }
        if (ContainsAny(lower, "chatgpt", "claude", "antigravity", "gemini", "perplexity", "ollama", "lm studio"))
        {
            return "AI Assistant";
        }
        if (ContainsAny(lower, "outlook", "olk", "thunderbird", "superhuman", "mail") || appLower == "spark")
        {
            return "Email";
        }
        if (ContainsAny(lower, "slack", "discord", "teams", "ms-teams", "whatsapp", "telegram", "signal"))
        {
            return "Messaging / Chat";
        }
        if (ContainsAny(lower, "notion", "obsidian", "onenote", "linear", "confluence", "figma", "winword", "word", "notepad"))
        {
            return "Notes / Docs";
        }
        return "General";
    }

    private static bool ContainsAny(string target, params string[] terms)
    {
        foreach (string term in terms)
        {
            if (target.Contains(term, StringComparison.Ordinal)) return true;
        }
        return false;
    }
}
