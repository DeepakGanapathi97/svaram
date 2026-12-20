using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Svaram.Platform;
using Windows.UI;

namespace Svaram.App;

/// <summary>
/// System backdrop that paints a zero-alpha composition color brush so a DWM alpha-enabled
/// borderless window shows only the XAML it hosts instead of an opaque rectangle.
/// </summary>
public sealed class TransparentBackdrop : SystemBackdrop
{
    private readonly Dictionary<ICompositionSupportsSystemBackdrop, Windows.UI.Composition.CompositionColorBrush> _brushes = new();

    /// <inheritdoc />
    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        ArgumentNullException.ThrowIfNull(connectedTarget);
        base.OnTargetConnected(connectedTarget, xamlRoot);

        if (_brushes.Remove(connectedTarget, out Windows.UI.Composition.CompositionColorBrush? previous))
        {
            previous.Dispose();
        }

        Windows.UI.Composition.CompositionColorBrush brush =
            WindowsSystemCompositor.GetForCurrentThread().CreateColorBrush(Color.FromArgb(0, 0, 0, 0));
        _brushes[connectedTarget] = brush;
        connectedTarget.SystemBackdrop = brush;
    }

    /// <inheritdoc />
    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        ArgumentNullException.ThrowIfNull(disconnectedTarget);
        disconnectedTarget.SystemBackdrop = null;
        if (_brushes.Remove(disconnectedTarget, out Windows.UI.Composition.CompositionColorBrush? brush))
        {
            brush.Dispose();
        }

        base.OnTargetDisconnected(disconnectedTarget);
    }
}
