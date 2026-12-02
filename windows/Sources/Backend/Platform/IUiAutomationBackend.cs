namespace Svaram.Platform;

/// <summary>Executes single-threaded COM UI Automation queries on the dedicated STA thread.</summary>
internal interface IUiAutomationBackend : IDisposable
{
    /// <summary>Initializes the single UI Automation COM instance on the STA thread.</summary>
    void Initialize();

    /// <summary>Reads focused element security, selection, surrounding text, and optional browser address.</summary>
    UiaEnrichedContext CaptureFocusedContext(UiaCaptureRequest request, CancellationToken cancellationToken);
}
