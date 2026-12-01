namespace Svaram.SystemServices;

/// <summary>Represents the delivery action selected by <see cref="PastePolicy"/>.</summary>
public enum PasteOutcome
{
    /// <summary>Insert dictated text directly into Svaram Studio's draft editor.</summary>
    InsertIntoStudio,

    /// <summary>Paste dictated text into a focused editable field inside Svaram.</summary>
    PasteIntoOwnField,

    /// <summary>Copy output to the clipboard only because Svaram is focused without an editable target field.</summary>
    CopyOnlyOwnApp,

    /// <summary>Write text to the clipboard and send Ctrl+V to the foreground external application.</summary>
    Paste,

    /// <summary>Copy output to the clipboard only because the target window runs elevated (UIPI blocked).</summary>
    CopyOnlyElevated,

    /// <summary>Copy output to the clipboard only because target window focus was lost before pasting.</summary>
    CopyOnlyFocusLost,

    /// <summary>Copy output to the clipboard only because Auto-Paste is disabled in preferences.</summary>
    CopyOnlyAutoPasteOff,
}
