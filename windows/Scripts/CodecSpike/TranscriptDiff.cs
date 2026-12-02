using System.Text;
using System.Text.RegularExpressions;

namespace CodecSpike;

/// <summary>Represents normalized word-level Levenshtein comparison metrics between two transcripts.</summary>
internal sealed record WordDiffResult(
    int ReferenceWords,
    int HypothesisWords,
    int Substitutions,
    int Insertions,
    int Deletions,
    int EditDistance,
    double DiffPercent,
    string InlineDiff);

/// <summary>Normalizes transcripts and computes word-level Levenshtein edit distance and readable diffs.</summary>
internal static partial class TranscriptDiff
{
    public static string[] NormalizeWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        string normalized = text.Normalize(NormalizationForm.FormC)
            .ToLowerInvariant()
            .Replace('\u2019', '\'')
            .Replace('\u2018', '\'')
            .Replace('\u201C', '"')
            .Replace('\u201D', '"')
            .Replace('\u2014', ' ')
            .Replace('\u2013', ' ')
            .Replace('-', ' ')
            .Replace('/', ' ');

        // Preserve decimal points inside numbers (e.g. "3.5", "0.25", "1.2.1") while clearing sentence periods.
        normalized = NonNumericPeriodRegex().Replace(normalized, " ");
        // Strip remaining punctuation except word characters, whitespace, periods, and internal apostrophes.
        normalized = NonWordPunctuationRegex().Replace(normalized, " ");
        normalized = OuterApostropheRegex().Replace(normalized, " ");

        return normalized.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    public static WordDiffResult Compare(string? referenceText, string? hypothesisText)
    {
        string[] refWords = NormalizeWords(referenceText);
        string[] hypWords = NormalizeWords(hypothesisText);
        int m = refWords.Length;
        int n = hypWords.Length;

        int[,] dp = new int[m + 1, n + 1];
        byte[,] op = new byte[m + 1, n + 1]; // 0 = match/sub, 1 = del, 2 = ins

        for (int i = 1; i <= m; i++)
        {
            dp[i, 0] = i;
            op[i, 0] = 1;
        }

        for (int j = 1; j <= n; j++)
        {
            dp[0, j] = j;
            op[0, j] = 2;
        }

        for (int i = 1; i <= m; i++)
        {
            for (int j = 1; j <= n; j++)
            {
                int cost = string.Equals(refWords[i - 1], hypWords[j - 1], StringComparison.Ordinal) ? 0 : 1;
                int sub = dp[i - 1, j - 1] + cost;
                int del = dp[i - 1, j] + 1;
                int ins = dp[i, j - 1] + 1;

                if (sub <= del && sub <= ins)
                {
                    dp[i, j] = sub;
                    op[i, j] = 0;
                }
                else if (del <= ins)
                {
                    dp[i, j] = del;
                    op[i, j] = 1;
                }
                else
                {
                    dp[i, j] = ins;
                    op[i, j] = 2;
                }
            }
        }

        int subs = 0;
        int insCount = 0;
        int delCount = 0;
        List<string> diffTokens = [];

        int ci = m;
        int cj = n;
        while (ci > 0 || cj > 0)
        {
            byte step = op[ci, cj];
            if (ci > 0 && cj > 0 && step == 0)
            {
                if (!string.Equals(refWords[ci - 1], hypWords[cj - 1], StringComparison.Ordinal))
                {
                    subs++;
                    diffTokens.Add($"[{refWords[ci - 1]} -> {hypWords[cj - 1]}]");
                }

                ci--;
                cj--;
            }
            else if (ci > 0 && (cj == 0 || step == 1))
            {
                delCount++;
                diffTokens.Add($"[-{refWords[ci - 1]}]");
                ci--;
            }
            else
            {
                insCount++;
                diffTokens.Add($"[+{hypWords[cj - 1]}]");
                cj--;
            }
        }

        diffTokens.Reverse();
        int editDist = dp[m, n];
        int denom = Math.Max(1, Math.Max(m, n));
        double diffPct = editDist * 100.0 / denom;
        string inlineDiff = diffTokens.Count == 0 ? "exact" : string.Join(' ', diffTokens.Take(12));
        if (diffTokens.Count > 12)
        {
            inlineDiff += $" (+{diffTokens.Count - 12} more)";
        }

        return new WordDiffResult(m, n, subs, insCount, delCount, editDist, diffPct, inlineDiff);
    }

    [GeneratedRegex(@"(?<!\d)\.|\.(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex NonNumericPeriodRegex();

    [GeneratedRegex(@"[^\p{L}\p{N}.'\s]", RegexOptions.CultureInvariant)]
    private static partial Regex NonWordPunctuationRegex();

    [GeneratedRegex(@"(?<!\p{L})'|'(?!\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex OuterApostropheRegex();
}
