using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Svaram.Design;

namespace Svaram.Components;

/// <summary>Renders a crisp 24x24 Lucide vector icon from <c>SvaramIcons.xaml</c> using round caps and joins.</summary>
public sealed class SvaramIcon : UserControl
{
    private readonly Microsoft.UI.Xaml.Shapes.Path _path;
    private readonly Viewbox _viewbox;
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
        _iconSize = size;
        _strokeWidth = strokeWidth;
        _brushKey = brushKey;
        _explicitBrush = explicitBrush;

        _path = new Microsoft.UI.Xaml.Shapes.Path
        {
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
        };

        Canvas canvas = new()
        {
            Width = 24,
            Height = 24,
        };
        canvas.Children.Add(_path);

        _viewbox = new Viewbox
        {
            Width = _iconSize,
            Height = _iconSize,
            Stretch = Stretch.Uniform,
            Child = canvas,
        };

        Width = _iconSize;
        Height = _iconSize;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Content = _viewbox;

        ActualThemeChanged += (_, _) => UpdateBrush();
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
            _iconSize = clamped;
            _viewbox.Width = clamped;
            _viewbox.Height = clamped;
            Width = clamped;
            Height = clamped;
            UpdateStroke();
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

    private void UpdateGeometry()
    {
        string? pathData = SvaramDesignResources.ResolveIconPathData(_iconName);
        _path.Data = string.IsNullOrWhiteSpace(pathData)
            ? null
            : PathDataParser.Parse(pathData);
    }

    private void UpdateStroke()
    {
        // Preserve visual stroke width in screen DIPs inside the 24x24 Viewbox.
        double scale = _iconSize > 0 ? 24.0 / _iconSize : 1.0;
        _path.StrokeThickness = _strokeWidth * scale;
    }

    private void UpdateBrush()
    {
        if (_explicitBrush is not null)
        {
            _path.Stroke = _explicitBrush;
            return;
        }

        string key = string.IsNullOrWhiteSpace(_brushKey) ? "SvTextPrimaryBrush" : _brushKey;
        _path.Stroke = SvaramDesignResources.ResolveBrush(this, key);
    }
}
