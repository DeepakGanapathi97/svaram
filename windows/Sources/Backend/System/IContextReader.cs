using Svaram.Models;

namespace Svaram.SystemServices;

/// <summary>Reads foreground application and UI Automation cursor context within a bounded budget.</summary>
public interface IContextReader
{
    /// <summary>Captures immediate application identity and category without inspecting UI Automation text.</summary>
    ActiveAppContext CaptureBaseline();

    /// <summary>Captures enriched window, document, selection, and surrounding text within <paramref name="budget"/>.</summary>
    Task<ActiveAppContext> CaptureAsync(TimeSpan budget, CancellationToken cancellationToken = default);
}
