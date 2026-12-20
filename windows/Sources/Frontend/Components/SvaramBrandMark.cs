using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Design;
using Windows.Foundation;

namespace Svaram.Components;

/// <summary>Renders Svaram's canonical 5-bar obsidian and amber acoustic mark in vector form.</summary>
public sealed class SvaramBrandMark : UserControl
{
    private readonly double _size;

    /// <summary>Initializes a new <see cref="SvaramBrandMark"/> at the requested square size.</summary>
    public SvaramBrandMark(double size = 28, bool showBorder = true)
    {
        _size = Math.Max(12, size);
        double corner = _size * (191.0 / 850.0);

        LinearGradientBrush backgroundGradient = new()
        {
            StartPoint = new Point(0.5, 0),
            EndPoint = new Point(0.5, 1),
        };
        backgroundGradient.GradientStops.Add(new GradientStop
        {
            Color = SvaramDesignResources.ResolveColor(ElementTheme.Dark, "SvHudBayBrush"),
            Offset = 0,
        });
        backgroundGradient.GradientStops.Add(new GradientStop
        {
            Color = SvaramDesignResources.ResolveColor(ElementTheme.Dark, "SvHudBgBrush"),
            Offset = 1,
        });

        StackPanel bars = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = _size * 0.042,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            UseLayoutRounding = false,
        };

        double[] heightRatios = [0.22, 0.42, 0.56, 0.38, 0.20];
        for (int i = 0; i < heightRatios.Length; i++)
        {
            double barW = Math.Max(1.8, _size * 0.077);
            double barH = Math.Max(3.0, _size * heightRatios[i]);
            bool isAmber = i == 3;

            bars.Children.Add(new Rectangle
            {
                Width = barW,
                Height = barH,
                RadiusX = barW / 2.0,
                RadiusY = barW / 2.0,
                Fill = new SolidColorBrush(SvaramDesignResources.ResolveColor(
                    ElementTheme.Dark,
                    isAmber ? "SvHudLiveBrush" : "SvHudTextBrush")),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        Border container = new()
        {
            Width = _size,
            Height = _size,
            CornerRadius = new CornerRadius(corner),
            UseLayoutRounding = false,
            Background = backgroundGradient,
            BorderBrush = showBorder
                ? SvaramDesignResources.ResolveBrush(null, "SvHudTextBrush", opacity: 0.14)
                : null,
            BorderThickness = showBorder ? new Thickness(Math.Max(0.75, _size * 0.02)) : new Thickness(0),
            Child = bars,
        };

        Width = _size;
        Height = _size;
        Content = container;
    }
}
