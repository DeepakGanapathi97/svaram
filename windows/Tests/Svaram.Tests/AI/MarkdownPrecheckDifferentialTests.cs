using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FsCheck.Xunit;
using Svaram.AI;
using Xunit;

namespace Svaram.Tests.AI;

/// <summary>Differential tests proving MarkdownSanitizer's prechecks are conservative and match precheck-free reference output across 20,000+ cases each.</summary>
public sealed class MarkdownPrecheckDifferentialTests
{
    private const string FixedFsCheckReplaySeed = "4186155527825970845,10259250462395503973";

    private static readonly string[] RiskyLineAlphabet = BuildWeightedLineAlphabet();
    private static readonly string[] RiskyMultilineAlphabet = BuildWeightedMultilineAlphabet();

    /// <summary>Verifies HasNestedBoldItalicCandidate never returns false when any sentinel variant's NestedBoldItalic regex matches across 20,000 FsCheck lines.</summary>
    [Property(MaxTest = 20_000, Replay = FixedFsCheckReplaySeed)]
    public void NestedBoldItalicPrecheckIsConservativeAcross20kRiskyLines(
        byte s0, byte s1, byte s2, byte s3, byte s4, byte s5, byte s6, byte s7, byte lengthSelector)
    {
        string line = GenerateRiskyLine(PackSeed(s0, s1, s2, s3, s4, s5, s6, s7), lengthSelector);

        AssertPrecheckConservative(
            line,
            MarkdownSanitizer.HasNestedBoldItalicCandidate(line, '\uE001'),
            MarkdownSanitizer.PrimaryNestedBoldItalicRegex(),
            "NestedBoldItalic(Primary)");
        AssertPrecheckConservative(
            line,
            MarkdownSanitizer.HasNestedBoldItalicCandidate(line, '\uF001'),
            MarkdownSanitizer.SecondaryNestedBoldItalicRegex(),
            "NestedBoldItalic(Secondary)");
        AssertPrecheckConservative(
            line,
            MarkdownSanitizer.HasNestedBoldItalicCandidate(line, '\uF011'),
            MarkdownSanitizer.TertiaryNestedBoldItalicRegex(),
            "NestedBoldItalic(Tertiary)");
    }

    /// <summary>Verifies HasTripleStarCandidate never returns false when TripleStarRegex matches across 20,000 FsCheck lines.</summary>
    [Property(MaxTest = 20_000, Replay = FixedFsCheckReplaySeed)]
    public void TripleStarPrecheckIsConservativeAcross20kRiskyLines(
        byte s0, byte s1, byte s2, byte s3, byte s4, byte s5, byte s6, byte s7, byte lengthSelector)
    {
        string line = GenerateRiskyLine(PackSeed(s0, s1, s2, s3, s4, s5, s6, s7), lengthSelector);

        AssertPrecheckConservative(
            line,
            MarkdownSanitizer.HasTripleStarCandidate(line),
            MarkdownSanitizer.TripleStarRegex(),
            "TripleStar");
    }

    /// <summary>Verifies HasBoldStarCandidate never returns false when BoldStarRegex matches across 20,000 FsCheck lines.</summary>
    [Property(MaxTest = 20_000, Replay = FixedFsCheckReplaySeed)]
    public void BoldStarPrecheckIsConservativeAcross20kRiskyLines(
        byte s0, byte s1, byte s2, byte s3, byte s4, byte s5, byte s6, byte s7, byte lengthSelector)
    {
        string line = GenerateRiskyLine(PackSeed(s0, s1, s2, s3, s4, s5, s6, s7), lengthSelector);

        AssertPrecheckConservative(
            line,
            MarkdownSanitizer.HasBoldStarCandidate(line),
            MarkdownSanitizer.BoldStarRegex(),
            "BoldStar");
    }

