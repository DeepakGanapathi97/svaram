using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Sanitizes model output by stripping unauthorized markdown stars while preserving code blocks and normalizing list markers.</summary>
public static partial class MarkdownSanitizer
{
    private const string SentinelOpenPrimary = "\uE001";
    private const string SentinelClosePrimary = "\uE002";
    private const string SentinelOpenSecondary = "\uF001";
    private const string SentinelCloseSecondary = "\uF002";
    private const string SentinelOpenTertiary = "\uF011";
    private const string SentinelCloseTertiary = "\uF012";

    private const string IcuWordClass = @"\w\p{M}\u200C\u200D";
    private const string LookBehindWord = $@"(?<![{IcuWordClass}/\\*])";
    private const string LookAheadWord = $@"(?![{IcuWordClass}/\\*])";
    private const string IcuLineStart = @"(?:^|(?<=\r)(?!\n)|(?<=[\v\f\u0085\u2028\u2029]))";
    private const string IcuLineEnd = @"(?:$|(?=\r\n)|(?=[\r\v\f\u0085\u2028\u2029]))";
    private const string IcuNonNewline = @"[^\r\n\v\f\u0085\u2028\u2029]";

    private const string ExplicitMarkdownRequestPattern =
        @"\b(?:format|output|write|render|convert|return|emit|send)\s+(?:it\s+|this\s+|the\s+["
        + IcuWordClass
        + @"]+\s+|output\s+)?(?:in|as|with|to)\s+(?:standard\s+)?markdown\b"
        + @"|\b(?:use|add|include|keep)\s+(?:markdown\s+(?:bold|formatting|headers?|headings?|stars?|bullets?|asterisks?)|bold\s+(?:headers?|headings?|labels?|titles?)|asterisk\s+bullets?|markdown\s+stars?)\b"
        + @"|\bmake\s+(?:headers?|headings?|titles?|labels?)\s+bold\b";

    private const string CustomBoldExamplePattern = @"\*\*[A-Za-z][^*\n`]{0,40}\*\*";
    private const string StarBulletPattern = $@"^([ \t]*)\*([ \t]+)({IcuNonNewline}*)(?:$|(?=[\r\v\f\u0085\u2028\u2029]\z))";
    private const string StarDanglingHeadingPattern = @"^([ \t]*)\*\*([A-Za-z][A-Za-z0-9 &/\-]{0,40}:)";
    private const string DoubledMarkerPattern = $@"{IcuLineStart}([ \t]*)[-•·][ \t]+[•·][ \t]+";
    private const string ColonDashPattern = $@":-[ \t]*{IcuLineEnd}";
    private const string LeadingAIDashPattern = $@"{IcuLineStart}([ \t]*)[—–][ \t]+";
    private const string PunctuationAIDashPattern = @"([.,:;!?])[ \t]*[—–][ \t]*";
    private const string TrailingAIDashPattern = $@"[ \t]*[—–][ \t]*{IcuLineEnd}";
    private const string InlineAIDashPattern = @"[ \t]*—[ \t]*|[ \t]+(?:–|--)[ \t]+";
    private const string SanitizeLineArtifactPattern = $@"{IcuLineStart}Line\s*\d+\+?\s*:\s*\[(ORIGINAL|DECISION):{IcuNonNewline}*?\]\s*{IcuLineEnd}";
    private const string SanitizeBareArtifactPattern = $@"{IcuLineStart}\[(ORIGINAL|DECISION):{IcuNonNewline}*?\]\s*{IcuLineEnd}";

    private const string TripleStarPattern = LookBehindWord + @"\*\*\*([^\s*/\n][^\n]*?[^\s*/\n]|[^\s*/\n])\*\*\*" + LookAheadWord;
    private const string BoldStarPattern = LookBehindWord + @"\*\*(?![\s*/])([^\n]*?[^\s*/\n\\]|[^\s*/\n\\])\*\*" + LookAheadWord;

    private static readonly string[] MarkdownCueSubstrings =
    [
        "markdown",
        "bold",
        "star",
        "asterisk",
        "bullet",
        "header",
        "heading",
    ];

    private static readonly string[] NegationCues =
    [
        "don't ",
        "do not ",
        "never ",
        "without ",
        "not ",
        "avoid ",
    ];

    private static readonly string[] ForbidMarkdownCues =
    [
        "no bold",
        "without bold",
        "no markdown",
        "zero markdown",
        "avoid markdown",
        "never emit markdown",
        "never use markdown",
        "never add markdown",
        "no asterisks",
        "zero asterisks",
        "avoid asterisks",
    ];

