using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Svaram.Core.Models;

/// <summary>
/// Persisted dictation history record supporting multi-mode variants and raw transcript toggling.
/// </summary>
public sealed class DictationRecord : INotifyPropertyChanged
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;

    private double _durationSeconds;
    public double DurationSeconds
    {
        get => _durationSeconds;
        set
        {
            if (Math.Abs(_durationSeconds - value) > 0.0001)
            {
                _durationSeconds = value;
                NotifyComputedDisplayProperties();
            }
        }
    }

    private OutputMode _activeMode = OutputMode.SmartContextual;
    public OutputMode ActiveMode
    {
        get => _activeMode;
        set
        {
            if (_activeMode != value)
            {
                _activeMode = value;
                OnPropertyChanged();
                NotifyComputedDisplayProperties();
            }
        }
    }

    public string ModelId { get; set; } = "gemini-3.5-flash-lite";
    public string TargetAppName { get; set; } = "";

    private string _originalTranscript = "";
    public string OriginalTranscript
    {
        get => _originalTranscript;
        set
        {
            if (_originalTranscript != value)
            {
                _originalTranscript = value ?? "";
                OnPropertyChanged();
                NotifyComputedDisplayProperties();
            }
        }
    }

    public Dictionary<string, string> Variants { get; set; } = new();

    private bool _isShowingOriginal;
    public bool IsShowingOriginal
    {
        get => _isShowingOriginal;
        set
        {
            if (_isShowingOriginal != value)
            {
                _isShowingOriginal = value;
                OnPropertyChanged();
                NotifyComputedDisplayProperties();
            }
        }
    }

    public int LatencyMs { get; set; }
    public int? PromptTokens { get; set; }
    public int? CandidateTokens { get; set; }
    public double? EstimatedCostUsd { get; set; }

    [JsonIgnore]
    public string DisplayedText
    {
        get
        {
            if (IsShowingOriginal)
            {
                return OriginalTranscript;
            }
            string key = ActiveMode.StorageKey();
            if (Variants.TryGetValue(key, out string? variant) && !string.IsNullOrWhiteSpace(variant))
            {
                return variant;
            }
            if (Variants.TryGetValue(ActiveMode.ToString(), out string? enumKeyed) && !string.IsNullOrWhiteSpace(enumKeyed))
            {
                return enumKeyed;
            }
            return OriginalTranscript;
        }
    }

    [JsonIgnore]
    public int WordCount
    {
        get
        {
            string text = DisplayedText;
            if (string.IsNullOrWhiteSpace(text)) return 0;
            return GeminiPricingEstimator.CountWords(text);
        }
    }

    [JsonIgnore]
    public int WordsPerMinute
    {
        get
        {
            if (DurationSeconds < 1.0 || WordCount <= 0) return 0;
            double minutes = DurationSeconds / 60.0;
            return Math.Max(1, (int)Math.Round(WordCount / minutes));
        }
    }

    [JsonIgnore]
    public string FormattedTimeAndDuration
    {
        get
        {
            DateTimeOffset local = Timestamp.ToLocalTime();
            int totalSecs = Math.Max(1, (int)Math.Round(DurationSeconds));
            int mins = totalSecs / 60;
            int secs = totalSecs % 60;
            return $"{local.ToString("hh:mm tt", CultureInfo.InvariantCulture)} · {mins:D2}:{secs:D2}";
        }
    }

    [JsonIgnore]
    public string ShortTime
    {
        get
        {
            DateTimeOffset local = Timestamp.ToLocalTime();
            return local.ToString("hh:mm tt", CultureInfo.InvariantCulture);
        }
    }

    [JsonIgnore]
    public string ShortDuration
    {
        get
        {
            int totalSecs = Math.Max(1, (int)Math.Round(DurationSeconds));
            return $"{totalSecs / 60:D2}:{totalSecs % 60:D2}";
        }
    }

    [JsonIgnore]
    public string DaySectionHeader =>
        Timestamp.ToLocalTime().ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);

    [JsonIgnore]
    public double EffectiveCostUsd
    {
        get
        {
            if (EstimatedCostUsd.HasValue && EstimatedCostUsd.Value > 0)
            {
                return EstimatedCostUsd.Value;
            }
            int outTok = Math.Max(1, (int)Math.Round(WordCount * 1.3));
            return GeminiPricingEstimator.CalculateCost(
                actualPromptTokens: null,
                actualCandidateTokens: null,
                audioDurationSeconds: DurationSeconds,
                inputTokens: 120,
                outputTokens: outTok,
                isPolished: ActiveMode != OutputMode.Direct);
        }
    }

    public string FormattedCost(UsageCurrency currency = UsageCurrency.Inr, double usdToInrRate = 86.50)
    {
        double cost = EffectiveCostUsd;
        double amount = currency == UsageCurrency.Inr ? cost * usdToInrRate : cost;
        string symbol = currency.Symbol();
        if (amount <= 0.00001) return $"{symbol}0.00";
        return amount < 0.01
            ? $"{symbol}{amount.ToString("F3", CultureInfo.InvariantCulture)}"
            : $"{symbol}{amount.ToString("F2", CultureInfo.InvariantCulture)}";
    }

    public void SetVariant(OutputMode mode, string text)
    {
        Variants[mode.StorageKey()] = text;
        if (mode == ActiveMode)
        {
            NotifyComputedDisplayProperties();
        }
    }

    public string? TryGetVariant(OutputMode mode)
    {
        if (Variants.TryGetValue(mode.StorageKey(), out string? val) && !string.IsNullOrWhiteSpace(val))
        {
            return val;
        }
        if (Variants.TryGetValue(mode.ToString(), out string? legacyVal) && !string.IsNullOrWhiteSpace(legacyVal))
        {
            return legacyVal;
        }
        return null;
    }

    public void NotifyComputedDisplayProperties()
    {
        OnPropertyChanged(nameof(DisplayedText));
        OnPropertyChanged(nameof(WordCount));
        OnPropertyChanged(nameof(WordsPerMinute));
        OnPropertyChanged(nameof(FormattedTimeAndDuration));
        OnPropertyChanged(nameof(ShortDuration));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
}