    /// <summary>Verifies HasItalicStarCandidate never returns false when any sentinel variant's ItalicStar regex matches across 20,000 FsCheck lines.</summary>
    [Property(MaxTest = 20_000, Replay = FixedFsCheckReplaySeed)]
    public void ItalicStarPrecheckIsConservativeAcross20kRiskyLines(
        byte s0, byte s1, byte s2, byte s3, byte s4, byte s5, byte s6, byte s7, byte lengthSelector)
    {
        string line = GenerateRiskyLine(PackSeed(s0, s1, s2, s3, s4, s5, s6, s7), lengthSelector);

        AssertPrecheckConservative(
            line,
            MarkdownSanitizer.HasItalicStarCandidate(line, '\uE001'),
            MarkdownSanitizer.PrimaryItalicStarRegex(),
            "ItalicStar(Primary)");
        AssertPrecheckConservative(
            line,
            MarkdownSanitizer.HasItalicStarCandidate(line, '\uF001'),
            MarkdownSanitizer.SecondaryItalicStarRegex(),
            "ItalicStar(Secondary)");
        AssertPrecheckConservative(
            line,
            MarkdownSanitizer.HasItalicStarCandidate(line, '\uF011'),
            MarkdownSanitizer.TertiaryItalicStarRegex(),
            "ItalicStar(Tertiary)");
    }

    /// <summary>Verifies full MarkdownSanitizer output with prechecks equals the precheck-free reference implementation across 20,000 FsCheck inputs.</summary>
    [Property(MaxTest = 20_000, Replay = FixedFsCheckReplaySeed)]
    public void FullSanitizerMatchesPrecheckFreeReferenceAcross20kInputs(
        byte s0, byte s1, byte s2, byte s3, byte s4, byte s5, byte s6, byte s7, byte lengthSelector)
    {
        string input = GenerateRiskyText(PackSeed(s0, s1, s2, s3, s4, s5, s6, s7), lengthSelector, RiskyMultilineAlphabet);

        string actualStripped = MarkdownSanitizer.StripUnauthorizedMarkdownStars(input, allowMarkdownStars: false);
        string referenceStripped = ReferenceStripUnauthorizedMarkdownStars(input);
        Assert.Equal(referenceStripped, actualStripped);

        string actualSanitized = MarkdownSanitizer.SanitizeOutput(input, allowMarkdownStars: false);
        string referenceSanitized = ReferenceSanitizeOutput(input);
        Assert.Equal(referenceSanitized, actualSanitized);
    }

    /// <summary>Verifies targeted risky lines with sentinels, NBSP, combining marks, astral surrogate letters, and edge delimiters.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("**")]
    [InlineData("***")]
    [InlineData("*a*")]
    [InlineData("**a**")]
    [InlineData("***a***")]
    [InlineData("**a*b***")]
    [InlineData("**a*\uE0010\uE002***")]
    [InlineData("**a*\uF0010\uF002***")]
    [InlineData("**a*\uF0110\uF012***")]
    [InlineData("*\uE0010\uE002*")]
    [InlineData("*\uF0010\uF002*")]
    [InlineData("*\uF0110\uF012*")]
    [InlineData("**\u00A0a**")]
    [InlineData("*a\u0301*")]
    [InlineData("**अ\u093E**")]
    [InlineData("**అ\u0C46**")]
    [InlineData("*\uD835\uDC00*")]
    [InlineData("**\uD835\uDC00**")]
    [InlineData("*\uD83D\uDE80a*")]
    [InlineData("**/*a*/**")]
    [InlineData("*(*")]
    [InlineData("*(a)*")]
    [InlineData("\u00A0*a*")]
    [InlineData("\t*a*")]
    [InlineData("**a\r*b***")]
    [InlineData("**a*b\u0301***")]
    public void TargetedRiskyLinesPreserveConservativePrechecksAndReferenceParity(string line)
    {
        AssertPrecheckConservative(line, MarkdownSanitizer.HasNestedBoldItalicCandidate(line, '\uE001'), MarkdownSanitizer.PrimaryNestedBoldItalicRegex(), "NestedBoldItalic(Primary)");
        AssertPrecheckConservative(line, MarkdownSanitizer.HasNestedBoldItalicCandidate(line, '\uF001'), MarkdownSanitizer.SecondaryNestedBoldItalicRegex(), "NestedBoldItalic(Secondary)");
        AssertPrecheckConservative(line, MarkdownSanitizer.HasNestedBoldItalicCandidate(line, '\uF011'), MarkdownSanitizer.TertiaryNestedBoldItalicRegex(), "NestedBoldItalic(Tertiary)");
        AssertPrecheckConservative(line, MarkdownSanitizer.HasTripleStarCandidate(line), MarkdownSanitizer.TripleStarRegex(), "TripleStar");
        AssertPrecheckConservative(line, MarkdownSanitizer.HasBoldStarCandidate(line), MarkdownSanitizer.BoldStarRegex(), "BoldStar");
        AssertPrecheckConservative(line, MarkdownSanitizer.HasItalicStarCandidate(line, '\uE001'), MarkdownSanitizer.PrimaryItalicStarRegex(), "ItalicStar(Primary)");
        AssertPrecheckConservative(line, MarkdownSanitizer.HasItalicStarCandidate(line, '\uF001'), MarkdownSanitizer.SecondaryItalicStarRegex(), "ItalicStar(Secondary)");
        AssertPrecheckConservative(line, MarkdownSanitizer.HasItalicStarCandidate(line, '\uF011'), MarkdownSanitizer.TertiaryItalicStarRegex(), "ItalicStar(Tertiary)");

        Assert.Equal(ReferenceStripUnauthorizedMarkdownStars(line), MarkdownSanitizer.StripUnauthorizedMarkdownStars(line));
        Assert.Equal(ReferenceSanitizeOutput(line), MarkdownSanitizer.SanitizeOutput(line));
    }

