using System.Text.Json.Serialization;

namespace CodecSpike;

/// <summary>Represents the generated clips manifest produced by <c>generate_clips.sh</c>.</summary>
internal sealed class SpikeClipManifest
{
    [JsonPropertyName("clips")]
    public List<SpikeClipEntry> Clips { get; init; } = [];
}

/// <summary>Describes one speech test clip and its baseline files.</summary>
internal sealed class SpikeClipEntry
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; init; } = string.Empty;

    [JsonPropertyName("voice")]
    public string Voice { get; init; } = string.Empty;

    [JsonPropertyName("durationSeconds")]
    public double DurationSeconds { get; init; }

    [JsonPropertyName("wavFile")]
    public string WavFile { get; init; } = string.Empty;

    [JsonPropertyName("aacFile")]
    public string AacFile { get; init; } = string.Empty;

    [JsonPropertyName("oggFile")]
    public string OggFile { get; init; } = string.Empty;

    [JsonPropertyName("referenceText")]
    public string ReferenceText { get; init; } = string.Empty;
}
