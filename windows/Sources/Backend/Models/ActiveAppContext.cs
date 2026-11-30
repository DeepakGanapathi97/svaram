using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Captures the active target application, window, and cursor text context for formatting.</summary>
[JsonConverter(typeof(ActiveAppContextJsonConverter))]
public sealed partial record ActiveAppContext
{
    private static readonly string[] BrowserSubstrings =
    [
        "chrome",
        "safari",
        "firefox",
        "microsoft edge",
        "edgemac",
        "brave",
        "opera",
        "orion",
        "vivaldi",
        "sigmaos",
        "comet",
        "company.thebrowser",
    ];

    /// <summary>Initializes an active application context snapshot.</summary>
    public ActiveAppContext(
        string appName,
        string bundleId = "",
        string category = "General",
        string windowTitle = "",
        string documentName = "",
        string selectedText = "",
        string surroundingText = "",
        bool isSecureField = false,
        int processIdentifier = 0)
    {
        AppName = appName ?? string.Empty;
        BundleId = bundleId ?? string.Empty;
        Category = category ?? "General";
        WindowTitle = windowTitle ?? string.Empty;
        DocumentName = documentName ?? string.Empty;
        SelectedText = selectedText ?? string.Empty;
        SurroundingText = surroundingText ?? string.Empty;
        IsSecureField = isSecureField;
        ProcessIdentifier = processIdentifier;
    }

    /// <summary>Gets the context representing Svaram's own Studio editor.</summary>
    public static ActiveAppContext Studio { get; } = new(
        appName: "Svaram Studio",
        bundleId: "com.deepakganapathi.svaram.studio",
        category: "Studio");

    /// <summary>Gets the fallback empty context matching macOS Swift ActiveAppContext.empty.</summary>
    public static ActiveAppContext Empty { get; } = new(
        appName: "Mac",
        bundleId: string.Empty,
        category: "General",
        windowTitle: string.Empty,
        documentName: string.Empty,
        selectedText: string.Empty,
        surroundingText: string.Empty,
        isSecureField: false,
        processIdentifier: 0);

    /// <summary>Gets the display name of the target application.</summary>
    public string AppName { get; init; }

    /// <summary>Gets the bundle identifier or lowercase Windows executable name.</summary>
    public string BundleId { get; init; }

    /// <summary>Gets the coarse application category.</summary>
    public string Category { get; init; }

    /// <summary>Gets the sanitized active window title.</summary>
    public string WindowTitle { get; init; }

    /// <summary>Gets the sanitized active document name or URL path.</summary>
    public string DocumentName { get; init; }

    /// <summary>Gets the currently selected text at the cursor.</summary>
    public string SelectedText { get; init; }

    /// <summary>Gets the surrounding text near the cursor.</summary>
    public string SurroundingText { get; init; }

    /// <summary>Gets a value indicating whether the focused control is a password or secure input field.</summary>
    public bool IsSecureField { get; init; }

    /// <summary>Gets the process identifier of the target window.</summary>
    public int ProcessIdentifier { get; init; }

