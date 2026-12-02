using System.Collections.Frozen;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Svaram.AI;

/// <summary>Represents the base64-encoded audio payload attached to dictate compose requests.</summary>
public sealed partial record ComposeAudioPayload
{
    /// <summary>Minimum base64 character length required by the compose endpoint.</summary>
    // backend: prompts/compose.ts parseComposeRequest (a.data.length < 64)
    public const int MinimumBase64Length = 64;

    private static readonly FrozenSet<string> SupportedMimeSet =
        new HashSet<string>(StringComparer.Ordinal)
        {
            "audio/wav",
            "audio/aac",
            "audio/mp4",
            "audio/ogg",
            "audio/webm",
            "audio/mpeg",
        }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Gets the audio MIME types accepted by the Svaram Cloud compose endpoint.</summary>
    // backend: prompts/compose.ts AUDIO_MIME_TYPES
    public static IReadOnlySet<string> SupportedMimeTypes => SupportedMimeSet;

    /// <summary>Initializes an audio payload after validating its MIME type and base64 length.</summary>
    [JsonConstructor]
    public ComposeAudioPayload(string mimeType, string data)
    {
        string normalizedMime = NormalizeMimeType(mimeType);
        if (!SupportedMimeSet.Contains(normalizedMime))
        {
            throw new ArgumentException($"Unsupported audio MIME type '{mimeType}'.", nameof(mimeType));
        }

        if (string.IsNullOrEmpty(data) || data.Length < MinimumBase64Length || !Base64PayloadRegex().IsMatch(data))
        {
            throw new ArgumentException("Audio data must be valid base64 of at least 64 characters.", nameof(data));
        }

        MimeType = normalizedMime;
        Data = data;
    }

    /// <summary>Gets the normalized audio MIME type.</summary>
    [JsonPropertyName("mimeType")]
    public string MimeType { get; init; }

    /// <summary>Gets the base64-encoded audio data.</summary>
    [JsonPropertyName("data")]
    public string Data { get; init; }

    /// <summary>Normalizes an audio MIME type string, defaulting empty values to audio/wav.</summary>
    public static string NormalizeMimeType(string? mimeType) =>
        string.IsNullOrWhiteSpace(mimeType) ? "audio/wav" : mimeType.Trim().ToLowerInvariant();

    /// <summary>Returns whether the given MIME type is accepted by the compose endpoint.</summary>
    public static bool IsSupportedMimeType(string? mimeType) =>
        SupportedMimeSet.Contains(NormalizeMimeType(mimeType));

    /// <summary>Creates a validated <see cref="ComposeAudioPayload"/> by base64-encoding raw audio bytes.</summary>
    public static ComposeAudioPayload FromBytes(ReadOnlySpan<byte> audioData, string? mimeType = "audio/wav")
    {
        string normalizedMime = NormalizeMimeType(mimeType);
        if (!SupportedMimeSet.Contains(normalizedMime))
        {
            throw new ArgumentException($"Unsupported audio MIME type '{mimeType}'.", nameof(mimeType));
        }

        string base64 = Convert.ToBase64String(audioData);
        if (base64.Length < MinimumBase64Length)
        {
            throw new ArgumentException("Audio data is too short to satisfy the 64-character base64 minimum.", nameof(audioData));
        }

        return new ComposeAudioPayload(normalizedMime, base64);
    }

    [GeneratedRegex(@"^[A-Za-z0-9+/]+={0,2}$", RegexOptions.CultureInvariant)]
    private static partial Regex Base64PayloadRegex();
}
