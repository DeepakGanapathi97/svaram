using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Defines automatic expiration windows for dictation history.</summary>
[JsonConverter(typeof(HistoryRetentionOptionJsonConverter))]
public enum HistoryRetentionOption
{
    /// <summary>Retains dictation history for 30 days.</summary>
    ThirtyDays,

    /// <summary>Retains dictation history for 7 days.</summary>
    SevenDays,

    /// <summary>Retains dictation history for 24 hours.</summary>
    TwentyFourHours,

    /// <summary>Retains dictation history for 1 hour.</summary>
    OneHour,
}
