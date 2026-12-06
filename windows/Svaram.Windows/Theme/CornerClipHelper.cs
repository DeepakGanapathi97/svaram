using System;
using System.Windows;
using System.Windows.Media;

namespace Svaram.Windows.Theme;

/// <summary>
/// Attached helper clipping WPF Border child content strictly to rounded corners without square bleed.
/// </summary>
public static class CornerClipHelper
{
    public static readonly DependencyProperty ClipRadiusProperty =
        DependencyProperty.RegisterAttached(
            "ClipRadius",
            typeof(double),
            typeof(CornerClipHelper),
            new PropertyMetadata(-1.0, OnClipRadiusChanged));

    public static void SetClipRadius(DependencyObject element, double value) =>
        element.SetValue(ClipRadiusProperty, value);

    public static double GetClipRadius(DependencyObject element) =>
        (double)element.GetValue(ClipRadiusProperty);

    private static void OnClipRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement fe) return;
        fe.SizeChanged -= OnElementSizeChanged;
        if ((double)e.NewValue >= 0)
        {
            fe.SizeChanged += OnElementSizeChanged;
            ApplyClip(fe, (double)e.NewValue);
        }
        else
        {
            fe.Clip = null;
        }
    }

    private static void OnElementSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            ApplyClip(fe, GetClipRadius(fe));
        }
    }

    private static void ApplyClip(FrameworkElement fe, double radius)
    {
        if (fe.ActualWidth <= 0 || fe.ActualHeight <= 0) return;
        fe.Clip = new RectangleGeometry(new Rect(0, 0, fe.ActualWidth, fe.ActualHeight), radius, radius);
    }
}
