using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Svaram.Core.Services;

/// <summary>
/// Pure UTF-16 balanced text extraction and context sanitization utilities mirroring macOS AccessibilityBridge.
/// </summary>
public static partial class ContextSanitizer
{
    public static string SanitizeWindowTitle(string? rawTitle, int maxLength = 180)
    {
        if (string.IsNullOrWhiteSpace(rawTitle)) return "";
        string collapsed = NewlineTabsRegex().Replace(rawTitle, " ");
        collapsed = MultiSpaceRegex().Replace(collapsed, " ").Trim();
        if (string.IsNullOrEmpty(collapsed)) return "";
        return collapsed.Length <= maxLength
            ? collapsed
            : collapsed[..maxLength].TrimEnd() + "...";
    }

    public static string SanitizeDocumentName(string? rawDoc)
    {
        if (string.IsNullOrWhiteSpace(rawDoc)) return "";
        string trimmed = rawDoc.Trim();
        string cleaned;

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            cleaned = uri.IsFile ? uri.LocalPath : (string.IsNullOrEmpty(uri.AbsolutePath) || uri.AbsolutePath == "/" ? uri.Host : uri.AbsolutePath);
        }
        else
        {
            int queryIdx = trimmed.IndexOf('?');
            cleaned = queryIdx >= 0 ? trimmed[..queryIdx] : trimmed;
        }

        string[] parts = cleaned.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        string compact = parts.Length >= 2
            ? $"{parts[^2]}/{parts[^1]}"
            : (parts.Length == 1 ? parts[0] : cleaned);

        compact = compact.Trim();
        return compact.Length <= 120 ? compact : compact[^120..];
    }

    public static string CapSelectedText(string? rawSelected, int maxChars = 1200)
    {
        if (string.IsNullOrWhiteSpace(rawSelected)) return "";
        string trimmed = rawSelected.Trim();
        return trimmed.Length <= maxChars
            ? trimmed
            : trimmed[..maxChars].TrimEnd() + "\n...[truncated]";
    }

    public static string ExtractBalancedSurroundingText(
        string? fullText,
        int? selectedLocationUtf16,
        int? selectedLengthUtf16 = null,
        int maxBeforeUtf16 = 500,
        int maxAfterUtf16 = 350,
        int maxTotalUtf16 = 1200)
    {
        if (string.IsNullOrEmpty(fullText)) return "";
        int totalLen = fullText.Length;
        if (totalLen <= maxTotalUtf16) return fullText;

        int rawStart;
        int rawEnd;

        if (selectedLocationUtf16.HasValue && selectedLocationUtf16.Value >= 0 && selectedLocationUtf16.Value <= totalLen)
        {
            int selLoc = selectedLocationUtf16.Value;
            int selLen = Math.Max(0, Math.Min(selectedLengthUtf16 ?? 0, totalLen - selLoc));
            int boundedSelEnd = Math.Min(selLoc + selLen, selLoc + Math.Max(0, maxTotalUtf16 - maxBeforeUtf16));
            rawStart = Math.Max(0, selLoc - maxBeforeUtf16);
            rawEnd = Math.Min(totalLen, Math.Max(boundedSelEnd + maxAfterUtf16, rawStart + Math.Min(maxTotalUtf16, totalLen - rawStart)));
            rawEnd = Math.Min(totalLen, Math.Min(rawEnd, rawStart + maxTotalUtf16));
        }
        else
        {
            int fallbackWindow = Math.Min(totalLen, maxBeforeUtf16 + maxAfterUtf16);
            rawStart = Math.Max(0, totalLen - fallbackWindow);
            rawEnd = totalLen;
        }

        // Adjust surrogate boundaries to avoid splitting UTF-16 surrogate pairs
        if (rawStart > 0 && rawStart < totalLen && char.IsLowSurrogate(fullText[rawStart]))
        {
            rawStart--;
        }
        if (rawEnd > 0 && rawEnd < totalLen && char.IsHighSurrogate(fullText[rawEnd - 1]))
        {
            rawEnd++;
        }
        rawStart = Math.Clamp(rawStart, 0, totalLen);
        rawEnd = Math.Clamp(rawEnd, rawStart, totalLen);

        string snippet = fullText[rawStart..rawEnd];
        if (rawStart > 0) snippet = "... " + snippet;
        if (rawEnd < totalLen) snippet += " ...";
        return snippet;
    }

    [GeneratedRegex(@"[\r\n\t]+")]
    private static partial Regex NewlineTabsRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpaceRegex();
}
