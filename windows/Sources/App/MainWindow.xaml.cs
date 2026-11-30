using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace Svaram.App;

/// <summary>Blank host window for the initial Windows application scaffold.</summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Initializes the window title and default dimensions.</summary>
    public MainWindow()
    {
        InitializeComponent();
        Title = "Svaram";
        AppWindow.Resize(new SizeInt32(1100, 720));
    }
}
