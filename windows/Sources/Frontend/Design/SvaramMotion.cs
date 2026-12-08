using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.ViewManagement;

namespace Svaram.Design;

/// <summary>
/// Svaram motion tokens for WinUI (<c>SvMotionFast</c>, <c>SvMotionStandard</c>, <c>SvMotionSmooth</c>)
/// and helpers that attach implicit transitions only while Windows animation effects are on.
/// </summary>
public static class SvaramMotion
{
    /// <summary>Hover, press, and small state changes (<c>SvMotionFast</c>).</summary>
    public static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(140);

    /// <summary>Content swaps and panel reveals (<c>SvMotionStandard</c>).</summary>
    public static readonly TimeSpan Standard = TimeSpan.FromMilliseconds(200);

    /// <summary>Larger surface entrances such as the floating pill (<c>SvMotionSmooth</c>).</summary>
    public static readonly TimeSpan Smooth = TimeSpan.FromMilliseconds(320);

    private static readonly Lazy<UISettings?> Settings = new(CreateSettings);

    /// <summary>
    /// Gets whether Windows "Animation effects" is on. When it is off, every helper here
    /// removes its transition so state changes apply instantly.
    /// </summary>
    public static bool AnimationsEnabled
    {
        get
        {
            try
            {
                return Settings.Value?.AnimationsEnabled ?? true;
            }
            catch (COMException)
            {
                return true;
            }
        }
    }

    /// <summary>Cross-fades a border's background color whenever its brush changes.</summary>
    public static void AnimateBackground(Border border, TimeSpan? duration = null)
    {
        ArgumentNullException.ThrowIfNull(border);
        border.BackgroundTransition = AnimationsEnabled
            ? new BrushTransition { Duration = duration ?? Fast }
            : null;
    }

    /// <summary>Animates changes to <see cref="UIElement.Scale"/> on <paramref name="element"/>.</summary>
    public static void AnimateScale(UIElement element, TimeSpan? duration = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.ScaleTransition = AnimationsEnabled
            ? new Vector3Transition { Duration = duration ?? Fast }
            : null;
    }

    /// <summary>Animates changes to <see cref="UIElement.Opacity"/> on <paramref name="element"/>.</summary>
    public static void AnimateOpacity(UIElement element, TimeSpan? duration = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.OpacityTransition = AnimationsEnabled
            ? new ScalarTransition { Duration = duration ?? Fast }
            : null;
    }

    private static UISettings? CreateSettings()
    {
        try
        {
            return new UISettings();
        }
        catch (COMException)
        {
            return null;
        }
    }
}
