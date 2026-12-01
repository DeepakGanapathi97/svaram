using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Svaram.Models;

namespace Svaram.SystemServices;

/// <summary>Sanitizes target window metadata, selected text, and balanced UTF-16 surrounding text, and enforces capture budgets.</summary>
public static partial class ContextSanitizer
{
    /// <summary>macOS Accessibility password subrole/role identifier.</summary>
    // macOS: kAXSecureTextFieldSubrole
    public const string SecureSubroleToken = "AXSecureTextField";

    /// <summary>Default maximum grapheme-cluster length for sanitized window titles.</summary>
    // macOS: AccessibilityBridge.sanitizeWindowTitle maxLength
    public const int DefaultMaxWindowTitleLength = 180;

    /// <summary>Default maximum grapheme-cluster length for sanitized document names.</summary>
    // macOS: AccessibilityBridge.sanitizeDocumentName suffix(120)
    public const int DefaultMaxDocumentNameLength = 120;

    /// <summary>Default maximum grapheme-cluster length for selected text.</summary>
    // macOS: AccessibilityBridge.capSelectedText maxChars
    public const int DefaultMaxSelectedTextChars = 1200;

    /// <summary>Default UTF-16 look-behind radius around the cursor selection.</summary>
    // macOS: AccessibilityBridge.extractBalancedSurroundingText maxBeforeUTF16
    public const int DefaultMaxBeforeUtf16 = 500;

    /// <summary>Default UTF-16 look-ahead radius after the cursor selection.</summary>
    // macOS: AccessibilityBridge.extractBalancedSurroundingText maxAfterUTF16
    public const int DefaultMaxAfterUtf16 = 350;

    /// <summary>Default maximum UTF-16 length for extracted surrounding text.</summary>
    // macOS: AccessibilityBridge.extractBalancedSurroundingText maxTotalUTF16
    public const int DefaultMaxTotalUtf16 = 1200;

    /// <summary>Default timeout budget for enriching active application context.</summary>
    // macOS: AccessibilityBridge.captureContextAsync budgetMs = 180
    public static readonly TimeSpan DefaultCaptureBudget = TimeSpan.FromMilliseconds(180);

    /// <summary>Minimum timeout floor enforced when capturing enriched context.</summary>
    // macOS: AccessibilityBridge.captureContextAsync max(50, budgetMs)
    public static readonly TimeSpan MinimumCaptureBudget = TimeSpan.FromMilliseconds(50);

    /// <summary>Returns whether a macOS AX subrole or role marks a password or secure input field.</summary>
    // macOS: AccessibilityBridge.isSecureSubrole
    public static bool IsSecureSubrole(string? subrole, string? role) =>
        string.Equals(subrole, SecureSubroleToken, StringComparison.Ordinal)
        || string.Equals(role, SecureSubroleToken, StringComparison.Ordinal);

    /// <summary>Returns whether a focused control is a password field via Windows UIA IsPassword or AX tokens.</summary>
    public static bool IsSecureField(bool isPassword, string? subrole = null, string? role = null) =>
        isPassword || IsSecureSubrole(subrole, role);

    /// <summary>Collapses control whitespace, trims, and caps window titles to <paramref name="maxLength"/> grapheme clusters.</summary>
    // macOS: AccessibilityBridge.sanitizeWindowTitle
    public static string SanitizeWindowTitle(string? rawTitle, int maxLength = DefaultMaxWindowTitleLength)
    {
        if (rawTitle is null)
        {
            return string.Empty;
        }

        string collapsed = NewlinesAndTabsRegex().Replace(rawTitle, " ");
        collapsed = MultipleWhitespaceRegex().Replace(collapsed, " ").Trim();
        if (collapsed.Length == 0)
        {
            return string.Empty;
        }

        int safeMax = Math.Max(0, maxLength);
        List<int> boundaries = GetGraphemeStartIndices(collapsed);
        if (boundaries.Count <= safeMax)
        {
            return collapsed;
        }

        int cutEnd = safeMax == 0 ? 0 : boundaries[safeMax];
        return collapsed[..cutEnd].Trim() + "...";
    }

