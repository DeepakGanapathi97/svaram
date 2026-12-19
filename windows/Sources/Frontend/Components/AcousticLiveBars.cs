using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Design;

namespace Svaram.Components;

/// <summary>
/// Audio-reactive multi-bar acoustic level indicator with an amber signature bar. Bars are drawn at full
/// height and scaled vertically, so level changes ease over <see cref="SvaramMotion.Fast"/> on the
/// compositor like the macOS meter instead of jumping between samples.
/// </summary>
public sealed class AcousticLiveBars : UserControl
{
    private readonly Rectangle[] _bars;
    private readonly int _barCount;
    private readonly double _barWidth;
    private readonly double _maxHeight;
    private readonly double _restingHeight;
    private readonly int _highlightIndex;
    private readonly bool _onSurface;

    private IReadOnlyList<double> _levels = [];
    private bool _isActive;

    /// <summary>Initializes an acoustic meter widget matching the macOS <c>AcousticLiveBarsView</c> proportions.</summary>
    public AcousticLiveBars(
        int barCount = 6,
        double barWidth = 3,
        double barSpacing = 3,
        double maxHeight = 16,
        double restingHeight = 4,
        int highlightIndex = 4,
        bool onSurface = false)
    {
        _barCount = Math.Max(3, barCount);
        _barWidth = Math.Max(1.5, barWidth);
        _maxHeight = Math.Max(6, maxHeight);
        _restingHeight = Math.Max(2, restingHeight);
        _highlightIndex = Math.Clamp(highlightIndex, 0, _barCount - 1);
        _onSurface = onSurface;

        StackPanel panel = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = barSpacing,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Height = _maxHeight,
        };

        _bars = new Rectangle[_barCount];
        for (int i = 0; i < _barCount; i++)
        {
            Rectangle rect = new()
            {
                Width = _barWidth,
                Height = _maxHeight,
                RadiusX = _barWidth / 2.0,
                RadiusY = _barWidth / 2.0,
                VerticalAlignment = VerticalAlignment.Center,
                CenterPoint = new Vector3((float)(_barWidth / 2.0), (float)(_maxHeight / 2.0), 0f),
                Scale = new Vector3(1f, (float)(_restingHeight / _maxHeight), 1f),
            };
            SvaramMotion.AnimateScale(rect);
            _bars[i] = rect;
            panel.Children.Add(rect);
        }

        Height = _maxHeight;
        Content = panel;
        SvaramUiControls.RegisterThemeUpdater(this, UpdateBars);
        UpdateBars();
    }

    /// <summary>Updates the active capture state and meter bar amplitudes.</summary>
    public void Update(IReadOnlyList<double>? levels, bool isActive)
    {
        _levels = levels ?? [];
        _isActive = isActive;
        UpdateBars();
    }

    private void UpdateBars()
    {
        Brush amberBrush = SvaramDesignResources.ResolveBrush(
            this,
            _onSurface ? "SvAccentBaseBrush" : "SvHudLiveBrush");
        Brush brightAmberBrush = SvaramDesignResources.ResolveBrush(
            this,
            _onSurface ? "SvAccentStrongBrush" : "SvHudLiveBrightBrush");
        Brush restingBrush = SvaramDesignResources.ResolveBrush(
            this,
            _onSurface ? "SvBorderStrongBrush" : "SvHudTextBrush",
            opacity: _onSurface ? 1.0 : 0.30);
        Brush activeBarBrush = SvaramDesignResources.ResolveBrush(
            this,
            _onSurface ? "SvTextPrimaryBrush" : "SvHudTextBrush");

        for (int i = 0; i < _barCount; i++)
        {
            double normalized = _isActive ? SampleLevel(i) : 0.0;
            double targetHeight = _isActive
                ? Math.Clamp(_restingHeight + normalized * (_maxHeight - _restingHeight), _restingHeight, _maxHeight)
                : (_iStaticRestingRatio(i) * _restingHeight);

            _bars[i].Scale = new Vector3(1f, (float)(targetHeight / _maxHeight), 1f);

            if (i == _highlightIndex)
            {
                _bars[i].Fill = _isActive ? brightAmberBrush : amberBrush;
            }
            else
            {
                _bars[i].Fill = _isActive ? activeBarBrush : restingBrush;
            }
        }
    }

    private double _iStaticRestingRatio(int index)
    {
        if (!_onSurface || _barCount != 8)
        {
            return 1.0;
        }

        // Subtle resting wave cadence on Studio toolbar.
        return index switch
        {
            2 or 5 => 1.35,
            3 => 1.7,
            4 => 2.1,
            _ => 1.0,
        };
    }

    private double SampleLevel(int barIndex)
    {
        if (_levels.Count == 0)
        {
            return 0.15;
        }

        int mapped = Math.Clamp((int)Math.Floor((barIndex / (double)_barCount) * _levels.Count), 0, _levels.Count - 1);
        double value = _levels[mapped];
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }
}
