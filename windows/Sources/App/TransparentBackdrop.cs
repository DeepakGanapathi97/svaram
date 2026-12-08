using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Svaram.Platform;
using Windows.UI;

namespace Svaram.App;

/// <summary>
/// System backdrop that paints nothing, so a borderless window shows only the XAML it hosts.
/// The floating pill uses it to float as a capsule instead of a dark rectangle.
/// </summary>
public sealed class TransparentBackdrop : SystemBackdrop
{
    /// <inheritdoc />
    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        ArgumentNullException.ThrowIfNull(connectedTarget);
        base.OnTargetConnected(connectedTarget, xamlRoot);
        connectedTarget.SystemBackdrop = WindowsSystemCompositor.GetForCurrentThread().CreateColorBrush(Color.FromArgb(0, 0, 0, 0));
    }

    /// <inheritdoc />
    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        ArgumentNullException.ThrowIfNull(disconnectedTarget);
        disconnectedTarget.SystemBackdrop = null;
        base.OnTargetDisconnected(disconnectedTarget);
    }
}
