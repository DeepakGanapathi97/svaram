using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Svaram.AI;

/// <summary>
/// Deterministic on-device transcript cleanup and personal-dictionary guard:
/// collapses consecutive word/phrase stutters, removes isolated speech fillers,
/// applies Levenshtein + American Soundex fuzzy matching, filters irrelevant
/// dictionary entries out of prompts, and strips hallucinated vocabulary dumps.
/// </summary>
// macOS: DeterministicTextCleaner
public static partial class DeterministicTextCleaner
{
    private static readonly HashSet<string> FillerTokens = new(StringComparer.Ordinal)
    {
        "uh", "uhh", "uhm", "um", "umm", "erm", "er", "ah", "ahh", "hmm", "hm", "mm", "mhm",
    };

    private static readonly char[] NewlineSeparator = ['\n'];

    [GeneratedRegex(@"\s+([,.;:?!])", RegexOptions.CultureInvariant)]
    private static partial Regex SpaceBeforePunctuationRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();

    /// <summary>Cleans filler hesitations, stutters, dictionary spellings, and punctuation spacing.</summary>
    public static string Clean(string? text, IReadOnlyList<string>? dictionaryTerms)
    {
        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        string withoutFillers = RemoveFillerWords(trimmed);
        string collapsed = CollapseStutters(withoutFillers);
        string withDictionary = ApplyDictionary(dictionaryTerms ?? [], collapsed);
        return NormalizeSpacing(withDictionary);
    }

    /// <summary>Removes isolated filler hesitations ("um", "uh", "erm") while leaving punctuation balanced.</summary>
    internal static string RemoveFillerWords(string text)
    {
        List<string> tokens = SplitWhitespaceTokens(text);
        if (tokens.Count == 0)
        {
            return string.Empty;
        }

        List<string> output = new(tokens.Count);
        foreach (string word in tokens)
        {
            string stripped = StripEdgePunctuation(word).Core.ToLowerInvariant();
            if (stripped.Length > 0 && FillerTokens.Contains(stripped))
            {
                continue;
            }

            output.Add(word);
        }

        return string.Join(' ', output);
    }

    /// <summary>Collapses immediate consecutive 1-to-3 word repetitions ("the the", "I think I think").</summary>
    internal static string CollapseStutters(string text)
    {
        List<string> words = SplitWhitespaceTokens(text);
        if (words.Count < 2)
        {
            return text;
        }

        for (int ngramSize = 3; ngramSize >= 1; ngramSize--)
        {
            int index = 0;
            while (index + (ngramSize * 2) <= words.Count)
            {
                bool hasEmpty = false;
                bool matches = true;
                for (int offset = 0; offset < ngramSize; offset++)
                {
                    string lhs = StripEdgePunctuation(words[index + offset]).Core.ToLowerInvariant();
                    string rhs = StripEdgePunctuation(words[index + ngramSize + offset]).Core.ToLowerInvariant();
                    if (lhs.Length == 0 || rhs.Length == 0)
                    {
                        hasEmpty = true;
                        break;
                    }

                    if (!string.Equals(lhs, rhs, StringComparison.Ordinal))
                    {
                        matches = false;
                        break;
                    }
                }

                if (!hasEmpty && matches)
                {
                    words.RemoveRange(index, ngramSize);
                }
                else
                {
                    index++;
                }
            }
        }

        return string.Join(' ', words);
    }

    /// <summary>Matches 1-to-3 word spans against personal dictionary terms using normalized edit distance + Soundex boost.</summary>
    internal static string ApplyDictionary(IReadOnlyList<string> terms, string text)
    {
        List<string> cleanTerms = new(terms.Count);
        foreach (string rawTerm in terms)
        {
            string trimmedTerm = (rawTerm ?? string.Empty).Trim();
            if (trimmedTerm.Length > 0)
            {
                cleanTerms.Add(trimmedTerm);
            }
        }

        if (cleanTerms.Count == 0)
        {
            return text;
        }

        List<string> tokens = SplitWhitespaceTokens(text);
        if (tokens.Count == 0)
        {
            return text;
        }

        int idx = 0;
        while (idx < tokens.Count)
        {
            for (int span = 3; span >= 1; span--)
            {
                if (idx + span > tokens.Count)
                {
                    continue;
                }

                (string leading, _, _) = StripEdgePunctuation(tokens[idx]);
                (_, _, string trailing) = StripEdgePunctuation(tokens[idx + span - 1]);
                List<string> cores = new(span);
                for (int offset = 0; offset < span; offset++)
                {
                    cores.Add(StripEdgePunctuation(tokens[idx + offset]).Core);
                }

                string candidate = string.Join(' ', cores).Trim();
                if (candidate.Length == 0)
                {
                    continue;
                }

                string? bestMatch = BestDictionaryMatch(candidate, cleanTerms);
                if (bestMatch is not null)
                {
                    string rebuilt = leading + bestMatch + trailing;
                    tokens.RemoveRange(idx, span);
                    tokens.Insert(idx, rebuilt);
                    break;
                }
            }

            idx++;
        }

        return string.Join(' ', tokens);
    }

