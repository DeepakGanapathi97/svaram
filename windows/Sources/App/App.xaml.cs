using Microsoft.UI.Xaml;

namespace Svaram.App;

/// <summary>WinUI application entry point for Svaram on Windows.</summary>
public sealed partial class App : Application
{
    private Window? _window;

    /// <summary>Initializes the WinUI application instance.</summary>
    public App()
    {
        InitializeComponent();
    }

    /// <summary>Creates and activates the main application window on launch.</summary>
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Closed += (_, _) =>
        {
            _window = null;
            Exit();
        };
        _window.Activate();
    }
}
