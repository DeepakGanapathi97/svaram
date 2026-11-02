// Windows/src/Svaram.App/Pill/Waveform.cs
// High-performance custom WPF element drawing 14 audio waveform bars in OnRender with zero per-frame allocations

using System;
using System.Windows;
using System.Windows.Media;

namespace Svaram.App.Pill;

public sealed class Waveform : FrameworkElement
{
    public const int BarCount = 14;
    public const double BarWidth = 3.0;
    public const double BarSpacing = 2.5;
    public const double MinBarHeight = 4.0;
    public const double MaxBarHeight = 22.0;

    private static readonly Brush AmberBrush = new SolidColorBrush(Color.FromRgb(0xF2, 0xA6, 0x49));
    private static readonly Pen OutlinePen = new(Brushes.Transparent, 0);

    private readonly double[] _barHeights = new double[BarCount];
    private readonly Random _jitter = new(42);

    static Waveform()
    {
        AmberBrush.Freeze();
        OutlinePen.Freeze();
    }

    public Waveform()
    {
        Width = (BarCount * BarWidth) + ((BarCount - 1) * BarSpacing); // 14*3 + 13*2.5 = 42 + 32.5 = 74.5 DIP
        Height = MaxBarHeight;

        for (int i = 0; i < BarCount; i++)
        {
            _barHeights[i] = MinBarHeight;
        }
    }

    public void UpdateLevel(float level)
    {
        double targetHeight = Math.Clamp(MinBarHeight + (level * (MaxBarHeight - MinBarHeight)), MinBarHeight, MaxBarHeight);

        // Symmetric bell-shaped weighting across the 14 bars
        for (int i = 0; i < BarCount; i++)
        {
            double centerDist = Math.Abs(i - 6.5) / 6.5; // 0 at center, 1 at edges
            double weight = 1.0 - (centerDist * 0.55);   // center is taller than edges
            double jitter = (_jitter.NextDouble() - 0.5) * 2.0;

            double desired = Math.Clamp((targetHeight * weight) + jitter, MinBarHeight, MaxBarHeight);
            // Smooth decay / spring toward desired height
            _barHeights[i] = (_barHeights[i] * 0.4) + (desired * 0.6);
        }

        InvalidateVisual();
    }

    public void Reset()
    {
        for (int i = 0; i < BarCount; i++)
        {
            _barHeights[i] = MinBarHeight;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double centerY = ActualHeight / 2.0;
        double x = 0;

        for (int i = 0; i < BarCount; i++)
        {
            double barHeight = _barHeights[i];
            double y = centerY - (barHeight / 2.0);

            var rect = new Rect(x, y, BarWidth, barHeight);
            dc.DrawRoundedRectangle(AmberBrush, null, rect, 1.5, 1.5);

            x += BarWidth + BarSpacing;
        }
    }
}
