using System;
using System.Windows;
using System.Windows.Controls;

namespace Svaram.Windows.Controls;

public partial class SvaramBrandMark : UserControl
{
    public static readonly DependencyProperty MarkSizeProperty =
        DependencyProperty.Register(nameof(MarkSize), typeof(double), typeof(SvaramBrandMark),
            new PropertyMetadata(27.0, OnSizePropChanged));

    public double MarkSize
    {
        get => (double)GetValue(MarkSizeProperty);
        set => SetValue(MarkSizeProperty, value);
    }

    public SvaramBrandMark()
    {
        InitializeComponent();
        ApplyDimensions(MarkSize);
    }

    private static void OnSizePropChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SvaramBrandMark mark) mark.ApplyDimensions((double)e.NewValue);
    }

    private void ApplyDimensions(double size)
    {
        Width = size;
        Height = size;
        SquircleBorder.Width = size;
        SquircleBorder.Height = size;
        SquircleBorder.CornerRadius = new CornerRadius(size * (191.0 / 850.0));
        SquircleBorder.BorderThickness = new Thickness(Math.Max(0.75, size * 0.02));

        double barW = Math.Max(1.8, size * 0.077);
        double spacing = size * 0.042;
        double[] ratios = [0.22, 0.42, 0.56, 0.38, 0.20];
        Border[] bars = [Bar0, Bar1, Bar2, Bar3, Bar4];

        for (int i = 0; i < bars.Length; i++)
        {
            bars[i].Width = barW;
            bars[i].Height = Math.Max(3.0, size * ratios[i]);
            bars[i].CornerRadius = new CornerRadius(barW / 2.0);
            bars[i].Margin = i < bars.Length - 1 ? new Thickness(0, 0, spacing, 0) : new Thickness(0);
        }
    }
}
