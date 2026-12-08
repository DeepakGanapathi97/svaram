using System.Numerics;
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

    /// <summary>
    /// Brings a freshly shown view in: it fades from 0 and rises <paramref name="offsetY"/> DIPs over
    /// <see cref="Standard"/>, the WinUI page entrance. Shows it at once when animation effects are off.
    /// </summary>
    public static void PlayEntrance(UIElement element, float offsetY = 8f)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.OpacityTransition = null;
        element.TranslationTransition = null;
        if (!AnimationsEnabled)
        {
            element.Opacity = 1;
            element.Translation = Vector3.Zero;
            return;
        }

        element.Opacity = 0;
        element.Translation = new Vector3(0f, offsetY, 0f);
        element.DispatcherQueue.TryEnqueue(() =>
        {
            element.OpacityTransition = new ScalarTransition { Duration = Standard };
            element.TranslationTransition = new Vector3Transition { Duration = Standard };
            element.Opacity = 1;
            element.Translation = Vector3.Zero;
        });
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
