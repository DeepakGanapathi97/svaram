using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Svaram.AI;

/// <summary>Removes unspoken email framing and normalizes multi-line chat greetings identically to macOS SmartPromptBuilder.</summary>
internal static partial class OutputFraming
{
    private static readonly FrozenSet<string> SignOffPhrases =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "best", "best regards", "regards", "kind regards", "warm regards", "warmest regards", "best wishes",
            "sincerely", "yours sincerely", "yours truly", "cheers", "thanks", "thank you", "many thanks",
            "thanks and regards", "thanks & regards", "warmly", "respectfully",
        }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> LowercaseStarters =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "can", "could", "would", "will", "please", "the", "we", "just", "quick", "so", "let", "do", "are", "is",
            "did", "have", "any", "when", "what", "how", "why", "thanks", "thank", "running", "hope", "sorry", "it", "this",
        }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly char[] SignOffTrimChars = [',', '.', '!', ';', ' '];

    // macOS: SmartPromptBuilder.stripUnspokenSignOff
    public static string StripUnspokenSignOff(string output, string source)
    {
        if (string.IsNullOrEmpty(output))
        {
            return string.Empty;
        }

        List<string> lines = [.. output.Split('\n')];
        string spoken = (source ?? string.Empty).ToLowerInvariant();

        static void DropTrailingBlanks(List<string> list)
        {
            while (list.Count > 0 && MarkdownSanitizer.TrimHorizontalWhitespace(list[^1]).Length == 0)
            {
                list.RemoveAt(list.Count - 1);
            }
        }

        DropTrailingBlanks(lines);
        bool changed = false;

        while (lines.Count > 1)
        {
            string last = MarkdownSanitizer.TrimHorizontalWhitespace(lines[^1]);
            if (PlaceholderRegex().IsMatch(last))
            {
                lines.RemoveAt(lines.Count - 1);
                DropTrailingBlanks(lines);
                changed = true;
                continue;
            }

            string phrase = last.ToLowerInvariant().Trim(SignOffTrimChars);
            if (SignOffPhrases.Contains(phrase) && !spoken.Contains(phrase, StringComparison.Ordinal))
            {
                lines.RemoveAt(lines.Count - 1);
                DropTrailingBlanks(lines);
                changed = true;
                continue;
            }

            break;
        }

        return changed ? string.Join('\n', lines) : output;
    }

    // macOS: SmartPromptBuilder.stripUnspokenSubject
    public static string StripUnspokenSubject(string output, string source)
    {
        if (string.IsNullOrEmpty(output)
            || (source ?? string.Empty).ToLowerInvariant().Contains("subject", StringComparison.Ordinal))
        {
            return output ?? string.Empty;
        }

        List<string> lines = [.. output.Split('\n')];
        if (lines.Count <= 1 || !lines[0].ToLowerInvariant().StartsWith("subject:", StringComparison.Ordinal))
        {
            return output;
        }

        lines.RemoveAt(0);
        while (lines.Count > 0 && MarkdownSanitizer.TrimHorizontalWhitespace(lines[0]).Length == 0)
        {
            lines.RemoveAt(0);
        }

        return lines.Count == 0 ? output : string.Join('\n', lines);
    }

    // macOS: SmartPromptBuilder.stripUnspokenBareGreeting
    public static string StripUnspokenBareGreeting(string output, string source)
    {
        if (string.IsNullOrEmpty(output) || SpokenGreetingRegex().IsMatch(source ?? string.Empty))
        {
            return output ?? string.Empty;
        }

        List<string> lines = [.. output.Split('\n')];
        if (lines.Count <= 1)
        {
            return output;
        }

        string first = MarkdownSanitizer.TrimHorizontalWhitespace(lines[0]);
        if (!BareGreetingRegex().IsMatch(first))
        {
            return output;
        }

        lines.RemoveAt(0);
        while (lines.Count > 0 && MarkdownSanitizer.TrimHorizontalWhitespace(lines[0]).Length == 0)
        {
            lines.RemoveAt(0);
        }

        return lines.Count == 0 ? output : string.Join('\n', lines);
    }

    // macOS: SmartPromptBuilder.stripUnspokenFraming
    public static string StripUnspokenFraming(string output, string source)
    {
        string safeSource = source ?? string.Empty;
        string current = output ?? string.Empty;
        while (true)
        {
            string next = StripUnspokenSignOff(
                StripUnspokenBareGreeting(
                    StripUnspokenSubject(current, safeSource),
                    safeSource),
                safeSource);
            if (string.Equals(next, current, StringComparison.Ordinal))
            {
                return next;
            }

            current = next;
        }
    }

    // macOS: SmartPromptBuilder.joinChatGreeting
    public static string JoinChatGreeting(string text, string decision)
    {
        if (string.IsNullOrEmpty(text) || !string.Equals(decision, "Chat Message", StringComparison.Ordinal))
        {
            return text ?? string.Empty;
        }

        Match match = ChatGreetingRegex().Match(text);
        if (!match.Success)
        {
            return text;
        }

        string greeting = text[..match.Length].Trim();
        string rest = text[match.Length..];
        if (rest.Length == 0)
        {
            return text;
        }

        int letterEnd = 0;
        while (letterEnd < rest.Length && char.IsLetter(rest[letterEnd]))
        {
            letterEnd++;
        }

        string firstWord = rest[..letterEnd].ToLowerInvariant();
        if (LowercaseStarters.Contains(firstWord))
        {
            rest = char.ToLowerInvariant(rest[0]) + rest[1..];
            return $"{greeting} {rest}";
        }

        return $"{greeting}\n{rest}";
    }

    [GeneratedRegex(@"^\[[^\]\n]{1,40}\]$", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();

    [GeneratedRegex(@"^(hi|hello|hey|dear)( there| all)?[,!.]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BareGreetingRegex();

    [GeneratedRegex(@"\b(hi|hello|hey|dear)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SpokenGreetingRegex();

    [GeneratedRegex(@"^(hey|hi|hello)\b[^\n]{0,30},[ \t]*\n\s*\n?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChatGreetingRegex();
}
