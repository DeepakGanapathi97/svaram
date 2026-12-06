using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Svaram.Windows.Controls;

/// <summary>
/// Audio-reactive vertical capsule bars matching Svaram's calm resting dots and live amber resonance bar.
/// </summary>
public partial class AcousticLiveBarsControl : UserControl
{
    private static readonly double[] EnvelopeWeights = [0.56, 0.80, 0.96, 1.0, 0.88, 0.72, 0.90, 0.60];
    private static readonly double[] RestingDotHeights = [5, 5, 7, 9, 6, 7, 5, 5];
    private const double SmoothingAlpha = 0.42;

    private static readonly Brush MutedEdgeFallbackBrush = CreateFrozenBrush(87, 92, 105);
    private static readonly DropShadowEffect ActiveAmberGlowEffect = CreateFrozenAmberGlow();

    private readonly List<Border> _bars = new();
    private double[] _smoothedHeights = [];

    private Brush? _cachedAmberBrush;
    private Brush? _cachedAmberPrimaryBrush;
    private Brush? _cachedWhiteBrush;
    private Brush? _cachedMutedLightBrush;
    private bool _wasActiveRendered;

    public static readonly DependencyProperty BarCountProperty =
        DependencyProperty.Register(nameof(BarCount), typeof(int), typeof(AcousticLiveBarsControl), new PropertyMetadata(8, OnLayoutConfigChanged));

    public static readonly DependencyProperty BarWidthProperty =
        DependencyProperty.Register(nameof(BarWidth), typeof(double), typeof(AcousticLiveBarsControl), new PropertyMetadata(5.0, OnLayoutConfigChanged));

    public static readonly DependencyProperty BarSpacingProperty =
        DependencyProperty.Register(nameof(BarSpacing), typeof(double), typeof(AcousticLiveBarsControl), new PropertyMetadata(7.0, OnLayoutConfigChanged));

    public static readonly DependencyProperty MaxBarHeightProperty =
        DependencyProperty.Register(nameof(MaxBarHeight), typeof(double), typeof(AcousticLiveBarsControl), new PropertyMetadata(36.0, OnLayoutConfigChanged));

    public static readonly DependencyProperty RestingHeightProperty =
        DependencyProperty.Register(nameof(RestingHeight), typeof(double), typeof(AcousticLiveBarsControl), new PropertyMetadata(6.0, OnLayoutConfigChanged));

    public static readonly DependencyProperty HighlightIndexProperty =
        DependencyProperty.Register(nameof(HighlightIndex), typeof(int), typeof(AcousticLiveBarsControl), new PropertyMetadata(4, OnLayoutConfigChanged));

    public int BarCount { get => (int)GetValue(BarCountProperty); set => SetValue(BarCountProperty, value); }
    public double BarWidth { get => (double)GetValue(BarWidthProperty); set => SetValue(BarWidthProperty, value); }
    public double BarSpacing { get => (double)GetValue(BarSpacingProperty); set => SetValue(BarSpacingProperty, value); }
    public double MaxBarHeight { get => (double)GetValue(MaxBarHeightProperty); set => SetValue(MaxBarHeightProperty, value); }
    public double RestingHeight { get => (double)GetValue(RestingHeightProperty); set => SetValue(RestingHeightProperty, value); }
    public int HighlightIndex { get => (int)GetValue(HighlightIndexProperty); set => SetValue(HighlightIndexProperty, value); }

    private bool _isActive;
    private double[] _levels = [0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12];

