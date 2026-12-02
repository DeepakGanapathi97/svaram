namespace Svaram.SystemServices;

/// <summary>Represents an immutable multi-format clipboard snapshot captured before pasting.</summary>
// macOS: AccessibilityBridge.PasteboardItemSnapshot
public sealed record ClipboardSnapshot(IReadOnlyList<ClipboardFormatData> Entries)
{
    /// <summary>Gets a value indicating whether the snapshot contains no clipboard format entries.</summary>
    public bool IsEmpty => Entries.Count == 0;

    /// <summary>Determines structural equality across all captured clipboard entries.</summary>
    public bool Equals(ClipboardSnapshot? other) =>
        other is not null && Entries.SequenceEqual(other.Entries);

    /// <summary>Computes a structural hash code over all captured clipboard entries.</summary>
    public override int GetHashCode()
    {
        HashCode hc = new();
        foreach (ClipboardFormatData entry in Entries)
        {
            hc.Add(entry);
        }

        return hc.ToHashCode();
    }
}
