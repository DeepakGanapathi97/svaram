using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Defines the theme appearance preference for the hub window.</summary>
[JsonConverter(typeof(AppearancePreferenceJsonConverter))]
public enum AppearancePreference
{
    /// <summary>Follows the operating system light or dark theme.</summary>
    System,

    /// <summary>Uses the light hub theme.</summary>
    Light,

    /// <summary>Uses the dark hub theme.</summary>
    Dark,
}
