using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Identifies the four first-launch onboarding setup steps.</summary>
[JsonConverter(typeof(SetupStepIDJsonConverter))]
public enum SetupStepID
{
    /// <summary>Microphone permission step.</summary>
    Microphone,

    /// <summary>Pasting access step.</summary>
    Accessibility,

    /// <summary>Shortcut selection step.</summary>
    Shortcut,

    /// <summary>Try-a-dictation verification step.</summary>
    TryIt,
}
