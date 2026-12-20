using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Design;
using Windows.Foundation;

namespace Svaram.Components;

/// <summary>
/// Renders a crisp Lucide vector icon from <c>SvaramIcons.xaml</c> scaled directly to target DIPs
/// with round caps and joins and exact Direct2D circle geometry for point dots.
/// </summary>
public sealed class SvaramIcon : UserControl
{
    private readonly Microsoft.UI.Xaml.Shapes.Path _path;
    private readonly Grid _surface;
    private readonly List<Ellipse> _dotShapes = [];
    private IReadOnlyList<Point> _dotCenters = [];
    private string _iconName = "waveform";
    private string? _brushKey = "SvTextPrimaryBrush";
    private Brush? _explicitBrush;
    private double _iconSize = SvaramDesignResources.IconDefault;
    private double _strokeWidth = SvaramDesignResources.IconStroke;

    /// <summary>Initializes a new <see cref="SvaramIcon"/> with optional name, size, stroke width, and token brush key.</summary>
    public SvaramIcon(
        string iconName = "waveform",
        double size = SvaramDesignResources.IconDefault,
        double strokeWidth = SvaramDesignResources.IconStroke,
        string? brushKey = "SvTextPrimaryBrush",
        Brush? explicitBrush = null)
    {
        _iconName = iconName;
        _iconSize = Math.Max(8, size);
        _strokeWidth = Math.Max(0.75, strokeWidth);
        _brushKey = brushKey;
        _explicitBrush = explicitBrush;

        UseLayoutRounding = false;

        _path = new Microsoft.UI.Xaml.Shapes.Path
        {
            Width = _iconSize,
            Height = _iconSize,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            UseLayoutRounding = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };

        _surface = new Grid
        {
            Width = _iconSize,
            Height = _iconSize,
            UseLayoutRounding = false,
        };
        _surface.Children.Add(_path);

        Width = _iconSize;
        Height = _iconSize;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Content = _surface;

        SvaramUiControls.RegisterThemeUpdater(this, UpdateBrush);
        UpdateGeometry();
        UpdateStroke();
        UpdateBrush();
    }

    /// <summary>Gets or sets the Svaram icon key (for example <c>"mic"</c> or <c>"chevron.down"</c>).</summary>
    public string IconName
    {
        get => _iconName;
        set
        {
            string normalized = value ?? string.Empty;
            if (!string.Equals(_iconName, normalized, StringComparison.Ordinal))
            {
                _iconName = normalized;
                UpdateGeometry();
                UpdateStroke();
                UpdateBrush();
            }
        }
    }

    /// <summary>Gets or sets the rendered icon frame size in DIPs.</summary>
    public double IconSize
    {
        get => _iconSize;
        set
        {
            double clamped = Math.Max(8, value);
            if (Math.Abs(_iconSize - clamped) < 0.01)
            {
                return;
            }

            _iconSize = clamped;
            _path.Width = clamped;
            _path.Height = clamped;
            _surface.Width = clamped;
            _surface.Height = clamped;
            Width = clamped;
            Height = clamped;
            UpdateGeometry();
            UpdateStroke();
            UpdateBrush();
        }
    }

    /// <summary>Gets or sets the design-space stroke thickness (defaults to 1.5 pt).</summary>
    public double StrokeWidth
    {
        get => _strokeWidth;
        set
        {
            _strokeWidth = Math.Max(0.75, value);
            UpdateStroke();
        }
    }

    /// <summary>Gets or sets a theme-resolved token brush key such as <c>"SvTextPrimaryBrush"</c>.</summary>
    public string? BrushKey
    {
        get => _brushKey;
        set
        {
            _brushKey = value;
            _explicitBrush = null;
            UpdateBrush();
        }
    }

    /// <summary>Gets or sets a fixed brush overriding <see cref="BrushKey"/>.</summary>
    public Brush? ExplicitBrush
    {
        get => _explicitBrush;
        set
        {
            _explicitBrush = value;
            UpdateBrush();
        }
    }

    private double EffectiveStrokeWidth =>
        _iconSize <= 18
            ? Math.Round(_strokeWidth * 1.08, 2)
            : _strokeWidth;

    private void UpdateGeometry()
    {
        foreach (Ellipse dot in _dotShapes)
        {
            _surface.Children.Remove(dot);
        }

        _dotShapes.Clear();
        _dotCenters = [];

        string? pathData = SvaramDesignResources.ResolveIconPathData(_iconName);
        if (string.IsNullOrWhiteSpace(pathData))
        {
            _path.Data = null;
            return;
        }

        _path.Data = PathDataParser.ParseScaled(pathData, _iconSize, out IReadOnlyList<Point> dots);
        _dotCenters = dots;

        for (int i = 0; i < dots.Count; i++)
        {
            Ellipse dot = new()
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                UseLayoutRounding = false,
            };
            _dotShapes.Add(dot);
            _surface.Children.Add(dot);
        }
    }

    private void UpdateStroke()
    {
        double stroke = EffectiveStrokeWidth;
        _path.StrokeThickness = stroke;

        double diameter = Math.Max(1.6, stroke * 1.15);
        double radius = diameter * 0.5;
        int count = Math.Min(_dotShapes.Count, _dotCenters.Count);
        for (int i = 0; i < count; i++)
        {
            Point center = _dotCenters[i];
            Ellipse dot = _dotShapes[i];
            dot.Width = diameter;
            dot.Height = diameter;
            dot.Margin = new Thickness(center.X - radius, center.Y - radius, 0, 0);
        }
    }

    private void UpdateBrush()
    {
        Brush resolved = _explicitBrush ?? SvaramDesignResources.ResolveBrush(
            this,
            string.IsNullOrWhiteSpace(_brushKey) ? "SvTextPrimaryBrush" : _brushKey);

        _path.Stroke = resolved;
        foreach (Ellipse dot in _dotShapes)
        {
            dot.Fill = resolved;
        }
    }
}
