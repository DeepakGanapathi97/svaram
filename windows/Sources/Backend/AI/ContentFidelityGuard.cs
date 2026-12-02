using Svaram.Models;

namespace Svaram.AI;

/// <summary>Guards Smart Contextual output from collapsing long dictations to less than half their spoken words.</summary>
public static class ContentFidelityGuard
{
    /// <summary>Minimum spoken word count before the fidelity guard can trigger a transcript fallback.</summary>
    // macOS: ContentFidelityGuard.minimumTranscriptWords
    public const int MinimumTranscriptWords = PipelineDefaults.FidelityMinimumTranscriptWords;

    /// <summary>Minimum retained formatted-to-spoken word ratio required to keep Smart Contextual output.</summary>
    // macOS: ContentFidelityGuard.minimumRetainedRatio
    public const double MinimumRetainedRatio = PipelineDefaults.FidelityMinimumRetainedRatio;

    /// <summary>Returns whether Smart Contextual output lost too many words and should fall back to the transcript.</summary>
    public static bool ShouldFallBack(string transcript, string formatted, OutputMode mode)
    {
        if (mode != OutputMode.SmartContextual)
        {
            return false;
        }

        int spoken = WordCount(transcript);
        if (spoken < MinimumTranscriptWords)
        {
            return false;
        }

        return (double)WordCount(formatted) / spoken < MinimumRetainedRatio;
    }

    /// <summary>Counts whitespace-delimited words in the given text.</summary>
    internal static int WordCount(string? text) =>
        GeminiPricingEstimator.CountWords(text ?? string.Empty);
}