    /// <summary>Finds the best exact or phonetic/edit-distance dictionary match for a normalized candidate span.</summary>
    internal static string? BestDictionaryMatch(string candidate, IReadOnlyList<string> terms)
    {
        string candLower = candidate.ToLowerInvariant();
        string candSoundex = Soundex(candLower);
        const double MaxAllowedRatio = 0.28;

        string? bestTerm = null;
        double bestScore = double.MaxValue;

        foreach (string term in terms)
        {
            string termLower = term.ToLowerInvariant();
            if (string.Equals(candLower, termLower, StringComparison.Ordinal))
            {
                return term;
            }

            // Only fuzzy-match tokens of comparable length so short unrelated words never get overwritten.
            if (Math.Min(candLower.Length, termLower.Length) < 4)
            {
                continue;
            }

            if (Math.Abs(candLower.Length - termLower.Length) > Math.Max(2, termLower.Length / 3))
            {
                continue;
            }

            int dist = Levenshtein(candLower, termLower);
            double score = (double)dist / Math.Max(candLower.Length, termLower.Length);
            if (candSoundex.Length > 0 && string.Equals(candSoundex, Soundex(termLower), StringComparison.Ordinal))
            {
                score *= 0.7;
            }

            if (score <= MaxAllowedRatio && score < bestScore)
            {
                bestScore = score;
                bestTerm = term;
            }
        }

        return bestTerm;
    }

    /// <summary>Computes Unicode-aware Levenshtein edit distance over text elements.</summary>
    internal static int Levenshtein(string lhs, string rhs)
    {
        List<string> a = SplitTextElements(lhs);
        List<string> b = SplitTextElements(rhs);
        if (a.Count == 0)
        {
            return b.Count;
        }

        if (b.Count == 0)
        {
            return a.Count;
        }

        int[] prev = new int[b.Count + 1];
        int[] curr = new int[b.Count + 1];
        for (int j = 0; j <= b.Count; j++)
        {
            prev[j] = j;
        }

        for (int i = 1; i <= a.Count; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= b.Count; j++)
            {
                int cost = string.Equals(a[i - 1], b[j - 1], StringComparison.Ordinal) ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(prev[j] + 1, curr[j - 1] + 1),
                    prev[j - 1] + cost);
            }

