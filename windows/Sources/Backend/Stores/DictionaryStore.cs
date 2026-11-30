using System.Text;
using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Validates, sanitizes, and seeds personal dictionary terms.</summary>
public sealed class DictionaryStore
{
    private static readonly string[] BannedTokensBase64 =
    [
        "d2lzcHI=",
        "d2hpc3BlciBmbG93",
        "d2hpc3BlcmZsb3c=",
        "Zmxvdy12MQ==",
    ];

    private readonly ISettingsStore _settings;

    /// <summary>Gets the built-in default vocabulary terms seeded on fresh installs.</summary>
    // macOS: DictionaryStore.defaultTerms
    public static IReadOnlyList<string> DefaultTerms { get; } =
    [
        "Svaram",
        "Gemini 3.5 Flash-Lite",
        "Smart Contextual",
        "Quick Dictation",
        "macOS",
        "Hinglish",
        "prepone",
        "crore",
        "lakh",
    ];

    /// <summary>Gets the decoded lowercase banned competitor tokens.</summary>
    // macOS: DictionaryStore.blacklistedTokens
    public static IReadOnlyList<string> BannedTokens { get; } = BannedTokensBase64
        .Select(encoded => Encoding.UTF8.GetString(Convert.FromBase64String(encoded)).ToLowerInvariant())
        .ToArray();

    /// <summary>Initializes a dictionary store backed by the given settings store.</summary>
    public DictionaryStore(ISettingsStore settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <summary>Returns whether the text contains any banned token case-insensitively.</summary>
    // macOS: DictionaryStore.isBlacklistedTerm
    public static bool IsBlacklistedTerm(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        string lower = text.ToLowerInvariant();
        for (int i = 0; i < BannedTokens.Count; i++)
        {
            if (lower.Contains(BannedTokens[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Trims, filters banned entries, and removes exact ordinal duplicates.</summary>
    // macOS: DictionaryStore.sanitize
    public static IReadOnlyList<string> Sanitize(IEnumerable<string?> terms)
    {
        ArgumentNullException.ThrowIfNull(terms);

        HashSet<string> seen = new(StringComparer.Ordinal);
        List<string> result = [];

        foreach (string? raw in terms)
        {
            if (raw is null)
            {
                continue;
            }

            string trimmed = raw.Trim();
            if (trimmed.Length == 0
                || IsBlacklistedTerm(trimmed)
                || trimmed.Contains("gemini 3.8 flash", StringComparison.OrdinalIgnoreCase)
                || !seen.Add(trimmed))
            {
                continue;
            }

            result.Add(trimmed);
        }

        return result.AsReadOnly();
    }

    /// <summary>Returns a sanitized candidate term if valid and case-insensitively unique against existing terms.</summary>
    // macOS: DictionaryStore.canInsert
    public static string? CanInsert(string? raw, IReadOnlyList<string> existing)
    {
        ArgumentNullException.ThrowIfNull(existing);

        IReadOnlyList<string> sanitized = Sanitize([raw]);
        if (sanitized.Count == 0)
        {
            return null;
        }

        string valid = sanitized[0];
        for (int i = 0; i < existing.Count; i++)
        {
            if (string.Equals(existing[i], valid, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return valid;
    }

    /// <summary>Loads, migrates, and sanitizes dictionary terms from the provided settings store.</summary>
    // macOS: DictionaryStore.loadTerms
    public static IReadOnlyList<string> LoadTerms(ISettingsStore settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        settings.MigrateLegacyKeysIfNeeded();
        if (settings.TryGetStringArray(PreferencesKeys.DictionaryTerms, out IReadOnlyList<string>? existing)
            && existing is { Count: > 0 })
        {
            IReadOnlyList<string> deduped = Sanitize(existing.Concat(DefaultTerms));
            if (!existing.SequenceEqual(deduped, StringComparer.Ordinal))
            {
                settings.SetDictionaryTerms(deduped);
            }

            return deduped;
        }

        settings.SetDictionaryTerms(DefaultTerms);
        return DefaultTerms;
    }

    /// <summary>Loads, migrates, and sanitizes dictionary terms from this instance's settings store.</summary>
    public IReadOnlyList<string> LoadTerms() => LoadTerms(_settings);
}
