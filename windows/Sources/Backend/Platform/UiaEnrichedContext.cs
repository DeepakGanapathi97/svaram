namespace Svaram.Platform;

/// <summary>Holds raw UI Automation capture results prior to sanitization.</summary>
internal sealed record UiaEnrichedContext(
    int FocusedProcessId,
    bool IsPassword,
    string? RawSelectedText,
    string? RawSurroundingText,
    int? SelectedLocationUtf16,
    int? SelectedLengthUtf16,
    string? RawBrowserAddress = null);
