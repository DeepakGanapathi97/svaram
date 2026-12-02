namespace Svaram.Audio;

/// <summary>Represents encoded audio bytes paired with their upload MIME type.</summary>
public sealed record EncodedAudio(ReadOnlyMemory<byte> Bytes, string MimeType)
{
    /// <summary>Determines whether another encoded audio payload has identical MIME type and bytes.</summary>
    public bool Equals(EncodedAudio? other) =>
        other is not null
        && string.Equals(MimeType, other.MimeType, StringComparison.Ordinal)
        && Bytes.Span.SequenceEqual(other.Bytes.Span);

    /// <summary>Returns a hash code derived from the MIME type and payload bytes.</summary>
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(MimeType, StringComparer.Ordinal);
        hash.AddBytes(Bytes.Span);
        return hash.ToHashCode();
    }
}
