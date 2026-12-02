using System.Globalization;
using System.Text;

namespace Svaram.AI.Prompts;

/// <summary>Provides Swift-aligned extended grapheme cluster counting and whitespace word counting.</summary>
internal static class PromptTextMetrics
{
    /// <summary>Counts extended grapheme clusters matching Swift String.count (including Virama+ZWJ Indic conjuncts).</summary>
    public static int CountGraphemeClusters(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        int[] starts = StringInfo.ParseCombiningCharacters(text);
        if (starts.Length <= 1)
        {
            return starts.Length;
        }

        int count = 1;
        int prevStart = starts[0];
        for (int i = 1; i < starts.Length; i++)
        {
            int curStart = starts[i];
            if (!ShouldJoinIndicConjunct(text, prevStart, curStart))
            {
                count++;
                prevStart = curStart;
            }
        }

        return count;
    }

    /// <summary>Counts words separated by grapheme clusters whose base scalar is whitespace, matching Swift split.</summary>
    public static int CountWords(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        int[] starts = StringInfo.ParseCombiningCharacters(text);
        int count = 0;
        bool inWord = false;
        for (int i = 0; i < starts.Length; i++)
        {
            if (char.IsWhiteSpace(text[starts[i]]))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }

        return count;
    }

    private static bool ShouldJoinIndicConjunct(string text, int prevStart, int curStart)
    {
        if (!Rune.TryGetRuneAt(text, curStart, out Rune nextRune) || !IsIndicConsonant(nextRune))
        {
            return false;
        }

        int scan = curStart - 1;
        while (scan >= prevStart)
        {
            char ch = text[scan];
            if (IsIndicVirama(ch))
            {
                return true;
            }

            // Swift String.count (UAX #29 GB9c) joins Virama + optional ZWJ, not ZWNJ.
            if (ch == '\u200D')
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
        (>= 0x0915 and <= 0x0939) or (>= 0x0958 and <= 0x095F) => true,
        (>= 0x0995 and <= 0x09B9) or (>= 0x09DC and <= 0x09DF) => true,
        >= 0x0C15 and <= 0x0C39 => true,
        >= 0x0B95 and <= 0x0BB9 => true,
        >= 0x0C95 and <= 0x0CB9 => true,
        >= 0x0D15 and <= 0x0D3A => true,
        _ => false,
    };
}
