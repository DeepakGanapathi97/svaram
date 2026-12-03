using System.Text;

namespace Svaram.SystemServices;

/// <summary>Represents an immutable multi-format clipboard snapshot captured before pasting.</summary>
// macOS: AccessibilityBridge.PasteboardItemSnapshot
public sealed record ClipboardSnapshot(IReadOnlyList<ClipboardFormatData> Entries)
{
    private const uint CfTextFormatId = 1;
    private const uint CfUnicodeTextFormatId = 13;

    /// <summary>Gets a value indicating whether the snapshot contains no clipboard format entries.</summary>
    public bool IsEmpty => Entries.Count == 0;

    /// <summary>Extracts plain Unicode text from <c>CF_UNICODETEXT</c> (13) or <c>CF_TEXT</c> (1) entries, if present.</summary>
    public string? TryExtractText()
    {
        foreach (ClipboardFormatData entry in Entries)
        {
            if (entry.FormatId == CfUnicodeTextFormatId
                || string.Equals(entry.FormatName, "CF_UNICODETEXT", StringComparison.Ordinal))
            {
                string decoded = Encoding.Unicode.GetString(entry.Data.Span);
                int nul = decoded.IndexOf('\0');
                return nul >= 0 ? decoded[..nul] : decoded;
            }
        }

        foreach (ClipboardFormatData entry in Entries)
        {
            if (entry.FormatId == CfTextFormatId
                || string.Equals(entry.FormatName, "CF_TEXT", StringComparison.Ordinal))
            {
                string decoded = Encoding.UTF8.GetString(entry.Data.Span);
                int nul = decoded.IndexOf('\0');
                return nul >= 0 ? decoded[..nul] : decoded;
            }
        }

        return null;
    }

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
