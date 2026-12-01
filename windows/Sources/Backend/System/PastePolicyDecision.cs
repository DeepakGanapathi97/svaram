namespace Svaram.SystemServices;

/// <summary>Represents the evaluated delivery decision and corresponding floating pill status text.</summary>
public readonly record struct PastePolicyDecision(
    PasteOutcome Outcome,
    string PillStatusText)
{
    /// <summary>Gets a value indicating whether delivery writes the output text to the clipboard.</summary>
    public bool ShouldWriteClipboard => Outcome != PasteOutcome.InsertIntoStudio;

    /// <summary>Gets a value indicating whether delivery sends a paste command after writing the clipboard.</summary>
    public bool ShouldSendPaste => Outcome is PasteOutcome.Paste or PasteOutcome.PasteIntoOwnField;

    /// <summary>Gets a value indicating whether delivery falls back to copying without pasting.</summary>
    public bool IsCopyOnly => Outcome is PasteOutcome.CopyOnlyOwnApp
        or PasteOutcome.CopyOnlyElevated
        or PasteOutcome.CopyOnlyFocusLost
        or PasteOutcome.CopyOnlyAutoPasteOff;
}
