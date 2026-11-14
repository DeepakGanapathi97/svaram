namespace Svaram.Core.Models;

public sealed record ActiveAppContext(
    string AppName,
    int? ProcessId,
    string ProcessName,
    string WindowTitle,
    string DocumentName,
    string FocusedRole,
    string FocusedControlTitle,
    string SelectedText,
    string SurroundingTextBefore,
    string SurroundingTextAfter,
    string WindowCategory,
    bool IsSecureField,
    DateTimeOffset CapturedAt)
{
    public static ActiveAppContext Empty { get; } = new(
        AppName: "Windows",
        ProcessId: null,
        ProcessName: string.Empty,
        WindowTitle: string.Empty,
        DocumentName: string.Empty,
        FocusedRole: string.Empty,
        FocusedControlTitle: string.Empty,
        SelectedText: string.Empty,
        SurroundingTextBefore: string.Empty,
        SurroundingTextAfter: string.Empty,
        WindowCategory: "General",
        IsSecureField: false,
        CapturedAt: DateTimeOffset.UtcNow);

    public string SurroundingText => string.Concat(SurroundingTextBefore, SurroundingTextAfter);

    public ActiveAppContext WithoutCursorContext() => this with
    {
        WindowTitle = string.Empty,
        DocumentName = string.Empty,
        FocusedControlTitle = string.Empty,
        SelectedText = string.Empty,
        SurroundingTextBefore = string.Empty,
        SurroundingTextAfter = string.Empty,
        IsSecureField = false
    };

    public bool IsBrowserApp
    {
        get
        {
            string lower = $"{ProcessName} {AppName}".ToLowerInvariant();
            string[] tokens =
            [
                "chrome", "safari", "firefox", "arc", "msedge", "microsoft edge",
                "edge", "brave", "opera", "vivaldi", "zen", "comet"
            ];
            return tokens.Any(lower.Contains);
        }
    }

    public string EffectiveCategory
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(WindowCategory) &&
                !string.Equals(WindowCategory, "General", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(WindowCategory, "Browser", StringComparison.OrdinalIgnoreCase))
            {
                return WindowCategory;
            }

            string surfaceSignal = $"{WindowTitle} {DocumentName} {FocusedControlTitle}".Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(surfaceSignal))
            {
                return WindowCategory;
            }

            if (ContainsAny(surfaceSignal, "gmail", "outlook", "fastmail", "superhuman", "inbox", "compose mail", "proton mail", "zoho mail"))
            {
                return "Email";
            }

            if (ContainsAny(surfaceSignal, "antigravity", "chatgpt", "claude", "gemini", "ai studio", "aistudio", "perplexity", "v0.dev", "copilot", "grok", "deepseek", "poe.com"))
            {
                return "AI Assistant";
            }

            if (ContainsAny(surfaceSignal,
                "github", "gitlab", "bitbucket", "pull request", "merge request",
                "stack overflow", "localhost", "127.0.0.1", "vscode", "replit", "codesandbox",
                ".swift", ".cs", ".tsx", ".ts ", ".py", ".go", ".rs", ".xaml"))
            {
                return "Code / IDE";
            }

            if (ContainsAny(surfaceSignal, "slack", "discord", "microsoft teams", "teams", "whatsapp", "telegram"))
            {
                return "Messaging / Chat";
            }

            if (ContainsAny(surfaceSignal, "notion", "google docs", "docs.google", "confluence", "linear", "jira", "obsidian", "figma", "asana", "trello"))
            {
                return "Notes / Docs";
            }

            return WindowCategory;
        }
    }

    public string InferredSurface
    {
        get
        {
            string cat = EffectiveCategory;
            string app = string.IsNullOrWhiteSpace(AppName) ? "Active Application" : AppName;
            if (IsBrowserApp && !string.Equals(cat, "General", StringComparison.OrdinalIgnoreCase))
            {
                string trimmedTitle = WindowTitle.Trim();
                if (!string.IsNullOrEmpty(trimmedTitle))
                {
                    return $"{app} [Browser Tab: {trimmedTitle}] ({cat})";
                }
                return $"{app} [Web App] ({cat})";
            }

            if (!string.IsNullOrEmpty(DocumentName))
            {
                return $"{app} — editing {DocumentName} ({cat})";
            }

            return $"{app} ({cat})";
        }
    }

    public string SummaryDescription
    {
        get
        {
            List<string> parts = [AppName];
            if (!string.IsNullOrWhiteSpace(WindowTitle))
            {
                parts.Add($"\"{WindowTitle}\"");
            }
            if (!string.IsNullOrWhiteSpace(DocumentName) && !string.Equals(DocumentName, WindowTitle, StringComparison.Ordinal))
            {
                parts.Add($"doc: {DocumentName}");
            }
            if (!string.IsNullOrWhiteSpace(FocusedRole))
            {
                parts.Add($"({FocusedRole})");
            }
            return string.Join(" · ", parts);
        }
    }

    public static ActiveAppContext Create(
        string appName,
        int? processId = null,
        string processName = "",
        string windowTitle = "",
        string documentName = "",
        string focusedRole = "",
        string focusedControlTitle = "",
        string selectedText = "",
        string surroundingTextBefore = "",
        string surroundingTextAfter = "",
        bool isSecureField = false)
    {
        string safeApp = string.IsNullOrWhiteSpace(appName) ? "Windows" : appName.Trim();
        string safeTitle = SanitizeWindowTitle(windowTitle);
        string safeDoc = SanitizeDocumentName(documentName);
        string category = CategorizeApp(safeApp, processName, safeTitle);

        return new ActiveAppContext(
            AppName: safeApp,
            ProcessId: processId,
            ProcessName: processName ?? string.Empty,
            WindowTitle: safeTitle,
            DocumentName: safeDoc,
            FocusedRole: focusedRole ?? string.Empty,
            FocusedControlTitle: SanitizeWindowTitle(focusedControlTitle),
            SelectedText: isSecureField ? string.Empty : (selectedText ?? string.Empty),
            SurroundingTextBefore: isSecureField ? string.Empty : (surroundingTextBefore ?? string.Empty),
            SurroundingTextAfter: isSecureField ? string.Empty : (surroundingTextAfter ?? string.Empty),
            WindowCategory: category,
            IsSecureField: isSecureField,
            CapturedAt: DateTimeOffset.UtcNow);
    }

    public static string SanitizeWindowTitle(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string cleaned = new string(raw.Where(c => !char.IsControl(c) || c == ' ').ToArray()).Trim();
        return cleaned.Length > 140 ? cleaned[..140] : cleaned;
    }

    public static string SanitizeDocumentName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string trimmed = raw.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) && !string.IsNullOrWhiteSpace(uri.Scheme))
        {
            if (uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) ||
                uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
            {
                string cleanPath = uri.AbsolutePath.Length > 60 ? uri.AbsolutePath[..60] : uri.AbsolutePath;
                return $"{uri.Host}{cleanPath}";
            }

            if (uri.IsFile)
            {
                return Path.GetFileName(uri.LocalPath);
            }
        }

        string cleaned = SanitizeWindowTitle(trimmed);
        return cleaned.Length > 120 ? cleaned[..120] : cleaned;
    }

    public static string CategorizeApp(string appName, string processName = "", string windowTitle = "")
    {
        string combined = $"{appName} {processName}".ToLowerInvariant();
        string appLower = appName.Trim().ToLowerInvariant();

        if (ContainsAny(combined,
                "cursor", "vscode", "visual studio", "devenv", "xcode",
                "windsurf", "jetbrains", "intellij", "pycharm", "webstorm", "goland", "rider", "clion",
                "terminal", "windowsterminal", "powershell", "pwsh", "cmd", "iterm", "warp", "ghostty",
                "alacritty", "kitty", "wezterm", "zed", "android studio") ||
            string.Equals(processName.Trim(), "code", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(processName.Trim(), "code.exe", StringComparison.OrdinalIgnoreCase))
        {
            return "Code / IDE";
        }

        if (ContainsAny(combined, "chatgpt", "claude", "antigravity", "gemini", "perplexity", "copilot", "ollama", "lm studio"))
        {
            return "AI Assistant";
        }

        if (ContainsAny(combined, "mail", "outlook", "thunderbird", "olk", "superhuman", "mimestream") ||
            appLower == "spark")
        {
            return "Email";
        }

        if (ContainsAny(combined, "slack", "discord", "teams", "ms-teams", "messages", "whatsapp", "telegram", "signal") ||
            appLower == "signal")
        {
            return "Messaging / Chat";
        }

        if (ContainsAny(combined, "notion", "obsidian", "notes", "linear", "confluence", "figma", "word", "winword", "onenote", "notepad", "typora", "wordpad") ||
            appLower == "craft")
        {
            return "Notes / Docs";
        }

        return "General";
    }

    private static bool ContainsAny(string text, params string[] needles)
    {
        foreach (string needle in needles)
        {
            if (text.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
