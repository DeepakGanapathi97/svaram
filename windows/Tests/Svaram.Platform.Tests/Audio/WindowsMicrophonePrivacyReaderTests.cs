using Svaram.Audio;
using Xunit;

namespace Svaram.Platform.Tests.Audio;

/// <summary>Verifies CapabilityAccessManager consent-store evaluation and per-app subkey encoding.</summary>
public sealed class WindowsMicrophonePrivacyReaderTests
{
    /// <summary>Verifies Deny overrides Allow across HKLM, HKCU, NonPackaged, and per-app subkeys.</summary>
    [Fact]
    public void EvaluatesConsentValuesWithDenyPrecedence()
    {
        Assert.Equal(
            MicrophonePermissionState.Unknown,
            WindowsMicrophonePrivacyReader.EvaluateConsentValues(null, string.Empty, "   ", "Prompt"));

        Assert.Equal(
            MicrophonePermissionState.Granted,
            WindowsMicrophonePrivacyReader.EvaluateConsentValues("Allow", "allow", null));

        Assert.Equal(
            MicrophonePermissionState.Denied,
            WindowsMicrophonePrivacyReader.EvaluateConsentValues("Allow", "Deny", "Allow"));

        Assert.Equal(
            MicrophonePermissionState.Denied,
            WindowsMicrophonePrivacyReader.EvaluateConsentValues("Allow", "Allow", "deny"));
    }

    /// <summary>Verifies per-app NonPackaged subkey path encoding handles empty paths and Unicode (Hindi, Telugu, emoji, combining marks).</summary>
    [Fact]
    public void EncodesPerAppNonPackagedSubkeyForEmptyAndUnicodePaths()
    {
        Assert.Null(WindowsMicrophonePrivacyReader.TryBuildPerAppSubkeyName(null));
        Assert.Null(WindowsMicrophonePrivacyReader.TryBuildPerAppSubkeyName("   "));

        const string unicodePath = "C:\\Users\\తెలుగు\\नमस्ते\\e\u0301🎤\\Svaram.exe";
        string? encoded = WindowsMicrophonePrivacyReader.TryBuildPerAppSubkeyName(unicodePath);
        Assert.Equal("C:#Users#తెలుగు#नमस्ते#e\u0301🎤#Svaram.exe", encoded);
    }
}
