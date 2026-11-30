namespace Svaram.Models;

/// <summary>Provides pure UTF-16 text insertion rules for Studio's draft editor.</summary>
public static class StudioDraftEditor
{
    /// <summary>Replaces the selection or appends a new paragraph, adding spacing where words would touch.</summary>
    public static (string Draft, int Cursor) Insert(string text, string draft, (int Location, int Length)? selection = null)
    {
        string safeText = text ?? string.Empty;
        string safeDraft = draft ?? string.Empty;
        string addition = safeText.Trim();

        if (selection is not { } range
            || range.Location < 0
            || range.Length < 0
            || range.Location > safeDraft.Length
            || range.Length > safeDraft.Length - range.Location)
        {
            string baseText = safeDraft.Trim();
            string combined = baseText.Length == 0 ? addition : $"{baseText}\n\n{addition}";
            return (combined, combined.Length);
        }

        string piece = addition;
        if (range.Location > 0)
        {
            char before = safeDraft[range.Location - 1];
            if (!char.IsWhiteSpace(before))
            {
                piece = $" {piece}";
            }
        }

        int afterIndex = range.Location + range.Length;
        if (afterIndex < safeDraft.Length)
        {
            char after = safeDraft[afterIndex];
            if (!char.IsWhiteSpace(after) && !char.IsPunctuation(after))
            {
                piece = $"{piece} ";
            }
        }

        string updated = string.Concat(safeDraft.AsSpan(0, range.Location), piece, safeDraft.AsSpan(afterIndex));
        return (updated, range.Location + piece.Length);
    }
}
