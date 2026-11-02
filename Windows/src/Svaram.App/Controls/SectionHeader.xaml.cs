// Windows/src/Svaram.App/Controls/SectionHeader.xaml.cs
using System.Windows;
using System.Windows.Controls;

namespace Svaram.App.Controls;

public partial class SectionHeader : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SectionHeader), new PropertyMetadata(string.Empty));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public SectionHeader()
    {
        InitializeComponent();
    }
}
