using System.Globalization;

namespace Svaram.Models;

/// <summary>Estimates audio/text token counts and USD/INR costs for Gemini 3.5 Flash-Lite.</summary>
public static class GeminiPricingEstimator
{
    /// <summary>Input token price in USD ($0.30 per 1,000,000 tokens).</summary>
    // macOS: GeminiPricingEstimator.costPerInputToken
    public const double CostPerInputToken = 0.30 / 1_000_000.0;

    /// <summary>Output token price in USD ($2.50 per 1,000,000 tokens).</summary>
    // macOS: GeminiPricingEstimator.costPerOutputToken
    public const double CostPerOutputToken = 2.50 / 1_000_000.0;

    /// <summary>Legacy per-second speech-to-text cost alias kept at zero.</summary>
    // macOS: GeminiPricingEstimator.sttCostPerSecond
    public const double SttCostPerSecond = 0.0;

    /// <summary>Legacy alias matching <see cref="CostPerInputToken"/>.</summary>
    // macOS: GeminiPricingEstimator.rewriterCostPerInputToken
    public const double RewriterCostPerInputToken = CostPerInputToken;

    /// <summary>Legacy alias matching <see cref="CostPerOutputToken"/>.</summary>
    // macOS: GeminiPricingEstimator.rewriterCostPerOutputToken
    public const double RewriterCostPerOutputToken = CostPerOutputToken;

    /// <summary>Estimated audio input tokens per second of speech.</summary>
    // macOS: GeminiPricingEstimator.estimateAudioTokens multiplier (32.0)
    public const double AudioTokensPerSecond = 32.0;

    /// <summary>Average text characters per estimated token.</summary>
    // macOS: GeminiPricingEstimator.estimateTextTokens divisor (3.8)
    public const double TextCharsPerToken = 3.8;

    /// <summary>Estimates audio input tokens from recording duration in seconds.</summary>
    public static int EstimateAudioTokens(double durationSeconds)
    {
        if (!double.IsFinite(durationSeconds) || durationSeconds <= 0)
        {
            return 0;
        }

        double raw = Math.Round(durationSeconds * AudioTokensPerSecond, MidpointRounding.AwayFromZero);
        if (raw >= int.MaxValue)
        {
            return int.MaxValue;
        }

        return Math.Max(0, (int)raw);
    }

    /// <summary>Estimates token count from trimmed extended grapheme cluster length.</summary>
    public static int EstimateTextTokens(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        string trimmed = text.Trim();
        int graphemeCount = new StringInfo(trimmed).LengthInTextElements;
        return Math.Max(1, (int)Math.Ceiling(graphemeCount / TextCharsPerToken));
    }

    /// <summary>Counts whitespace-delimited words in the given text.</summary>
    public static int CountWords(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        int count = 0;
        bool inWord = false;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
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

    /// <summary>Calculates estimated USD cost using actual token counts when present or estimated inputs otherwise.</summary>
    public static double CalculateCost(
        int? actualPromptTokens = null,
        int? actualCandidateTokens = null,
        double audioDurationSeconds = 0,
        int inputTokens = 0,
        int outputTokens = 0)
    {
        int finalInputTokens = actualPromptTokens is > 0
            ? actualPromptTokens.Value
            : EstimateAudioTokens(audioDurationSeconds) + inputTokens;

        int finalOutputTokens = actualCandidateTokens is > 0
            ? actualCandidateTokens.Value
            : Math.Max(1, outputTokens);

        double inputCost = finalInputTokens * CostPerInputToken;
        double outputCost = finalOutputTokens * CostPerOutputToken;
        return inputCost + outputCost;
    }

    /// <summary>Formats a USD cost in the requested currency and exchange rate.</summary>
    public static string FormatCost(double costUsd, UsageCurrency currency, double usdToInrRate)
    {
        double amount = currency == UsageCurrency.Inr ? costUsd * usdToInrRate : costUsd;
        string symbol = currency.GetSymbol();
        if (!double.IsFinite(amount) || amount <= 0.00001)
        {
            return $"{symbol}0.00";
        }

        return amount < 0.01
            ? $"{symbol}{amount.ToString("F3", CultureInfo.InvariantCulture)}"
            : $"{symbol}{amount.ToString("F2", CultureInfo.InvariantCulture)}";
    }
}
