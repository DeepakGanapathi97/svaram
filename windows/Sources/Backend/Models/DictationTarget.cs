using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Specifies whether a dictation result pastes into an external app or inserts into Studio's draft.</summary>
[JsonConverter(typeof(DictationTargetJsonConverter))]
public enum DictationTarget
{
    /// <summary>Pastes dictated text into the active external application.</summary>
    External,

    /// <summary>Inserts dictated text into Svaram Studio's draft editor.</summary>
    Studio,
}
