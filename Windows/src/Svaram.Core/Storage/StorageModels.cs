// Windows/src/Svaram.Core/Storage/StorageModels.cs
// Storage data models for settings, history, and usage.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.Text.Json.Serialization;

namespace Svaram.Core.Storage;

public sealed class UserSettings
{
    [JsonPropertyName("hotkey")]
    public string Hotkey { get; set; } = "RightAlt";

    [JsonPropertyName("launch_at_login")]
    public bool LaunchAtLogin { get; set; } = false;

    [JsonPropertyName("output_mode")]
    public string OutputMode { get; set; } = "natural";

    [JsonPropertyName("retention_option")]
    public string RetentionOption { get; set; } = "days30";

    [JsonPropertyName("sound_effects")]
    public bool SoundEffects { get; set; } = true;

    [JsonPropertyName("smart_contextual_polishing")]
    public bool SmartContextualPolishing { get; set; } = true;

    [JsonPropertyName("output_language")]
    public string OutputLanguage { get; set; } = "auto";
}

public sealed class HistoryRecord
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;

    [JsonPropertyName("timestamp")]
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;

    [JsonPropertyName("duration_seconds")]
    public double DurationSeconds { get; set; }

    [JsonPropertyName("word_count")]
    public int WordCount { get; set; }

    [JsonPropertyName("app_category")]
    public string AppCategory { get; set; } = "General";

    [JsonPropertyName("output_mode")]
    public string OutputMode { get; set; } = "natural";
}

public sealed class DailyUsageRecord
{
    [JsonPropertyName("date")]
    public string Date { get; set; } = string.Empty;

    [JsonPropertyName("seconds_used")]
    public int SecondsUsed { get; set; }

    [JsonPropertyName("dictation_count")]
    public int DictationCount { get; set; }

    [JsonPropertyName("words_count")]
    public int WordsCount { get; set; }
}
