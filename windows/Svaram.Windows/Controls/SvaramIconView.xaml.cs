using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Svaram.Windows.Controls;

public partial class SvaramIconView : UserControl
{
    public static readonly DependencyProperty IconKeyProperty =
        DependencyProperty.Register(nameof(IconKey), typeof(string), typeof(SvaramIconView),
            new PropertyMetadata("IconWaveform", OnIconKeyChanged));

    public static readonly DependencyProperty IconSizeProperty =
        DependencyProperty.Register(nameof(IconSize), typeof(double), typeof(SvaramIconView),
            new PropertyMetadata(15.0));

    public static readonly DependencyProperty LineThicknessProperty =
        DependencyProperty.Register(nameof(LineThickness), typeof(double), typeof(SvaramIconView),
            new PropertyMetadata(1.85));

    public static readonly DependencyProperty IconBrushProperty =
        DependencyProperty.Register(nameof(IconBrush), typeof(Brush), typeof(SvaramIconView),
            new PropertyMetadata(Brushes.Black));

    public static readonly DependencyProperty IconGeometryProperty =
        DependencyProperty.Register(nameof(IconGeometry), typeof(Geometry), typeof(SvaramIconView),
            new PropertyMetadata(Geometry.Empty));

    public string IconKey
    {
        get => (string)GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public double LineThickness
    {
        get => (double)GetValue(LineThicknessProperty);
        set => SetValue(LineThicknessProperty, value);
    }

    public Brush IconBrush
    {
        get => (Brush)GetValue(IconBrushProperty);
        set => SetValue(IconBrushProperty, value);
    }

    public Geometry IconGeometry
    {
        get => (Geometry)GetValue(IconGeometryProperty);
        set => SetValue(IconGeometryProperty, value);
    }

    public SvaramIconView()
    {
        InitializeComponent();
        Loaded += (_, _) => ResolveGeometry(IconKey);
    }

    private static void OnIconKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SvaramIconView view && e.NewValue is string key)
        {
            view.ResolveGeometry(key);
        }
    }

    private void ResolveGeometry(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        object? res = TryFindResource(key) ?? Application.Current?.TryFindResource(key);
        if (res is Geometry g)
        {
            IconGeometry = g;
        }
    }
}
