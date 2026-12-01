namespace Svaram.State;

/// <summary>
/// Describes an atomic UTF-16 range replacement on <see cref="AppState.StudioDraft"/> so the UI editor
/// can apply model-driven edits through its native undo stack (for example WinUI <c>RichEditBox</c>).
/// </summary>
/// <remarks>
/// Contract for Phase 3 UI integration:
/// <list type="number">
/// <item><description><see cref="AppState"/> updates <see cref="AppState.StudioDraft"/> and <see cref="AppState.StudioSelection"/> first, then raises <see cref="AppState.StudioTextEditRequested"/> on the UI dispatcher.</description></item>
/// <item><description><see cref="RangeLocation"/> and <see cref="RangeLength"/> are UTF-16 offsets bounded to the document text immediately before this edit.</description></item>
/// <item><description>Replacing <c>[RangeLocation, RangeLocation + RangeLength)</c> with <see cref="ReplacementText"/> produces the exact new <see cref="AppState.StudioDraft"/>.</description></item>
/// <item><description>The UI editor should guard its <c>TextChanged</c> handler against re-entrancy, apply the range replacement through its document model so <c>Ctrl+Z</c> undoes the operation in one step, and restore selection to <see cref="SelectionLocation"/>/<see cref="SelectionLength"/>.</description></item>
/// </list>
/// </remarks>
public sealed record StudioTextEditOperation(
    StudioTextEditKind Kind,
    int RangeLocation,
    int RangeLength,
    string ReplacementText,
    int SelectionLocation,
    int SelectionLength);