    /// <summary>Strips query tokens from paths and query/fragment tokens from URLs, retaining at most the final two path segments.</summary>
    // macOS: AccessibilityBridge.sanitizeDocumentName
    public static string SanitizeDocumentName(string? rawDocument)
    {
        string? rawDoc = rawDocument?.Trim();
        if (string.IsNullOrEmpty(rawDoc))
        {
            return string.Empty;
        }

        string cleaned = ExtractCleanedDocumentSource(rawDoc);

        string[] rawParts = cleaned.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string compact;
        if (rawParts.Length >= 2)
        {
            compact = $"{rawParts[^2]}/{rawParts[^1]}";
        }
        else if (rawParts.Length == 1)
        {
            compact = rawParts[0];
        }
        else
        {
            compact = cleaned;
        }

        string trimmed = compact.Trim();
        List<int> boundaries = GetGraphemeStartIndices(trimmed);
        if (boundaries.Count <= DefaultMaxDocumentNameLength)
        {
            return trimmed;
        }

        int suffixStart = boundaries[boundaries.Count - DefaultMaxDocumentNameLength];
        return trimmed[suffixStart..];
    }

    /// <summary>Trims selected text and truncates beyond <paramref name="maxChars"/> grapheme clusters.</summary>
    // macOS: AccessibilityBridge.capSelectedText
    public static string CapSelectedText(string? rawSelected, int maxChars = DefaultMaxSelectedTextChars)
    {
        string trimmed = (rawSelected ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        int safeMax = Math.Max(0, maxChars);
        List<int> boundaries = GetGraphemeStartIndices(trimmed);
        if (boundaries.Count <= safeMax)
        {
            return trimmed;
        }

        int cutEnd = safeMax == 0 ? 0 : boundaries[safeMax];
        return trimmed[..cutEnd].Trim() + "\n...[truncated]";
    }

    /// <summary>Extracts a balanced UTF-16 window around the selection without splitting composed character sequences.</summary>
    // macOS: AccessibilityBridge.extractBalancedSurroundingText
    public static string ExtractBalancedSurroundingText(
        string? fullText,
        int? selectedLocationUtf16,
        int? selectedLengthUtf16 = null,
        int maxBeforeUtf16 = DefaultMaxBeforeUtf16,
        int maxAfterUtf16 = DefaultMaxAfterUtf16,
        int maxTotalUtf16 = DefaultMaxTotalUtf16)
    {
        string text = fullText ?? string.Empty;
        int totalLen = text.Length;
        if (totalLen == 0)
        {
            return string.Empty;
        }

        if (totalLen <= maxTotalUtf16)
        {
            return text;
        }

        int safeBefore = Math.Max(0, maxBeforeUtf16);
        int safeAfter = Math.Max(0, maxAfterUtf16);
        int safeTotal = Math.Max(0, maxTotalUtf16);

        if (selectedLocationUtf16 is int selLoc && selLoc >= 0 && selLoc <= totalLen)
        {
            int selLen = Math.Max(0, Math.Min(selectedLengthUtf16 ?? 0, totalLen - selLoc));
            int selEnd = selLoc + selLen;
            int boundedSelEnd = Math.Min(selEnd, selLoc + Math.Max(0, safeTotal - safeBefore));
            int rawStart = Math.Max(0, selLoc - safeBefore);
            int rawEnd = Math.Min(
                totalLen,
                Math.Max(boundedSelEnd + safeAfter, rawStart + Math.Min(safeTotal, totalLen - rawStart)));
            int clampedEnd = Math.Min(totalLen, Math.Min(rawEnd, rawStart + safeTotal));

            (int start, int length) = ExpandToComposedCharacterSequences(text, rawStart, Math.Max(0, clampedEnd - rawStart));
            string snippet = text.Substring(start, length);
            if (start > 0)
            {
                snippet = "... " + snippet;
            }

            if (start + length < totalLen)
            {
                snippet += " ...";
            }

            return snippet;
        }

        int fallbackWindow = Math.Min(totalLen, safeBefore + safeAfter);
        int fallbackStart = Math.Max(0, totalLen - fallbackWindow);
        (int tailStart, int tailLen) = ExpandToComposedCharacterSequences(text, fallbackStart, totalLen - fallbackStart);
        string tailSnippet = text.Substring(tailStart, tailLen);
        if (tailStart > 0)
        {
            tailSnippet = "... " + tailSnippet;
        }

        return tailSnippet;
    }

    /// <summary>Executes context enrichment against a bounded timeout budget and falls back to <paramref name="baseline"/>.</summary>
    // macOS: AccessibilityBridge.captureContextAsync
    public static async Task<ActiveAppContext> ExecuteWithBudgetAsync(
        ActiveAppContext baseline,
        Func<CancellationToken, Task<ActiveAppContext>> enrichAsync,
        TimeSpan budget,
        TimeProvider? timeProvider = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(enrichAsync);
        cancellationToken.ThrowIfCancellationRequested();

        TimeProvider clock = timeProvider ?? TimeProvider.System;
        TimeSpan effectiveBudget = budget < MinimumCaptureBudget ? MinimumCaptureBudget : budget;

        CancellationTokenSource enrichCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using CancellationTokenSource delayCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        Task<ActiveAppContext> enrichTask;
        try
        {
            enrichTask = enrichAsync(enrichCts.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            enrichCts.Dispose();
            throw;
        }
        catch
        {
            enrichCts.Dispose();
            return baseline;
        }

        Task delayTask = Task.Delay(effectiveBudget, clock, delayCts.Token);

        Task winner = await Task.WhenAny(enrichTask, delayTask).ConfigureAwait(false);
        if (cancellationToken.IsCancellationRequested)
        {
            ObserveAndDisposeOnCompletion(enrichTask, enrichCts);
            throw new OperationCanceledException(cancellationToken);
        }

        if (ReferenceEquals(winner, enrichTask))
        {
            await delayCts.CancelAsync().ConfigureAwait(false);
            enrichCts.Dispose();
            if (enrichTask.IsCompletedSuccessfully)
            {
                ActiveAppContext? result = await enrichTask.ConfigureAwait(false);
                return result ?? baseline;
            }

            return baseline;
        }

        await enrichCts.CancelAsync().ConfigureAwait(false);
        ObserveAndDisposeOnCompletion(enrichTask, enrichCts);
        return baseline;
    }

    private static void ObserveAndDisposeOnCompletion(Task<ActiveAppContext> task, CancellationTokenSource cts)
    {
        if (task.IsCompleted)
        {
            _ = task.Exception;
            cts.Dispose();
            return;
        }

        _ = task.ContinueWith(
            static (completedTask, state) =>
            {
                _ = completedTask.Exception;
                ((CancellationTokenSource)state!).Dispose();
            },
            cts,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private static string ExtractCleanedDocumentSource(string rawDoc)
    {
        // Windows: handle drive-letter paths, UNC paths, Windows file: URLs, and backslash paths
        // before generic URL parsing so "C:" is never parsed as a URL scheme and user/server names never leak.
        if (TryExtractWindowsDocumentSource(rawDoc, out string windowsCleaned))
        {
            return windowsCleaned;
        }

        Match schemeMatch = SchemePrefixRegex().Match(rawDoc);
        if (!schemeMatch.Success)
        {
            int qIdx = rawDoc.IndexOf('?');
            return qIdx >= 0 ? rawDoc[..qIdx] : rawDoc;
        }

        string rest = rawDoc[(schemeMatch.Length)..];

        int qOrHash = rest.IndexOfAny(['?', '#']);
        string withoutQueryOrFrag = qOrHash >= 0 ? rest[..qOrHash] : rest;

        string pathPart;
        string hostPart = string.Empty;
        if (withoutQueryOrFrag.StartsWith("//", StringComparison.Ordinal))
        {
            string afterSlashes = withoutQueryOrFrag[2..];
            int pathSlash = afterSlashes.IndexOf('/');
            string authority;
            if (pathSlash >= 0)
            {
                authority = afterSlashes[..pathSlash];
                pathPart = afterSlashes[pathSlash..];
            }
            else
            {
                authority = afterSlashes;
                pathPart = string.Empty;
            }

            int atIdx = authority.LastIndexOf('@');
            string hostAndPort = atIdx >= 0 ? authority[(atIdx + 1)..] : authority;
            hostPart = StripPort(hostAndPort);
        }
        else
        {
            pathPart = withoutQueryOrFrag;
        }

        string decodedPath = PercentDecodeUtf8(pathPart);
        if (decodedPath.Length > 0)
        {
            return decodedPath;
        }

        string decodedHost = PercentDecodeUtf8(hostPart);
        return decodedHost.Length > 0 ? decodedHost : rawDoc;
    }

    private static bool TryExtractWindowsDocumentSource(string rawDoc, out string cleaned)
    {
        if (rawDoc.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = ExtractFileUrlSource(rawDoc);
            return true;
        }

        // Windows: normalize Win32 device namespaces before drive, UNC, and query stripping.
        string working = StripWin32DevicePrefix(rawDoc);
        bool isDrivePath = IsDriveLetterPath(working);
        bool isUncPath = working.StartsWith(@"\\", StringComparison.Ordinal);
        bool hasMultiCharScheme = SchemePrefixRegex().Match(rawDoc) is { Success: true } schemeMatch
            && schemeMatch.Groups[1].Length >= 2;
        bool hasBackslash = !hasMultiCharScheme && rawDoc.Contains('\\', StringComparison.Ordinal);

        if (!isDrivePath && !isUncPath && !hasBackslash)
        {
            cleaned = string.Empty;
            return false;
        }

        string normalized = working.Replace('\\', '/');
        // Windows: keep '#' in plain filesystem paths (for example C# folders); fragments only belong to URLs.
        int cutoff = normalized.IndexOf('?');
        string withoutQuery = cutoff >= 0 ? normalized[..cutoff] : normalized;

        if (IsDriveLetterPath(withoutQuery))
        {
            cleaned = CollapseAllSlashesToRoot(withoutQuery[2..]);
            return true;
        }

        if (isUncPath || withoutQuery.StartsWith("//", StringComparison.Ordinal))
        {
            cleaned = DropUncServer(withoutQuery);
            return true;
        }

        cleaned = withoutQuery;
        return true;
    }

    private static string ExtractFileUrlSource(string rawDoc)
    {
        string rest = rawDoc["file:".Length..];
        int cutoff = rest.IndexOfAny(['?', '#']);
        string withoutQuery = (cutoff >= 0 ? rest[..cutoff] : rest).Replace('\\', '/');

        string filePath;
        if (withoutQuery.StartsWith("//", StringComparison.Ordinal))
        {
            int slashIdx = withoutQuery.IndexOf('/', 2);
            filePath = slashIdx >= 0 ? withoutQuery[slashIdx..] : string.Empty;
        }
        else
        {
            filePath = withoutQuery;
        }

        string decoded = PercentDecodeUtf8(filePath).Replace('\\', '/');

        // Windows: drop drive letter (/C:/... or C:/...) or UNC server (//server/...) from file: URLs.
        if (decoded.Length >= 3
            && decoded[0] == '/'
            && char.IsAsciiLetter(decoded[1])
            && decoded[2] == ':'
            && (decoded.Length == 3 || decoded[3] == '/'))
        {
            return CollapseAllSlashesToRoot(decoded[3..]);
        }

        if (decoded.Length >= 2
            && char.IsAsciiLetter(decoded[0])
            && decoded[1] == ':'
            && (decoded.Length == 2 || decoded[2] == '/'))
        {
            return CollapseAllSlashesToRoot(decoded[2..]);
        }

        if (decoded.StartsWith("//", StringComparison.Ordinal))
        {
            return DropUncServer(decoded);
        }

        return decoded;
    }

    private static string StripWin32DevicePrefix(string rawDoc)
    {
        if (rawDoc.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return @"\\" + rawDoc[8..];
        }

        if (rawDoc.StartsWith(@"\\?\", StringComparison.Ordinal)
            || rawDoc.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            return rawDoc[4..];
        }

        return rawDoc;
    }

    private static bool IsDriveLetterPath(string value) =>
        value.Length >= 3
        && char.IsAsciiLetter(value[0])
        && value[1] == ':'
        && value[2] is '\\' or '/';

    private static string CollapseAllSlashesToRoot(string path)
    {
        if (path.Length == 0 || path.Trim('/') is { Length: 0 })
        {
            return "/";
        }

        return path;
    }

    private static string DropUncServer(string normalizedUnc)
    {
        int serverStart = 0;
        while (serverStart < normalizedUnc.Length && normalizedUnc[serverStart] == '/')
        {
            serverStart++;
        }

        int slashAfterServer = normalizedUnc.IndexOf('/', serverStart);
        if (slashAfterServer < 0)
        {
            return string.Empty;
        }

        string remainder = normalizedUnc[slashAfterServer..];
        return remainder.Trim('/').Length == 0 ? "/" : remainder;
    }

    private static string StripPort(string hostAndPort)
    {
        if (hostAndPort.StartsWith('['))
        {
            int closeBracket = hostAndPort.IndexOf(']');
            return closeBracket > 0 ? hostAndPort[..(closeBracket + 1)] : hostAndPort;
        }

        int colonIdx = hostAndPort.IndexOf(':');
        return colonIdx >= 0 ? hostAndPort[..colonIdx] : hostAndPort;
    }

    private static string PercentDecodeUtf8(string input)
    {
        if (!input.Contains('%', StringComparison.Ordinal))
        {
            return input;
        }

        StringBuilder sb = new(input.Length);
        List<byte> octets = [];
        int i = 0;
        while (i < input.Length)
        {
            if (input[i] == '%'
                && i + 2 < input.Length
                && TryHexByte(input[i + 1], input[i + 2], out byte b))
            {
                octets.Add(b);
                i += 3;
                continue;
            }

            if (octets.Count > 0)
            {
                sb.Append(Encoding.UTF8.GetString(octets.ToArray()));
                octets.Clear();
            }

            sb.Append(input[i]);
            i++;
        }

        if (octets.Count > 0)
        {
            sb.Append(Encoding.UTF8.GetString(octets.ToArray()));
        }

        return sb.ToString();
    }

    private static bool TryHexByte(char hi, char lo, out byte value)
    {
        int h = HexNibble(hi);
        int l = HexNibble(lo);
        if (h < 0 || l < 0)
        {
            value = 0;
            return false;
        }

        value = (byte)((h << 4) | l);
        return true;
    }

    private static int HexNibble(char ch) => ch switch
    {
        >= '0' and <= '9' => ch - '0',
        >= 'a' and <= 'f' => ch - 'a' + 10,
        >= 'A' and <= 'F' => ch - 'A' + 10,
        _ => -1,
    };

    private static (int Start, int Length) ExpandToComposedCharacterSequences(string text, int location, int length)
    {
        int totalLen = text.Length;
        if (location >= totalLen)
        {
            return (totalLen, 0);
        }

        List<int> starts = GetGraphemeStartIndices(text);
        int rangeEnd = Math.Min(totalLen, location + length);

        int startClusterIdx = FindClusterIndexContaining(starts, location);
        int expandedStart = starts[startClusterIdx];

        int endProbe = length == 0 ? location : Math.Max(location, rangeEnd - 1);
        int endClusterIdx = FindClusterIndexContaining(starts, endProbe);
        int expandedEnd = endClusterIdx + 1 < starts.Count ? starts[endClusterIdx + 1] : totalLen;

        return (expandedStart, Math.Max(0, expandedEnd - expandedStart));
    }

    private static int FindClusterIndexContaining(List<int> starts, int utf16Index)
    {
        int idx = starts.BinarySearch(utf16Index);
        return idx >= 0 ? idx : Math.Max(0, (~idx) - 1);
    }

    /// <summary>
    /// Computes extended grapheme cluster start indices, aligning with macOS ICU/Foundation behavior
    /// including Indic Virama conjuncts (UAX #29 GB9c) if the runtime's StringInfo splits them.
    /// </summary>
    private static List<int> GetGraphemeStartIndices(string text)
    {
        int[] baseStarts = StringInfo.ParseCombiningCharacters(text);
        List<int> merged = new(baseStarts.Length);

        for (int i = 0; i < baseStarts.Length; i++)
        {
            int start = baseStarts[i];

            if (merged.Count > 0 && ShouldJoinIndicConjunct(text, merged[^1], start))
            {
                continue;
            }

            merged.Add(start);
        }

        return merged;
    }

    private static bool ShouldJoinIndicConjunct(string text, int prevStart, int curStart)
    {
        if (!Rune.TryGetRuneAt(text, curStart, out Rune nextRune) || !IsIndicConsonant(nextRune))
        {
            return false;
        }

        // Check whether the preceding cluster ends with an Indic Virama/Halant linker.
        int scan = curStart - 1;
        while (scan >= prevStart)
        {
            char ch = text[scan];
            if (IsIndicVirama(ch))
            {
                return true;
            }

            if (ch is '\u200C' or '\u200D')
            {
                scan--;
                continue;
            }

            break;
        }

        return false;
    }

    private static bool IsIndicVirama(char ch) => ch switch
    {
        '\u094D' or '\u09CD' or '\u0A4D' or '\u0ACD' or '\u0B4D' or '\u0BCD' or '\u0C4D' or '\u0CCD' or '\u0D4D' => true,
        _ => false,
    };

    private static bool IsIndicConsonant(Rune rune) => rune.Value switch
    {
        (>= 0x0915 and <= 0x0939) or (>= 0x0958 and <= 0x095F) => true, // Devanagari
        (>= 0x0995 and <= 0x09B9) or (>= 0x09DC and <= 0x09DF) => true, // Bengali
        >= 0x0C15 and <= 0x0C39 => true,                                // Telugu
        >= 0x0B95 and <= 0x0BB9 => true,                                // Tamil
        >= 0x0C95 and <= 0x0CB9 => true,                                // Kannada
        >= 0x0D15 and <= 0x0D3A => true,                                // Malayalam
        _ => false,
    };

    [GeneratedRegex(@"[\r\n\t]+", RegexOptions.CultureInvariant)]
    private static partial Regex NewlinesAndTabsRegex();

    [GeneratedRegex(@"\s{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex MultipleWhitespaceRegex();

    [GeneratedRegex(@"^([A-Za-z][A-Za-z0-9+.-]*):", RegexOptions.CultureInvariant)]
    private static partial Regex SchemePrefixRegex();
}
