using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Defines the top-level navigation tabs in the Svaram hub window.</summary>
[JsonConverter(typeof(HubTabJsonConverter))]
public enum HubTab
{
    /// <summary>Studio dictation drafting and testing workspace.</summary>
    Studio,

    /// <summary>Dictation history and variant transformation cards.</summary>
    Transcripts,

    /// <summary>Personal vocabulary and dictionary terms.</summary>
    Vocabulary,

    /// <summary>Application preferences and mode customization.</summary>
    Preferences,

    /// <summary>First-launch setup and help guide.</summary>
    Guide,
}
