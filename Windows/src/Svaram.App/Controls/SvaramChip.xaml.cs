// Windows/src/Svaram.App/Controls/SvaramChip.xaml.cs
using System.Windows;
using System.Windows.Controls;

namespace Svaram.App.Controls;

public partial class SvaramChip : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SvaramChip), new PropertyMetadata(string.Empty));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public SvaramChip()
    {
        InitializeComponent();
    }
}