    /// <summary>Gets a value indicating whether the target application is a known browser.</summary>
    public bool IsBrowserApp
    {
        get
        {
            string lower = $"{BundleId} {AppName}".ToLowerInvariant();
            for (int i = 0; i < BrowserSubstrings.Length; i++)
            {
                if (lower.Contains(BrowserSubstrings[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            if (ContainsBrowserToken(lower))
            {
                return true;
            }

            return WindowsAppCatalog.IsBrowserExecutable(BundleId, AppName);
        }
    }

    /// <summary>Gets the effective category inferred from window title or document when category is General or empty.</summary>
    public string EffectiveCategory
    {
        get
        {
            if (!string.Equals(Category, "General", StringComparison.Ordinal) && Category.Length > 0)
            {
                return Category;
            }

            string surfaceSignal = $"{WindowTitle} {DocumentName}".ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(surfaceSignal))
            {
                return Category;
            }

            if (surfaceSignal.Contains("gmail", StringComparison.Ordinal)
                || surfaceSignal.Contains("outlook", StringComparison.Ordinal)
                || surfaceSignal.Contains("fastmail", StringComparison.Ordinal)
                || surfaceSignal.Contains("superhuman", StringComparison.Ordinal)
                || surfaceSignal.Contains("inbox", StringComparison.Ordinal)
                || surfaceSignal.Contains("compose mail", StringComparison.Ordinal))
            {
                return "Email";
            }

            if (surfaceSignal.Contains("antigravity", StringComparison.Ordinal)
                || surfaceSignal.Contains("chatgpt", StringComparison.Ordinal)
                || surfaceSignal.Contains("claude", StringComparison.Ordinal)
                || surfaceSignal.Contains("gemini", StringComparison.Ordinal)
                || surfaceSignal.Contains("ai studio", StringComparison.Ordinal)
                || surfaceSignal.Contains("perplexity", StringComparison.Ordinal)
                || surfaceSignal.Contains("v0.dev", StringComparison.Ordinal))
            {
                return "AI Assistant";
            }

            if (surfaceSignal.Contains("github", StringComparison.Ordinal)
                || surfaceSignal.Contains("gitlab", StringComparison.Ordinal)
                || surfaceSignal.Contains("bitbucket", StringComparison.Ordinal)
                || surfaceSignal.Contains("pull request", StringComparison.Ordinal)
                || surfaceSignal.Contains("merge request", StringComparison.Ordinal)
                || surfaceSignal.Contains("stack overflow", StringComparison.Ordinal)
                || surfaceSignal.Contains("localhost", StringComparison.Ordinal)
                || surfaceSignal.Contains("127.0.0.1", StringComparison.Ordinal)
                || surfaceSignal.Contains("vscode", StringComparison.Ordinal)
                || CodeExtensionRegex().IsMatch(surfaceSignal))
            {
                return "Code / IDE";
            }

            if (surfaceSignal.Contains("slack", StringComparison.Ordinal)
                || surfaceSignal.Contains("discord", StringComparison.Ordinal)
                || surfaceSignal.Contains("microsoft teams", StringComparison.Ordinal)
                || surfaceSignal.Contains("whatsapp", StringComparison.Ordinal)
                || surfaceSignal.Contains("telegram", StringComparison.Ordinal))
            {
                return "Messaging / Chat";
            }

            if (surfaceSignal.Contains("notion", StringComparison.Ordinal)
                || surfaceSignal.Contains("google docs", StringComparison.Ordinal)
                || surfaceSignal.Contains("docs.google.", StringComparison.Ordinal)
                || surfaceSignal.Contains("sheets.google.", StringComparison.Ordinal)
                || surfaceSignal.Contains("slides.google.", StringComparison.Ordinal)
                || surfaceSignal.Contains("drive.google.", StringComparison.Ordinal)
                || surfaceSignal.Contains("confluence", StringComparison.Ordinal)
                || surfaceSignal.Contains("linear", StringComparison.Ordinal)
                || surfaceSignal.Contains("jira", StringComparison.Ordinal)
                || surfaceSignal.Contains("obsidian", StringComparison.Ordinal)
                || surfaceSignal.Contains("figma", StringComparison.Ordinal))
            {
                return "Notes / Docs";
            }

            return Category;
        }
    }

    /// <summary>Gets a human-readable surface description combining app, browser tab or document, and category.</summary>
    public string InferredSurface
    {
        get
        {
            string cat = EffectiveCategory;
            string app = AppName.Length == 0 ? "Active Application" : AppName;
            if (IsBrowserApp && !string.Equals(cat, "General", StringComparison.Ordinal))
            {
                string trimmedTitle = WindowTitle.Trim();
                if (trimmedTitle.Length > 0)
                {
                    return $"{app} [Browser Tab: {trimmedTitle}] ({cat})";
                }

                return $"{app} [Web App] ({cat})";
            }

            if (DocumentName.Length > 0)
            {
                return $"{app} — editing {DocumentName} ({cat})";
            }

            return $"{app} ({cat})";
        }
    }

    /// <summary>Categorizes an application using macOS keyword rules first, then Windows executable fallbacks.</summary>
    public static string Categorize(string bundleId, string appName)
    {
        string safeBundleId = bundleId ?? string.Empty;
        string safeAppName = appName ?? string.Empty;
        string lower = $"{safeBundleId} {safeAppName}".ToLowerInvariant();
        string appLower = safeAppName.Trim().ToLowerInvariant();

        if (lower.Contains("cursor", StringComparison.Ordinal)
            || lower.Contains("vscode", StringComparison.Ordinal)
            || lower.Contains("windsurf", StringComparison.Ordinal)
            || lower.Contains("xcode", StringComparison.Ordinal)
            || lower.Contains("terminal", StringComparison.Ordinal)
            || lower.Contains("iterm", StringComparison.Ordinal)
            || lower.Contains("warp", StringComparison.Ordinal)
            || lower.Contains("ghostty", StringComparison.Ordinal)
            || lower.Contains("zed", StringComparison.Ordinal)
            || lower.Contains("alacritty", StringComparison.Ordinal)
            || lower.Contains("kitty", StringComparison.Ordinal)
            || lower.Contains("jetbrains", StringComparison.Ordinal)
            || lower.Contains("intellij", StringComparison.Ordinal)
            || lower.Contains("pycharm", StringComparison.Ordinal)
            || lower.Contains("webstorm", StringComparison.Ordinal)
            || lower.Contains("goland", StringComparison.Ordinal)
            || lower.Contains("android studio", StringComparison.Ordinal))
        {
            return "Code / IDE";
        }

        if (lower.Contains("chatgpt", StringComparison.Ordinal)
            || lower.Contains("claude", StringComparison.Ordinal)
            || lower.Contains("antigravity", StringComparison.Ordinal)
            || lower.Contains("gemini", StringComparison.Ordinal)
            || lower.Contains("perplexity", StringComparison.Ordinal)
            || lower.Contains("ollama", StringComparison.Ordinal)
            || lower.Contains("lm studio", StringComparison.Ordinal))
        {
            return "AI Assistant";
        }

        if (lower.Contains("mail", StringComparison.Ordinal)
            || lower.Contains("outlook", StringComparison.Ordinal)
            || lower.Contains("superhuman", StringComparison.Ordinal)
            || lower.Contains("mimestream", StringComparison.Ordinal)
            || lower.Contains("readdle.smartemail", StringComparison.Ordinal)
            || string.Equals(appLower, "spark", StringComparison.Ordinal))
        {
            return "Email";
        }

        if (lower.Contains("slack", StringComparison.Ordinal)
            || lower.Contains("discord", StringComparison.Ordinal)
            || lower.Contains("teams", StringComparison.Ordinal)
            || lower.Contains("messages", StringComparison.Ordinal)
            || lower.Contains("whatsapp", StringComparison.Ordinal)
            || lower.Contains("telegram", StringComparison.Ordinal)
            || lower.Contains("whispersystems.signal", StringComparison.Ordinal)
            || string.Equals(appLower, "signal", StringComparison.Ordinal))
        {
            return "Messaging / Chat";
        }

        if (lower.Contains("notion", StringComparison.Ordinal)
            || lower.Contains("obsidian", StringComparison.Ordinal)
            || lower.Contains("notes", StringComparison.Ordinal)
            || lower.Contains("linear", StringComparison.Ordinal)
            || lower.Contains("confluence", StringComparison.Ordinal)
            || lower.Contains("figma", StringComparison.Ordinal)
            || lower.Contains("lukilabs.lukiapp", StringComparison.Ordinal)
            || string.Equals(appLower, "craft", StringComparison.Ordinal))
        {
            return "Notes / Docs";
        }

        return WindowsAppCatalog.CategorizeExecutable(safeBundleId, safeAppName) ?? "General";
    }

    /// <summary>Returns a copy of this context with window, document, selection, and secure-field details cleared.</summary>
    public ActiveAppContext WithoutCursorContext() => new(
        appName: AppName,
        bundleId: BundleId,
        category: Category,
        windowTitle: string.Empty,
        documentName: string.Empty,
        selectedText: string.Empty,
        surroundingText: string.Empty,
        isSecureField: false,
        processIdentifier: ProcessIdentifier);

    private static bool ContainsBrowserToken(string lower)
    {
        int i = 0;
        while (i < lower.Length)
        {
            while (i < lower.Length && !char.IsLetterOrDigit(lower[i]))
            {
                i++;
            }

            int start = i;
            while (i < lower.Length && char.IsLetterOrDigit(lower[i]))
            {
                i++;
            }

            if (i > start)
            {
                ReadOnlySpan<char> token = lower.AsSpan(start, i - start);
                if (token.SequenceEqual("arc") || token.SequenceEqual("dia"))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [GeneratedRegex(@"\.(?:swift|tsx?|py|go|rs)(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex CodeExtensionRegex();
}