            (prev, curr) = (curr, prev);
        }

        return prev[b.Count];
    }

    /// <summary>Computes 4-character American Soundex code for ASCII letters.</summary>
    internal static string Soundex(string input)
    {
        string upper = input.ToUpperInvariant();
        List<char> letters = [];
        foreach (Rune rune in upper.EnumerateRunes())
        {
            if (rune.Value is >= 'A' and <= 'Z')
            {
                letters.Add((char)rune.Value);
            }
        }

        if (letters.Count == 0)
        {
            return string.Empty;
        }

        static char? Code(char c) => c switch
        {
            'B' or 'F' or 'P' or 'V' => '1',
            'C' or 'G' or 'J' or 'K' or 'Q' or 'S' or 'X' or 'Z' => '2',
            'D' or 'T' => '3',
            'L' => '4',
            'M' or 'N' => '5',
            'R' => '6',
            _ => null,
        };

        StringBuilder result = new(4);
        result.Append(letters[0]);
        char? lastDigit = Code(letters[0]);

        for (int i = 1; i < letters.Count; i++)
        {
            char ch = letters[i];
            char? digit = Code(ch);
            if (digit is char d)
            {
                if (digit != lastDigit)
                {
                    result.Append(d);
                    if (result.Length == 4)
                    {
                        break;
                    }
                }

                lastDigit = digit;
            }
            else if (ch is 'H' or 'W')
            {
                continue;
            }
            else
            {
                lastDigit = null;
            }
        }

        while (result.Length < 4)
        {
            result.Append('0');
        }

        return result.ToString();
    }

    /// <summary>
    /// Returns only saved vocabulary entries that appear (exact or phonetic near-match) inside <paramref name="text"/>.
    /// Prevents text formatters from turning unrelated saved vocabulary words into fabricated requirements.
    /// </summary>
    public static string[] FilterRelevantTerms(IReadOnlyList<string>? terms, string? text)
    {
        string trimmedText = (text ?? string.Empty).Trim();
        if (trimmedText.Length == 0 || terms is null || terms.Count == 0)
        {
            return [];
        }

        List<string> uniqueTerms = DeduplicatedTerms(terms);
        if (uniqueTerms.Count == 0)
        {
            return [];
        }

        List<string> spans = ExtractNormalizedSpans(trimmedText);
        List<string> relevant = new(uniqueTerms.Count);
        foreach (string term in uniqueTerms)
        {
            if (ContainsDictionaryTerm(term, trimmedText))
            {
                relevant.Add(term);
                continue;
            }

            string[] singleTermArray = [term];
            bool phoneticMatch = false;
            foreach (string span in spans)
            {
                if (BestDictionaryMatch(span, singleTermArray) is not null)
                {
                    phoneticMatch = true;
                    break;
                }
            }

            if (phoneticMatch)
            {
                relevant.Add(term);
            }
        }

        return [.. relevant];
    }

    /// <summary>
    /// Strips hallucinated lines (or falls back to <paramref name="sourceText"/>) when a model emits multiple
    /// unmentioned saved vocabulary entries that were absent from the original speech/source text.
    /// </summary>
    public static string StripUnmentionedDictionaryDump(
        string? output,
        string? sourceText,
        IReadOnlyList<string>? dictionaryTerms)
    {
        string safeOutput = output ?? string.Empty;
        string trimmedOutput = safeOutput.Trim();
        if (trimmedOutput.Length == 0 || dictionaryTerms is null || dictionaryTerms.Count == 0)
        {
            return safeOutput;
        }

        List<string> eligibleTerms = [];
        foreach (string term in DeduplicatedTerms(dictionaryTerms))
        {
            if (term.Length >= 3)
            {
                eligibleTerms.Add(term);
            }
        }

        if (eligibleTerms.Count < 2)
        {
            return safeOutput;
        }

        string safeSource = sourceText ?? string.Empty;
        string[] mentioned = FilterRelevantTerms(eligibleTerms, safeSource);
        HashSet<string> mentionedLower = new(StringComparer.Ordinal);
        foreach (string term in mentioned)
        {
            mentionedLower.Add(term.ToLowerInvariant());
        }

        List<string> unmentioned = new(eligibleTerms.Count);
        foreach (string term in eligibleTerms)
        {
            if (!mentionedLower.Contains(term.ToLowerInvariant()))
            {
                unmentioned.Add(term);
            }
        }

        if (unmentioned.Count < 2)
        {
            return safeOutput;
        }

        List<string> totalLeaked = MatchedTerms(unmentioned, trimmedOutput);
        if (totalLeaked.Count < 2)
        {
            return safeOutput;
        }

        string[] lines = safeOutput.Split(NewlineSeparator, StringSplitOptions.None);
        List<string> keptLines = new(lines.Length);
        bool strippedAnyLine = false;

        foreach (string line in lines)
        {
            List<string> lineHits = MatchedTerms(unmentioned, line);
            if (lineHits.Count >= 2)
            {
                strippedAnyLine = true;
                continue;
            }

            keptLines.Add(line);
        }

        while (keptLines.Count > 0 && string.IsNullOrWhiteSpace(keptLines[^1]))
        {
            keptLines.RemoveAt(keptLines.Count - 1);
        }

        while (keptLines.Count > 0 && string.IsNullOrWhiteSpace(keptLines[0]))
        {
            keptLines.RemoveAt(0);
        }

        string rejoined = string.Join('\n', keptLines).Trim();
        string fallbackSource = safeSource.Trim();

        if (rejoined.Length == 0)
        {
            return totalLeaked.Count >= 3 ? fallbackSource : string.Empty;
        }

        List<string> remainingHits = MatchedTerms(unmentioned, rejoined);
        if (remainingHits.Count >= 3)
        {
            return fallbackSource.Length == 0 ? string.Empty : fallbackSource;
        }

        return strippedAnyLine ? rejoined : safeOutput;
    }

    private static List<string> DeduplicatedTerms(IReadOnlyList<string> terms)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<string> unique = new(terms.Count);
        foreach (string raw in terms)
        {
            string trimmed = (raw ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (seen.Add(trimmed.ToLowerInvariant()))
            {
                unique.Add(trimmed);
            }
        }

        return unique;
    }

    private static List<string> ExtractNormalizedSpans(string text)
    {
        List<string> tokens = SplitWhitespaceTokens(text);
        if (tokens.Count == 0)
        {
            return [];
        }

        string[] cores = new string[tokens.Count];
        for (int i = 0; i < tokens.Count; i++)
        {
            cores[i] = StripEdgePunctuation(tokens[i]).Core;
        }

        List<string> spans = new(tokens.Count * 3);
        for (int idx = 0; idx < cores.Length; idx++)
        {
            for (int span = 1; span <= 3 && idx + span <= cores.Length; span++)
            {
                string candidate = string.Join(' ', cores, idx, span).Trim();
                if (candidate.Length > 0)
                {
                    spans.Add(candidate);
                }
            }
        }

        return spans;
    }

    private static List<string> MatchedTerms(List<string> terms, string text)
    {
        List<string> matched = [];
        foreach (string term in terms)
        {
            if (ContainsDictionaryTerm(term, text))
            {
                matched.Add(term);
            }
        }

        return matched;
    }

    private static bool ContainsDictionaryTerm(string term, string text)
    {
        string escaped = Regex.Escape(term);
        bool firstIsAlphaNum = false;
        bool lastIsAlphaNum = false;

        foreach (Rune rune in term.EnumerateRunes())
        {
            firstIsAlphaNum = Rune.IsLetterOrDigit(rune);
            break;
        }

        foreach (Rune rune in term.EnumerateRunes())
        {
            lastIsAlphaNum = Rune.IsLetterOrDigit(rune);
        }

        string prefix = firstIsAlphaNum ? @"(?<![\p{L}\p{N}])" : string.Empty;
        string suffix = lastIsAlphaNum ? @"(?![\p{L}\p{N}])" : string.Empty;

        try
        {
            return Regex.IsMatch(
                text,
                prefix + escaped + suffix,
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        catch (ArgumentException)
        {
            return text.Contains(term, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static (string Leading, string Core, string Trailing) StripEdgePunctuation(string word)
    {
        List<string> elements = SplitTextElements(word);
        int start = 0;
        int end = elements.Count;

        while (start < end && IsEdgePunctuation(elements[start]))
        {
            start++;
        }

        while (end > start && IsEdgePunctuation(elements[end - 1]))
        {
            end--;
        }

        string leading = start > 0 ? string.Concat(elements.GetRange(0, start)) : string.Empty;
        string core = end > start ? string.Concat(elements.GetRange(start, end - start)) : string.Empty;
        string trailing = end < elements.Count ? string.Concat(elements.GetRange(end, elements.Count - end)) : string.Empty;
        return (leading, core, trailing);
    }

    private static bool IsEdgePunctuation(string textElement)
    {
        bool any = false;
        foreach (Rune rune in textElement.EnumerateRunes())
        {
            any = true;
            if (!IsPunctuationRune(rune))
            {
                return false;
            }
        }

        return any;
    }

    private static bool IsPunctuationRune(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is
            UnicodeCategory.ConnectorPunctuation or
            UnicodeCategory.DashPunctuation or
            UnicodeCategory.OpenPunctuation or
            UnicodeCategory.ClosePunctuation or
            UnicodeCategory.InitialQuotePunctuation or
            UnicodeCategory.FinalQuotePunctuation or
            UnicodeCategory.OtherPunctuation;

    private static List<string> SplitWhitespaceTokens(string text)
    {
        List<string> tokens = [];
        int start = -1;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                if (start >= 0)
                {
                    tokens.Add(text[start..i]);
                    start = -1;
                }
            }
            else if (start < 0)
            {
                start = i;
            }
        }

        if (start >= 0)
        {
            tokens.Add(text[start..]);
        }

        return tokens;
    }

    private static List<string> SplitTextElements(string text)
    {
        List<string> elements = [];
        TextElementEnumerator enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            elements.Add(enumerator.GetTextElement());
        }

        return elements;
    }

    private static string NormalizeSpacing(string text) =>
        MultiWhitespaceRegex().Replace(
            SpaceBeforePunctuationRegex().Replace(text, "$1"),
            " ").Trim();
}
