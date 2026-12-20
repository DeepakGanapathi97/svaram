using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace Svaram.Components;

/// <summary>
/// GPU-accelerated WinUI 3 Composition motion primitives calibrated to Svaram's
/// motion tokens (<c>140ms</c> / <c>200ms</c> / <c>320ms</c>, <c>cubic-bezier(0.22, 1, 0.36, 1)</c>).
/// </summary>
public static class SvaramMotion
{
    /// <summary>Fast interactive micro-transition duration (<c>140ms</c>).</summary>
    public static readonly TimeSpan FastDuration = TimeSpan.FromMilliseconds(140);

    /// <summary>Standard surface transition duration (<c>200ms</c>).</summary>
    public static readonly TimeSpan StandardDuration = TimeSpan.FromMilliseconds(200);

    /// <summary>Smooth page or modal entrance duration (<c>320ms</c>).</summary>
    public static readonly TimeSpan SmoothDuration = TimeSpan.FromMilliseconds(320);

    /// <summary>Creates Svaram's exponential ease-out curve (<c>0.22, 1.0, 0.36, 1.0</c>).</summary>
    public static CubicBezierEasingFunction CreateEaseOut(Compositor compositor)
    {
        ArgumentNullException.ThrowIfNull(compositor);
        return compositor.CreateCubicBezierEasingFunction(
            new Vector2(0.22f, 1.0f),
            new Vector2(0.36f, 1.0f));
    }

    /// <summary>Attaches a subtle tactile GPU press spring (<c>0.975</c> down -> <c>1.0</c> up) to a clickable control.</summary>
    public static void AttachPressSpring(
        UIElement interactiveHost,
        UIElement? visualTarget = null,
        float pressedScale = 0.975f)
    {
        ArgumentNullException.ThrowIfNull(interactiveHost);
        UIElement target = visualTarget ?? interactiveHost;

        interactiveHost.PointerPressed += (_, _) => AnimateScale(target, pressedScale, 85);
        interactiveHost.PointerReleased += (_, _) => AnimateScale(target, 1.0f, 160);
        interactiveHost.PointerCaptureLost += (_, _) => AnimateScale(target, 1.0f, 160);
        interactiveHost.PointerCanceled += (_, _) => AnimateScale(target, 1.0f, 160);
    }

    /// <summary>Animates uniform XY scale around the target's center point.</summary>
    public static void AnimateScale(UIElement target, float targetScale, int durationMs = 140)
    {
        ArgumentNullException.ThrowIfNull(target);
        try
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(target);
            if (visual.Compositor is not { } compositor)
            {
                return;
            }

            if (target is FrameworkElement fe && fe.ActualWidth > 0 && fe.ActualHeight > 0)
            {
                visual.CenterPoint = new Vector3(
                    (float)(fe.ActualWidth * 0.5),
                    (float)(fe.ActualHeight * 0.5),
                    0f);
            }

            Vector3KeyFrameAnimation anim = compositor.CreateVector3KeyFrameAnimation();
            anim.Duration = TimeSpan.FromMilliseconds(Math.Max(16, durationMs));
            anim.InsertKeyFrame(1.0f, new Vector3(targetScale, targetScale, 1.0f), CreateEaseOut(compositor));
            visual.StartAnimation("Scale", anim);
        }
        catch
        {
        }
    }

    /// <summary>
    /// Plays a brief upward slide and opacity fade-in when switching views or revealing controls.
    /// Tuned to <c>105ms</c> so interactive transitions stay silky while completing within <c>120ms</c> layout frames.
    /// </summary>
    public static void AnimateEntrance(UIElement target, float slideDistanceY = 6.0f, int durationMs = 105)
    {
        ArgumentNullException.ThrowIfNull(target);
        try
        {
            ElementCompositionPreview.SetIsTranslationEnabled(target, true);
            Visual visual = ElementCompositionPreview.GetElementVisual(target);
            if (visual.Compositor is not { } compositor)
            {
                return;
            }

            CubicBezierEasingFunction easeOut = CreateEaseOut(compositor);
            TimeSpan duration = TimeSpan.FromMilliseconds(Math.Max(16, durationMs));

            ScalarKeyFrameAnimation opacityAnim = compositor.CreateScalarKeyFrameAnimation();
            opacityAnim.Duration = duration;
            opacityAnim.InsertKeyFrame(0.0f, 0.86f);
            opacityAnim.InsertKeyFrame(1.0f, 1.0f, easeOut);
            visual.StartAnimation("Opacity", opacityAnim);

            Vector3KeyFrameAnimation translateAnim = compositor.CreateVector3KeyFrameAnimation();
            translateAnim.Duration = duration;
            translateAnim.InsertKeyFrame(0.0f, new Vector3(0f, slideDistanceY, 0f));
            translateAnim.InsertKeyFrame(1.0f, Vector3.Zero, easeOut);
            visual.StartAnimation("Translation", translateAnim);
        }
        catch
        {
        }
    }

    /// <summary>Enables subtle implicit GPU offset transitions so sibling items settle smoothly on resize or reflow.</summary>
    public static void EnableImplicitOffsetAnimation(UIElement target, int durationMs = 180)
    {
        ArgumentNullException.ThrowIfNull(target);
        try
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(target);
            if (visual.Compositor is not { } compositor)
            {
                return;
            }

            Vector3KeyFrameAnimation offsetAnim = compositor.CreateVector3KeyFrameAnimation();
            offsetAnim.Target = "Offset";
            offsetAnim.InsertExpressionKeyFrame(1.0f, "this.FinalValue", CreateEaseOut(compositor));
            offsetAnim.Duration = TimeSpan.FromMilliseconds(Math.Max(16, durationMs));

            ImplicitAnimationCollection collection = visual.ImplicitAnimations ?? compositor.CreateImplicitAnimationCollection();
            collection["Offset"] = offsetAnim;
            visual.ImplicitAnimations = collection;
        }
        catch
        {
        }
    }

    /// <summary>Starts or stops a continuous breathing opacity pulse on an indicator dot while recording.</summary>
    public static void SetBreathingPulse(UIElement target, bool active)
    {
        ArgumentNullException.ThrowIfNull(target);
        try
        {
            Visual visual = ElementCompositionPreview.GetElementVisual(target);
            if (!active || visual.Compositor is not { } compositor)
            {
                visual.StopAnimation("Opacity");
                visual.Opacity = 1.0f;
                return;
            }

            ScalarKeyFrameAnimation pulse = compositor.CreateScalarKeyFrameAnimation();
            pulse.Duration = TimeSpan.FromMilliseconds(1300);
            pulse.IterationBehavior = AnimationIterationBehavior.Forever;
            pulse.InsertKeyFrame(0.0f, 1.0f);
            pulse.InsertKeyFrame(0.5f, 0.38f, CreateEaseOut(compositor));
            pulse.InsertKeyFrame(1.0f, 1.0f, CreateEaseOut(compositor));
            visual.StartAnimation("Opacity", pulse);
        }
        catch
        {
        }
    }
}
