using Svaram.Models;

namespace Svaram.SystemServices;

/// <summary>Dispatches OS-level paste input into external applications or focused controls inside Svaram.</summary>
public interface ITextInserter
{
    /// <summary>Sends a paste shortcut (Ctrl+V) to the foreground target application.</summary>
    Task<bool> SendPasteInputAsync(ActiveAppContext targetContext, CancellationToken cancellationToken = default);

    /// <summary>Pastes dictated text directly into the currently focused editable field inside Svaram.</summary>
    Task<bool> PasteIntoOwnFieldAsync(string text, CancellationToken cancellationToken = default);
}
