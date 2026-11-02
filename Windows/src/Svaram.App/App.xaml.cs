// Windows/src/Svaram.App/App.xaml.cs
// Application lifecycle, single-instance coordination, and tray icon.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.Windows;
using Svaram.App.Hub;
using Svaram.App.Tray;
using Svaram.Platform.App;

namespace Svaram.App;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private TrayIcon? _trayIcon;
    private HubWindow? _hubWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstance();
        if (!_singleInstance.TryAcquire(e.Args))
        {
            Shutdown();
            return;
        }

        _singleInstance.ArgumentsReceived += _ =>
        {
            Dispatcher.Invoke(ShowHub);
        };

        _trayIcon = new TrayIcon();
        _trayIcon.OpenHubRequested += ShowHub;
        _trayIcon.QuitRequested += OnQuit;

        bool showHubOnStart = false;
        foreach (var arg in e.Args)
        {
            if (arg.Equals("--open-hub", StringComparison.OrdinalIgnoreCase))
            {
                showHubOnStart = true;
            }
        }

        if (showHubOnStart)
        {
            ShowHub();
        }
    }

    public void ShowHub()
    {
        if (_hubWindow == null || !_hubWindow.IsLoaded)
        {
            _hubWindow = new HubWindow();
            _hubWindow.Closed += (_, _) => _hubWindow = null;
        }

        if (_hubWindow.WindowState == WindowState.Minimized)
        {
            _hubWindow.WindowState = WindowState.Normal;
        }

        _hubWindow.Show();
        _hubWindow.Activate();
    }

    private void OnQuit()
    {
        _trayIcon?.Dispose();
        _singleInstance?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
