using System.Globalization;

namespace Svaram.Models;

/// <summary>Aggregates dictation usage, speaking pace, token, and cost metrics.</summary>
public readonly record struct UsageSummary
{
    /// <summary>Initializes a usage summary snapshot.</summary>
    public UsageSummary(
        double audioDurationSeconds = 0,
        int totalTokens = 0,
        int totalWords = 0,
        int? spokenWords = null,
        double estimatedCostUsd = 0,
        int sessionCount = 0,
        int polishedCount = 0,
        int directCount = 0)
    {
        AudioDurationSeconds = audioDurationSeconds;
        TotalTokens = totalTokens;
        TotalWords = totalWords;
        SpokenWords = spokenWords ?? totalWords;
        EstimatedCostUsd = estimatedCostUsd;
        SessionCount = sessionCount;
        PolishedCount = polishedCount;
        DirectCount = directCount;
    }

    /// <summary>Gets the total recorded audio duration in seconds.</summary>
    public double AudioDurationSeconds { get; init; }

    /// <summary>Gets the total billed or estimated tokens.</summary>
    public int TotalTokens { get; init; }

    /// <summary>Gets the total output word count.</summary>
    public int TotalWords { get; init; }

    /// <summary>Gets the spoken word count excluding typed-only transforms.</summary>
    public int SpokenWords { get; init; }

    /// <summary>Gets the cumulative estimated cost in USD.</summary>
    public double EstimatedCostUsd { get; init; }

    /// <summary>Gets the number of recorded sessions.</summary>
    public int SessionCount { get; init; }

    /// <summary>Gets the count of sessions using a styled or polished mode.</summary>
    public int PolishedCount { get; init; }

    /// <summary>Gets the count of direct-transcript sessions.</summary>
    public int DirectCount { get; init; }

    /// <summary>Gets the speaking pace in words per minute when duration is at least one second.</summary>
    public int WordsPerMinute
    {
        get
        {
            if (!double.IsFinite(AudioDurationSeconds) || AudioDurationSeconds < 1.0 || SpokenWords <= 0)
            {
                return 0;
            }

            double minutes = AudioDurationSeconds / 60.0;
            return Math.Max(1, (int)Math.Round(SpokenWords / minutes, MidpointRounding.AwayFromZero));
        }
    }

    /// <summary>Gets the formatted WPM label or "-- WPM" when unavailable.</summary>
    public string FormattedWpm
    {
        get
        {
            int wpm = WordsPerMinute;
            return wpm > 0 ? $"{wpm} WPM" : "-- WPM";
        }
    }

    /// <summary>Gets the compact word count string with k/M suffixes above ten thousand.</summary>
    public string FormattedWords
    {
        get
        {
            if (TotalWords >= 1_000_000)
            {
                return $"{(TotalWords / 1_000_000.0).ToString("F1", CultureInfo.InvariantCulture)}M words";
            }

            if (TotalWords >= 10_000)
            {
                return $"{(TotalWords / 1_000.0).ToString("F1", CultureInfo.InvariantCulture)}k words";
            }

            if (TotalWords >= 1_000)
            {
                return $"{TotalWords.ToString("N0", CultureInfo.InvariantCulture)} words";
            }

            return $"{TotalWords} words";
        }
    }

    /// <summary>Gets the exact decimal-grouped word count string.</summary>
    public string PreciseWordsFormatted =>
        $"{TotalWords.ToString("N0", CultureInfo.InvariantCulture)} words";

    /// <summary>Gets the formatted duration string as "Xm Ys" or "Xs".</summary>
    public string FormattedDuration
    {
        get
        {
            int total = (!double.IsFinite(AudioDurationSeconds) || AudioDurationSeconds <= 0)
                ? 0
                : (int)AudioDurationSeconds;
            int mins = total / 60;
            int secs = total % 60;
            return mins > 0 ? $"{mins}m {secs}s" : $"{secs}s";
        }
    }

    /// <summary>Gets the compact formatted total token string.</summary>
    public string FormattedTokens
    {
        get
        {
            if (TotalTokens >= 1_000_000)
            {
                return $"{(TotalTokens / 1_000_000.0).ToString("F1", CultureInfo.InvariantCulture)}M";
            }

            if (TotalTokens >= 1_000)
            {
                return $"{(TotalTokens / 1_000.0).ToString("F1", CultureInfo.InvariantCulture)}k";
            }

            return TotalTokens.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Formats the cumulative cost in the specified currency and USD-to-INR rate.</summary>
    public string FormattedCost(UsageCurrency currency = UsageCurrency.Usd, double usdToInrRate = 86.50) =>
        GeminiPricingEstimator.FormatCost(EstimatedCostUsd, currency, usdToInrRate);
}