    public AcousticLiveBarsControl()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            RebuildBars();
            RenderLevels(_levels, _isActive);
        };
    }

    public void UpdateState(double[] levels, bool isActive)
    {
        _levels = levels;
        _isActive = isActive;
        RenderLevels(levels, isActive);
    }

    private static void OnLayoutConfigChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AcousticLiveBarsControl ctrl)
        {
            ctrl.RebuildBars();
            ctrl.RenderLevels(ctrl._levels, ctrl._isActive);
        }
    }

    private void RebuildBars()
    {
        BarsPanel.Children.Clear();
        _bars.Clear();
        BarsPanel.Height = MaxBarHeight;
        _smoothedHeights = new double[BarCount];

        for (int i = 0; i < BarCount; i++)
        {
            double initialDot = i < RestingDotHeights.Length ? RestingDotHeights[i] : RestingHeight;
            _smoothedHeights[i] = Math.Min(MaxBarHeight, Math.Max(4.0, initialDot * (BarWidth / 5.0)));
            var bar = new Border
            {
                Width = BarWidth,
                CornerRadius = new CornerRadius(BarWidth / 2.0),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = i < BarCount - 1 ? new Thickness(0, 0, BarSpacing, 0) : new Thickness(0)
            };
            _bars.Add(bar);
            BarsPanel.Children.Add(bar);
        }
        EnsureThemeBrushes();
    }

    private void EnsureThemeBrushes()
    {
        _cachedAmberBrush ??= Application.Current?.TryFindResource("BrushAccentAmber") as Brush ?? Brushes.Orange;
        _cachedAmberPrimaryBrush ??= Application.Current?.TryFindResource("BrushAccentPrimary") as Brush ?? Brushes.DarkOrange;
        _cachedWhiteBrush ??= Application.Current?.TryFindResource("BrushBgSurface") as Brush ?? Brushes.White;
        _cachedMutedLightBrush ??= Application.Current?.TryFindResource("BrushTextOnObsidianMuted") as Brush ?? Brushes.LightGray;
    }

    private void RenderLevels(double[] levels, bool isActive)
    {
        if (_bars.Count != BarCount) RebuildBars();
        EnsureThemeBrushes();

        Brush amber = _cachedAmberBrush!;
        Brush amberPrimary = _cachedAmberPrimaryBrush!;
        Brush whiteBrush = _cachedWhiteBrush!;
        Brush mutedLight = _cachedMutedLightBrush!;
        Brush mutedEdge = MutedEdgeFallbackBrush;

        bool smoothStep = isActive && _wasActiveRendered && _smoothedHeights.Length == _bars.Count;

        for (int i = 0; i < _bars.Count; i++)
        {
            bool isAmber = i == HighlightIndex;
            double targetHeight;
            if (!isActive)
            {
                double dot = i < RestingDotHeights.Length ? RestingDotHeights[i] : RestingHeight;
                targetHeight = Math.Min(MaxBarHeight, Math.Max(4.0, dot * (BarWidth / 5.0)));
                _smoothedHeights[i] = targetHeight;
            }
            else
            {
                int sampleIdx = Math.Max(0, levels.Length - BarCount + i);
                double raw = sampleIdx < levels.Length ? levels[sampleIdx] : 0.12;
                double weight = EnvelopeWeights[i % EnvelopeWeights.Length];
                double scaled = RestingHeight + (raw * weight * (MaxBarHeight - RestingHeight));
                double clamped = Math.Min(MaxBarHeight, Math.Max(RestingHeight, scaled));
                targetHeight = smoothStep
                    ? _smoothedHeights[i] + ((clamped - _smoothedHeights[i]) * SmoothingAlpha)
                    : clamped;
                _smoothedHeights[i] = targetHeight;
            }

            if (double.IsNaN(_bars[i].Height) || Math.Abs(_bars[i].Height - targetHeight) > 0.15)
            {
                _bars[i].Height = targetHeight;
            }

            Brush targetBg;
            DropShadowEffect? targetEffect = null;

            if (isAmber)
            {
                targetBg = isActive ? amber : amberPrimary;
                targetEffect = isActive ? ActiveAmberGlowEffect : null;
            }
            else if (!isActive)
            {
                int edgeDist = Math.Abs(i - (BarCount / 2));
                targetBg = edgeDist <= 1 ? mutedLight : mutedEdge;
            }
            else
            {
                targetBg = whiteBrush;
            }

            if (!ReferenceEquals(_bars[i].Background, targetBg))
            {
                _bars[i].Background = targetBg;
            }
            if (!ReferenceEquals(_bars[i].Effect, targetEffect))
            {
                _bars[i].Effect = targetEffect;
            }
        }

        _wasActiveRendered = isActive;
    }

    private static Brush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static DropShadowEffect CreateFrozenAmberGlow()
    {
        var glow = new DropShadowEffect
        {
            Color = Color.FromRgb(245, 158, 11),
            BlurRadius = 8,
            ShadowDepth = 0,
            Opacity = 0.5
        };
        glow.Freeze();
        return glow;
    }
}
