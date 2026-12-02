namespace Svaram.State;

/// <summary>Identifies the Studio action that produced a programmatic draft edit operation.</summary>
public enum StudioTextEditKind
{
    /// <summary>Inserted dictated or recent-transcript text into the Studio draft.</summary>
    Insert,

    /// <summary>Replaced the entire draft or active selection with formatted output.</summary>
    FormatReplace,

    /// <summary>Cleared the entire Studio draft.</summary>
    Clear,
}