    private static void AssertPrecheckConservative(string line, bool precheckResult, Regex regex, string label)
    {
        if (!precheckResult)
        {
            Assert.False(
                regex.IsMatch(line),
                $"{label} precheck returned false on line where regex matched: '{EscapeForFailure(line)}'.");
        }
    }

    private static string ReferenceStripUnauthorizedMarkdownStars(string text)
    {
        if (!text.Contains('*'))
        {
            return text;
        }

        string sentinelOpen = "\uE001";
        string sentinelClose = "\uE002";
        (string Op, string Cl)[] candidates =
        [
            ("\uE001", "\uE002"),
            ("\uF001", "\uF002"),
            ("\uF011", "\uF012"),
        ];
        foreach ((string op, string cl) in candidates)
        {
            if (!text.Contains(op, StringComparison.Ordinal) && !text.Contains(cl, StringComparison.Ordinal))
            {
                sentinelOpen = op;
                sentinelClose = cl;
                break;
            }
        }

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
                    int tokenIdx = protectedTokens.Count;
                    protectedTokens.Add(text[idx..(endIdx + 3)]);
                    masked.Append(sentinelOpen).Append(tokenIdx).Append(sentinelClose);
                    idx = endIdx + 3;
                    continue;
                }
            }

            if (text[idx] == '`')
            {
                int afterTick = idx + 1;
                int lineEnd = FindSwiftLf(text, afterTick);
                int closeTick = text.IndexOf('`', afterTick, lineEnd - afterTick);
                if (closeTick >= 0)
                {
                    int tokenIdx = protectedTokens.Count;
                    protectedTokens.Add(text[idx..(closeTick + 1)]);
                    masked.Append(sentinelOpen).Append(tokenIdx).Append(sentinelClose);
                    idx = closeTick + 1;
                    continue;
                }
            }

            masked.Append(text[idx]);
            idx++;
        }

        string[] lines = masked.ToString().Split('\n');
        bool inBlockComment = false;
        List<string> processedLines = new(lines.Length);
        Regex bulletRegex = MarkdownSanitizer.StarBulletRegex();

        foreach (string rawLine in lines)
        {
            string line = rawLine;
            string trimmed = MarkdownSanitizer.TrimHorizontalWhitespace(line);
            int openRange = line.IndexOf("/*", StringComparison.Ordinal);
            bool enteredComment = openRange >= 0
                && !line.AsSpan(openRange + 2).Contains("*/", StringComparison.Ordinal);

            if (inBlockComment)
            {
                processedLines.Add(line);
                if (line.Contains("*/", StringComparison.Ordinal))
                {
                    inBlockComment = false;
                }

                continue;
            }

            if (enteredComment)
            {
                inBlockComment = true;
                processedLines.Add(line);
                continue;
            }

            if (!trimmed.StartsWith("*/", StringComparison.Ordinal)
                && !trimmed.StartsWith("/*", StringComparison.Ordinal))
            {
                line = bulletRegex.Replace(line, "$1-$2$3");
            }

            processedLines.Add(line);
        }

        string result = string.Join('\n', processedLines);
        (Regex nestedRegex, Regex italicRegex) = sentinelOpen switch
        {
            "\uF001" => (MarkdownSanitizer.SecondaryNestedBoldItalicRegex(), MarkdownSanitizer.SecondaryItalicStarRegex()),
            "\uF011" => (MarkdownSanitizer.TertiaryNestedBoldItalicRegex(), MarkdownSanitizer.TertiaryItalicStarRegex()),
            _ => (MarkdownSanitizer.PrimaryNestedBoldItalicRegex(), MarkdownSanitizer.PrimaryItalicStarRegex()),
        };

        result = nestedRegex.Replace(result, "$1$2");
        result = MarkdownSanitizer.TripleStarRegex().Replace(result, "$1");

        Regex boldRegex = MarkdownSanitizer.BoldStarRegex();
        for (int pass = 0; pass < 3; pass++)
        {
            string updated = boldRegex.Replace(result, "$1");
            updated = italicRegex.Replace(updated, "$1");
            if (string.Equals(updated, result, StringComparison.Ordinal))
            {
                break;
            }

            result = updated;
        }

        if (result.Contains("**", StringComparison.Ordinal))
        {
            Regex danglingRegex = MarkdownSanitizer.StarDanglingHeadingRegex();
            string[] finalLines = result.Split('\n');
            for (int i = 0; i < finalLines.Length; i++)
            {
                string line = finalLines[i];
                if (!line.Contains("**", StringComparison.Ordinal))
                {
                    continue;
                }

                Match match = danglingRegex.Match(line);
                if (match.Success)
                {
                    string suffix = line[(match.Index + match.Length)..];
                    if (!suffix.Contains("**", StringComparison.Ordinal))
                    {
                        finalLines[i] = danglingRegex.Replace(line, "$1$2");
                    }
                }
            }

            result = string.Join('\n', finalLines);
        }

        for (int tokenIdx = 0; tokenIdx < protectedTokens.Count; tokenIdx++)
        {
            result = result.Replace($"{sentinelOpen}{tokenIdx}{sentinelClose}", protectedTokens[tokenIdx], StringComparison.Ordinal);
        }

        return result;
    }

    private static string ReferenceSanitizeOutput(string text)
    {
        string result = text.Trim();
        if (MarkdownSanitizer.IsSilentToken(result))
        {
            return string.Empty;
        }

        if (result.Contains("[ORIGINAL:", StringComparison.Ordinal)
            || result.Contains("[DECISION:", StringComparison.Ordinal)
            || result.Contains("Line", StringComparison.Ordinal))
        {
            result = MarkdownSanitizer.SanitizeLineArtifactRegex().Replace(result, string.Empty);
            result = MarkdownSanitizer.SanitizeBareArtifactRegex().Replace(result, string.Empty);
        }

        result = ReferenceStripUnauthorizedMarkdownStars(result);
        result = MarkdownSanitizer.DoubledMarkerRegex().Replace(result, "$1- ");
        result = MarkdownSanitizer.ColonDashRegex().Replace(result, ":");
        return result.Trim();
    }

    private static int FindSwiftLf(string text, int startIndex)
    {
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

    private static ulong PackSeed(byte s0, byte s1, byte s2, byte s3, byte s4, byte s5, byte s6, byte s7) =>
        (ulong)s0
        | ((ulong)s1 << 8)
        | ((ulong)s2 << 16)
        | ((ulong)s3 << 24)
        | ((ulong)s4 << 32)
        | ((ulong)s5 << 40)
        | ((ulong)s6 << 48)
        | ((ulong)s7 << 56);

    private static string GenerateRiskyLine(ulong seed, byte lengthSelector) =>
        GenerateRiskyText(seed, lengthSelector, RiskyLineAlphabet);

    private static string GenerateRiskyText(ulong seed, byte lengthSelector, string[] alphabet)
    {
        int targetLength = lengthSelector % 201;
        if (targetLength == 0)
        {
            return string.Empty;
        }

        ulong state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        StringBuilder sb = new(targetLength);
        while (sb.Length < targetLength)
        {
            state ^= state >> 12;
            state ^= state << 25;
            state ^= state >> 27;
            ulong next = unchecked(state * 0x2545F4914F6CDD1DUL);
            string token = alphabet[(int)(next % (ulong)alphabet.Length)];
            if (sb.Length + token.Length > targetLength)
            {
                break;
            }

            sb.Append(token);
        }

        return sb.ToString();
    }

    private static string[] BuildWeightedLineAlphabet()
    {
        List<string> items = [];

        // Heavy weight on stars and slashes/backslashes so multi-star sequences appear densely.
        AddRepeated(items, "*", 20);
        AddRepeated(items, "**", 6);
        AddRepeated(items, "***", 4);
        AddRepeated(items, "/", 6);
        AddRepeated(items, "\\", 6);
        AddRepeated(items, " ", 10);
        AddRepeated(items, "\t", 4);
        AddRepeated(items, "\u00A0", 3);
        AddRepeated(items, "_", 3);

        // ASCII letters & digits.
        items.AddRange(["a", "b", "c", "x", "y", "Z", "R", "o", "l", "e", "0", "1", "2", "5"]);

        // Hindi & Telugu letters and combining marks / join controls.
        items.AddRange(["अ", "क", "न", "म", "स", "त", "र", "అ", "త", "ల", "గ", "క", "మ"]);
        items.AddRange(["\u0301", "\u0300", "\u0323", "\u093E", "\u093C", "\u094D", "\u0C46", "\u0C4D", "\u200C", "\u200D"]);

        // Emoji and astral letter surrogate pairs.
        items.AddRange(["🚀", "✨", "🇮🇳", "👩\u200D🔬", "\uD835\uDC00"]);

        // Both sentinel character pairs (primary, secondary, tertiary).
        items.AddRange(["\uE001", "\uE002", "\uF001", "\uF002", "\uF011", "\uF012"]);

        // Punctuation & markdown/code tokens.
        items.AddRange([".", ",", ":", ";", "!", "?", "-", "+", "=", "<", ">", "|", "&", "(", ")", "[", "]", "{", "}", "\"", "'", "`", "•", "·"]);

        return [.. items];
    }

    private static string[] BuildWeightedMultilineAlphabet()
    {
        List<string> items = [.. RiskyLineAlphabet];
        AddRepeated(items, "\n", 6);
        AddRepeated(items, "\r\n", 2);
        AddRepeated(items, "\r", 2);
        items.AddRange(["```", "/*", "*/", "- • ", ":-", "[ORIGINAL: x]", "[DECISION: y]", "[SILENT]", "Line 1: [ORIGINAL: x]"]);
        return [.. items];
    }

    private static void AddRepeated(List<string> list, string value, int count)
    {
        for (int i = 0; i < count; i++)
        {
            list.Add(value);
        }
    }

    private static string EscapeForFailure(string text)
    {
        StringBuilder sb = new(text.Length);
        foreach (char c in text)
        {
            if (char.IsControl(c) || c >= '\uE000' || char.IsSurrogate(c))
            {
                sb.Append(CultureInfo.InvariantCulture, $"\\u{(int)c:X4}");
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}