    private static readonly string[] ExplicitCustomMarkdownCues =
    [
        "in markdown",
        "as markdown",
        "markdown bold",
        "bold headers",
        "bold headings",
    ];

    private static readonly (string Open, string Close)[] SentinelCandidates =
    [
        (SentinelOpenPrimary, SentinelClosePrimary),
        (SentinelOpenSecondary, SentinelCloseSecondary),
        (SentinelOpenTertiary, SentinelCloseTertiary),
    ];

    /// <summary>Determines whether markdown star formatting is explicitly authorized by speech or custom instruction.</summary>
    // macOS: MarkdownSanitizer.shouldAllowMarkdownStars
    public static bool ShouldAllowMarkdownStars(
        ActiveAppContext? appContext = null,
        string customInstruction = "",
        string spokenOrSourceText = "",
        bool isCustomInstructionExplicit = false)
    {
        _ = appContext;
        string lowerText = (spokenOrSourceText ?? string.Empty).ToLowerInvariant();
        if (ContainsAnyOrdinal(lowerText, MarkdownCueSubstrings))
        {
            foreach (Match match in ExplicitMarkdownRequestRegex().Matches(lowerText))
            {
                int prefixStart = Math.Max(0, match.Index - 24);
                string prefix = lowerText[prefixStart..match.Index];
                if (!ContainsAnyOrdinal(prefix, NegationCues))
                {
                    return true;
                }
            }
        }

        if (isCustomInstructionExplicit)
        {
            string trimmedCustom = (customInstruction ?? string.Empty).Trim();
            if (trimmedCustom.Length > 0)
            {
                string customLower = trimmedCustom.ToLowerInvariant();
                if (!ContainsAnyOrdinal(customLower, ForbidMarkdownCues))
                {
                    if (trimmedCustom.Contains("**", StringComparison.Ordinal)
                        && CustomBoldExampleRegex().IsMatch(trimmedCustom))
                    {
                        return true;
                    }

                    if (ContainsAnyOrdinal(customLower, ExplicitCustomMarkdownCues))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Removes unauthorized markdown asterisks while keeping fenced code, inline code, comments, math, globs, and pointers intact.</summary>
    // macOS: MarkdownSanitizer.stripUnauthorizedMarkdownStars
    public static string StripUnauthorizedMarkdownStars(
        string text,
        bool allowMarkdownStars = false)
    {
        string safeText = text ?? string.Empty;
        if (allowMarkdownStars || !safeText.Contains('*'))
        {
            return safeText;
        }

        (string sentinelOpen, string sentinelClose) = SelectSentinels(safeText);
        (string masked, List<string> protectedTokens) = MaskProtectedCode(safeText, sentinelOpen, sentinelClose);

        string[] lines = masked.Split('\n');
        bool inBlockComment = false;
        Regex bulletRegex = StarBulletRegex();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string trimmed = TrimHorizontalWhitespace(line);
            int openCommentIdx = line.IndexOf("/*", StringComparison.Ordinal);
            bool enteredComment = openCommentIdx >= 0
                && !line.AsSpan(openCommentIdx + 2).Contains("*/", StringComparison.Ordinal);

            if (inBlockComment)
            {
                if (line.Contains("*/", StringComparison.Ordinal))
                {
                    inBlockComment = false;
                }

                continue;
            }

            if (enteredComment)
            {
                inBlockComment = true;
                continue;
            }

            if (!trimmed.StartsWith("*/", StringComparison.Ordinal)
                && !trimmed.StartsWith("/*", StringComparison.Ordinal)
                && line.Contains('*'))
            {
                lines[i] = bulletRegex.Replace(line, "$1-$2$3");
            }
        }

        char sentinelOpenChar = sentinelOpen[0];
        (Regex nestedRegex, Regex italicRegex) = SelectSentinelStarRegexes(sentinelOpen);
        Regex tripleRegex = TripleStarRegex();
        Regex boldRegex = BoldStarRegex();
        Regex danglingRegex = StarDanglingHeadingRegex();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (!line.Contains('*'))
            {
                continue;
            }

            if (line.Contains("***", StringComparison.Ordinal))
            {
                if (HasNestedBoldItalicCandidate(line, sentinelOpenChar))
                {
                    line = nestedRegex.Replace(line, "$1$2");
                }

                if (HasTripleStarCandidate(line))
                {
                    line = tripleRegex.Replace(line, "$1");
                }
            }

            for (int pass = 0; pass < 3; pass++)
            {
                string updated = line;
                if (updated.Contains("**", StringComparison.Ordinal) && HasBoldStarCandidate(updated))
                {
                    updated = boldRegex.Replace(updated, "$1");
                }

                if (updated.Contains('*') && HasItalicStarCandidate(updated, sentinelOpenChar))
                {
                    updated = italicRegex.Replace(updated, "$1");
                }

                if (string.Equals(updated, line, StringComparison.Ordinal))
                {
                    break;
                }

                line = updated;
            }

            if (line.Contains("**", StringComparison.Ordinal))
            {
                Match match = danglingRegex.Match(line);
                if (match.Success)
                {
                    string suffix = line[(match.Index + match.Length)..];
                    if (!suffix.Contains("**", StringComparison.Ordinal))
                    {
                        line = danglingRegex.Replace(line, "$1$2");
                    }
                }
            }

            lines[i] = line;
        }

        string result = string.Join('\n', lines);
        for (int tokenIdx = 0; tokenIdx < protectedTokens.Count; tokenIdx++)
        {
            result = result.Replace(
                $"{sentinelOpen}{tokenIdx}{sentinelClose}",
                protectedTokens[tokenIdx],
                StringComparison.Ordinal);
        }

        return result;
    }

    /// <summary>Normalizes doubled list markers and colons followed by a trailing dash.</summary>
    // macOS: MarkdownSanitizer.normalizeListMarkers
    public static string NormalizeListMarkers(string text)
    {
        string result = text ?? string.Empty;
        if (result.Contains('•') || result.Contains('·'))
        {
            result = DoubledMarkerRegex().Replace(result, "$1- ");
        }

        if (result.Contains(":-", StringComparison.Ordinal))
        {
            result = ColonDashRegex().Replace(result, ":");
        }

        return result;
    }

    /// <summary>Replaces AI-inserted em dashes, spaced en dashes, and spaced `--` dashes in prose while preserving code blocks.</summary>
    // macOS: MarkdownSanitizer.stripAIDashes
    public static string StripAIDashes(string text, bool allowAIDashes = false)
    {
        string safeText = text ?? string.Empty;
        if (allowAIDashes
            || (!safeText.Contains('—')
                && !safeText.Contains('–')
                && !safeText.Contains(" -- ", StringComparison.Ordinal)))
        {
            return safeText;
        }

        (string sentinelOpen, string sentinelClose) = SelectSentinels(safeText);
        (string result, List<string> protectedTokens) = MaskProtectedCode(safeText, sentinelOpen, sentinelClose);

        result = LeadingAIDashRegex().Replace(result, "$1- ");
        result = PunctuationAIDashRegex().Replace(result, "$1 ");
        result = TrailingAIDashRegex().Replace(result, string.Empty);
        result = InlineAIDashRegex().Replace(result, ", ");

        for (int tokenIdx = 0; tokenIdx < protectedTokens.Count; tokenIdx++)
        {
            result = result.Replace(
                $"{sentinelOpen}{tokenIdx}{sentinelClose}",
                protectedTokens[tokenIdx],
                StringComparison.Ordinal);
        }

        return result;
    }

    /// <summary>Trims whitespace, clears silence markers and prompt tag leaks, strips unauthorized stars, and normalizes list markers.</summary>
    // macOS: MarkdownSanitizer.sanitizeOutput
    public static string SanitizeOutput(string text, bool allowMarkdownStars = false)
    {
        string result = (text ?? string.Empty).Trim();
        if (IsSilentToken(result))
        {
            return string.Empty;
        }

        if (result.Contains("[ORIGINAL:", StringComparison.Ordinal)
            || result.Contains("[DECISION:", StringComparison.Ordinal))
        {
            if (result.Contains("Line", StringComparison.Ordinal))
            {
                result = SanitizeLineArtifactRegex().Replace(result, string.Empty);
            }

            result = SanitizeBareArtifactRegex().Replace(result, string.Empty);
        }

        result = StripUnauthorizedMarkdownStars(result, allowMarkdownStars);
        result = NormalizeListMarkers(result);
        return result.Trim();
    }

    /// <summary>Returns whether trimmed text represents an empty or silent sentinel marker.</summary>
    internal static bool IsSilentToken(string trimmed) =>
        string.Equals(trimmed, "[SILENT]", StringComparison.Ordinal)
        || string.Equals(trimmed, "`[SILENT]`", StringComparison.Ordinal)
        || string.Equals(trimmed, "[silent]", StringComparison.OrdinalIgnoreCase);

    /// <summary>Trims only horizontal whitespace matching Foundation CharacterSet.whitespaces (Zs plus tab).</summary>
    internal static string TrimHorizontalWhitespace(string value)
    {
        int start = 0;
        while (start < value.Length && IsHorizontalWhitespace(value[start]))
        {
            start++;
        }

        int end = value.Length - 1;
        while (end >= start && IsHorizontalWhitespace(value[end]))
        {
            end--;
        }

        return start > end ? string.Empty : value[start..(end + 1)];
    }

    /// <summary>Returns whether a string contains an unpaired UTF-16 surrogate code unit.</summary>
    internal static bool ContainsLoneSurrogate(string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsHighSurrogate(c))
            {
                if (i + 1 >= text.Length || !char.IsLowSurrogate(text[i + 1]))
                {
                    return true;
                }

                i++;
            }
            else if (char.IsLowSurrogate(c))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHorizontalWhitespace(char ch) =>
        ch == '\t' || CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.SpaceSeparator;

    private static bool IsIcuWordSlashStar(char ch)
    {
        if (ch is '/' or '\\' or '*' or '_' or '\u200C' or '\u200D')
        {
            return true;
        }

        return CharUnicodeInfo.GetUnicodeCategory(ch) is
            UnicodeCategory.UppercaseLetter or
            UnicodeCategory.LowercaseLetter or
            UnicodeCategory.TitlecaseLetter or
            UnicodeCategory.ModifierLetter or
            UnicodeCategory.OtherLetter or
            UnicodeCategory.NonSpacingMark or
            UnicodeCategory.SpacingCombiningMark or
            UnicodeCategory.EnclosingMark or
            UnicodeCategory.DecimalDigitNumber or
            UnicodeCategory.ConnectorPunctuation;
    }

    private static bool IsValidItalicStartChar(char ch, char sentinelOpenChar)
    {
        if (ch == sentinelOpenChar || ch is '"' or '\'' or '(' || char.IsHighSurrogate(ch))
        {
            return true;
        }

        return CharUnicodeInfo.GetUnicodeCategory(ch) is
            UnicodeCategory.UppercaseLetter or
            UnicodeCategory.LowercaseLetter or
            UnicodeCategory.TitlecaseLetter or
            UnicodeCategory.ModifierLetter or
            UnicodeCategory.OtherLetter or
            UnicodeCategory.DecimalDigitNumber or
            UnicodeCategory.LetterNumber or
            UnicodeCategory.OtherNumber;
    }

    private static bool IsForbiddenNestedEndPreceder(char ch) =>
        char.IsWhiteSpace(ch)
        || ch is '*' or '/' or '+' or '-' or '=' or '<' or '>' or '|' or '&' or '(' or '[' or '{' or '\\';

    internal static bool HasNestedBoldItalicCandidate(string line, char sentinelOpenChar)
    {
        int firstOpen = -1;
        for (int i = 0; i <= line.Length - 6; i++)
        {
            if (line[i] == '*' && line[i + 1] == '*'
                && (i == 0 || !IsIcuWordSlashStar(line[i - 1]))
                && !char.IsWhiteSpace(line[i + 2])
                && line[i + 2] is not ('*' or '/'))
            {
                firstOpen = i;
                break;
            }
        }

        if (firstOpen < 0)
        {
            return false;
        }

        int lastClose = -1;
        for (int k = line.Length - 3; k >= firstOpen + 5; k--)
        {
            if (line[k] == '*' && line[k + 1] == '*' && line[k + 2] == '*'
                && (k + 3 == line.Length || !IsIcuWordSlashStar(line[k + 3]))
                && !IsForbiddenNestedEndPreceder(line[k - 1]))
            {
                lastClose = k;
                break;
            }
        }

        if (lastClose < 0)
        {
            return false;
        }

        for (int m = firstOpen + 3; m <= lastClose - 2; m++)
        {
            if (line[m] == '*' && IsValidItalicStartChar(line[m + 1], sentinelOpenChar))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasTripleStarCandidate(string line)
    {
        int firstOpen = -1;
        for (int i = 0; i <= line.Length - 7; i++)
        {
            if (line[i] == '*' && line[i + 1] == '*' && line[i + 2] == '*'
                && (i == 0 || !IsIcuWordSlashStar(line[i - 1]))
                && !char.IsWhiteSpace(line[i + 3])
                && line[i + 3] is not ('*' or '/'))
            {
                firstOpen = i;
                break;
            }
        }

        if (firstOpen < 0)
        {
            return false;
        }

        for (int k = line.Length - 3; k >= firstOpen + 4; k--)
        {
            if (line[k] == '*' && line[k + 1] == '*' && line[k + 2] == '*'
                && (k + 3 == line.Length || !IsIcuWordSlashStar(line[k + 3]))
                && !char.IsWhiteSpace(line[k - 1])
                && line[k - 1] is not ('*' or '/'))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasBoldStarCandidate(string line)
    {
        int firstOpen = -1;
        for (int i = 0; i <= line.Length - 5; i++)
        {
            if (line[i] == '*' && line[i + 1] == '*'
                && (i == 0 || !IsIcuWordSlashStar(line[i - 1]))
                && !char.IsWhiteSpace(line[i + 2])
                && line[i + 2] is not ('*' or '/'))
            {
                firstOpen = i;
                break;
            }
        }

        if (firstOpen < 0)
        {
            return false;
        }

        for (int k = line.Length - 2; k >= firstOpen + 3; k--)
        {
            if (line[k] == '*' && line[k + 1] == '*'
                && (k + 2 == line.Length || !IsIcuWordSlashStar(line[k + 2]))
                && !char.IsWhiteSpace(line[k - 1])
                && line[k - 1] is not ('*' or '/' or '\\'))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasItalicStarCandidate(string line, char sentinelOpenChar)
    {
        int firstOpen = -1;
        for (int i = 0; i <= line.Length - 3; i++)
        {
            if (line[i] == '*'
                && (i == 0 || !IsIcuWordSlashStar(line[i - 1]))
                && IsValidItalicStartChar(line[i + 1], sentinelOpenChar))
            {
                firstOpen = i;
                break;
            }
        }

        if (firstOpen < 0)
        {
            return false;
        }

        for (int k = line.Length - 1; k >= firstOpen + 2; k--)
        {
            if (line[k] == '*'
                && (k + 1 == line.Length || !IsIcuWordSlashStar(line[k + 1])))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsAnyOrdinal(string text, string[] candidates)
    {
        for (int i = 0; i < candidates.Length; i++)
        {
            if (text.Contains(candidates[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static (string Open, string Close) SelectSentinels(string text)
    {
        for (int i = 0; i < SentinelCandidates.Length; i++)
        {
            (string op, string cl) = SentinelCandidates[i];
            if (!text.Contains(op, StringComparison.Ordinal) && !text.Contains(cl, StringComparison.Ordinal))
            {
                return (op, cl);
            }
        }

        return (SentinelOpenPrimary, SentinelClosePrimary);
    }

    private static (string Masked, List<string> ProtectedTokens) MaskProtectedCode(
        string text,
        string sentinelOpen,
        string sentinelClose)
    {
        List<string> protectedTokens = [];
        StringBuilder masked = new(text.Length);
        int idx = 0;

        while (idx < text.Length)
        {
            if (text.AsSpan(idx).StartsWith("```", StringComparison.Ordinal))
            {
                int endIdx = text.IndexOf("```", idx + 3, StringComparison.Ordinal);
                if (endIdx >= 0)
                {
                    int endUpper = endIdx + 3;
                    int tokenIdx = protectedTokens.Count;
                    protectedTokens.Add(text[idx..endUpper]);
                    masked.Append(sentinelOpen).Append(tokenIdx).Append(sentinelClose);
                    idx = endUpper;
                    continue;
                }
            }

            if (text[idx] == '`')
            {
                int afterTick = idx + 1;
                int lineEnd = FindSwiftLineFeedIndex(text, afterTick);
                int closeTick = text.IndexOf('`', afterTick, lineEnd - afterTick);
                if (closeTick >= 0)
                {
                    int closeUpper = closeTick + 1;
                    int tokenIdx = protectedTokens.Count;
                    protectedTokens.Add(text[idx..closeUpper]);
                    masked.Append(sentinelOpen).Append(tokenIdx).Append(sentinelClose);
                    idx = closeUpper;
                    continue;
                }
            }

            masked.Append(text[idx]);
            idx++;
        }

        return (masked.ToString(), protectedTokens);
    }

    private static int FindSwiftLineFeedIndex(string text, int startIndex)
    {
        // Swift String treats "\r\n" as one Character, so firstIndex(of: "\n") skips CRLF pairs.
        int i = startIndex;
        while (i < text.Length)
        {
            int lf = text.IndexOf('\n', i);
            if (lf < 0)
            {
                return text.Length;
            }

            if (lf == 0 || text[lf - 1] != '\r')
            {
                return lf;
            }

            i = lf + 1;
        }

        return text.Length;
    }

    private static (Regex Nested, Regex Italic) SelectSentinelStarRegexes(string sentinelOpen) => sentinelOpen switch
    {
        SentinelOpenSecondary => (SecondaryNestedBoldItalicRegex(), SecondaryItalicStarRegex()),
        SentinelOpenTertiary => (TertiaryNestedBoldItalicRegex(), TertiaryItalicStarRegex()),
        _ => (PrimaryNestedBoldItalicRegex(), PrimaryItalicStarRegex()),
    };

    [GeneratedRegex(ExplicitMarkdownRequestPattern, RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitMarkdownRequestRegex();

    [GeneratedRegex(CustomBoldExamplePattern, RegexOptions.CultureInvariant)]
    private static partial Regex CustomBoldExampleRegex();

    [GeneratedRegex(StarBulletPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex StarBulletRegex();

    [GeneratedRegex(StarDanglingHeadingPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex StarDanglingHeadingRegex();

    [GeneratedRegex(DoubledMarkerPattern, RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    internal static partial Regex DoubledMarkerRegex();

    [GeneratedRegex(ColonDashPattern, RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    internal static partial Regex ColonDashRegex();

    [GeneratedRegex(LeadingAIDashPattern, RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    internal static partial Regex LeadingAIDashRegex();

    [GeneratedRegex(PunctuationAIDashPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex PunctuationAIDashRegex();

    [GeneratedRegex(TrailingAIDashPattern, RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    internal static partial Regex TrailingAIDashRegex();

    [GeneratedRegex(InlineAIDashPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex InlineAIDashRegex();

    [GeneratedRegex(SanitizeLineArtifactPattern, RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    internal static partial Regex SanitizeLineArtifactRegex();

    [GeneratedRegex(SanitizeBareArtifactPattern, RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    internal static partial Regex SanitizeBareArtifactRegex();

    [GeneratedRegex(TripleStarPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex TripleStarRegex();

    [GeneratedRegex(BoldStarPattern, RegexOptions.CultureInvariant)]
    internal static partial Regex BoldStarRegex();

    [GeneratedRegex(
        LookBehindWord + @"\*\*([^\s*/\n][^\n]*?)\*([\p{L}\p{N}""'(\uE001][^\n]*?[^\s*/\n+\-=<>|&(\[{\\])\*\*\*" + LookAheadWord,
        RegexOptions.CultureInvariant)]
    internal static partial Regex PrimaryNestedBoldItalicRegex();

    [GeneratedRegex(
        LookBehindWord + @"\*([\p{L}\p{N}""'(\uE001](?:[^\n]*?[^\s*/\n+\-=<>|&(\[{\\])?)\*" + LookAheadWord,
        RegexOptions.CultureInvariant)]
    internal static partial Regex PrimaryItalicStarRegex();

    [GeneratedRegex(
        LookBehindWord + @"\*\*([^\s*/\n][^\n]*?)\*([\p{L}\p{N}""'(\uF001][^\n]*?[^\s*/\n+\-=<>|&(\[{\\])\*\*\*" + LookAheadWord,
        RegexOptions.CultureInvariant)]
    internal static partial Regex SecondaryNestedBoldItalicRegex();

    [GeneratedRegex(
        LookBehindWord + @"\*([\p{L}\p{N}""'(\uF001](?:[^\n]*?[^\s*/\n+\-=<>|&(\[{\\])?)\*" + LookAheadWord,
        RegexOptions.CultureInvariant)]
    internal static partial Regex SecondaryItalicStarRegex();

    [GeneratedRegex(
        LookBehindWord + @"\*\*([^\s*/\n][^\n]*?)\*([\p{L}\p{N}""'(\uF011][^\n]*?[^\s*/\n+\-=<>|&(\[{\\])\*\*\*" + LookAheadWord,
        RegexOptions.CultureInvariant)]
    internal static partial Regex TertiaryNestedBoldItalicRegex();

    [GeneratedRegex(
        LookBehindWord + @"\*([\p{L}\p{N}""'(\uF011](?:[^\n]*?[^\s*/\n+\-=<>|&(\[{\\])?)\*" + LookAheadWord,
        RegexOptions.CultureInvariant)]
    internal static partial Regex TertiaryItalicStarRegex();
}
