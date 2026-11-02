// Windows/src/Svaram.Platform/Context/AppCategoryMap.cs
// Maps Windows process names and window titles to Svaram semantic categories (matches macOS parity)

using System;

namespace Svaram.Platform.Context;

public static class AppCategoryMap
{
    public static string Categorize(string? processName, string? windowTitle = null)
    {
        var combined = $"{processName} {windowTitle}".ToLowerInvariant();

        if (combined.Contains("cursor") ||
            combined.Contains("code") ||
            combined.Contains("vscode") ||
            combined.Contains("devenv") ||
            combined.Contains("windsurf") ||
            combined.Contains("idea") ||
            combined.Contains("pycharm") ||
            combined.Contains("clion") ||
            combined.Contains("windowsterminal") ||
            combined.Contains("terminal") ||
            combined.Contains("powershell") ||
            combined.Contains("cmd.exe") ||
            combined.Contains("bash") ||
            combined.Contains("warp"))
        {
            return "Code / IDE";
        }

        if (combined.Contains("antigravity") ||
            combined.Contains("chatgpt") ||
            combined.Contains("claude") ||
            combined.Contains("copilot") ||
            combined.Contains("perplexity") ||
            combined.Contains("ai assistant"))
        {
            return "AI Assistant";
        }

        if (combined.Contains("outlook") ||
            combined.Contains("thunderbird") ||
            combined.Contains("mail") ||
            combined.Contains("superhuman"))
        {
            return "Email";
        }

        if (combined.Contains("slack") ||
            combined.Contains("teams") ||
            combined.Contains("discord") ||
            combined.Contains("whatsapp") ||
            combined.Contains("telegram") ||
            combined.Contains("signal") ||
            combined.Contains("messages"))
        {
            return "Messaging / Chat";
        }

        if (combined.Contains("notepad") ||
            combined.Contains("winword") ||
            combined.Contains("word") ||
            combined.Contains("onenote") ||
            combined.Contains("notion") ||
            combined.Contains("obsidian") ||
            combined.Contains("notes"))
        {
            return "Notes / Docs";
        }

        return "General";
    }
}
