namespace Svaram.SystemServices;

/// <summary>Represents one captured clipboard format payload.</summary>
public sealed record ClipboardFormatData(
    uint FormatId,
    string FormatName,
    ReadOnlyMemory<byte> Data)
{
    /// <summary>Determines value equality across format id, format name, and payload bytes.</summary>
    public bool Equals(ClipboardFormatData? other) =>
        other is not null
        && FormatId == other.FormatId
        && string.Equals(FormatName, other.FormatName, StringComparison.Ordinal)
        && Data.Span.SequenceEqual(other.Data.Span);

    /// <summary>Computes a hash code covering format metadata and payload bytes.</summary>
    public override int GetHashCode()
    {
        HashCode hc = new();
        hc.Add(FormatId);
        hc.Add(FormatName, StringComparer.Ordinal);
        hc.AddBytes(Data.Span);
        return hc.ToHashCode();
    }
}
