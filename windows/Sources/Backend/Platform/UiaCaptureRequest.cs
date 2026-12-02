namespace Svaram.Platform;

/// <summary>Describes a bounded UI Automation capture request executed on the dedicated STA thread.</summary>
internal sealed record UiaCaptureRequest(
    IntPtr WindowHandle,
    int TargetProcessId,
    int OwnProcessId,
    bool ShouldProbeBrowserAddressBar,
    TimeSpan TotalBudget,
    TimeSpan AddressBarLookupBudget);
