// Windows/src/Svaram.App/App.xaml.cs
// Application lifecycle, single-instance coordination, local storage, and tray icon.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.Threading;
using System.Windows;
using Svaram.App.Hub;
using Svaram.App.Tray;
using Svaram.Core.Storage;
using Svaram.Platform.App;
using Svaram.Platform.Storage;

namespace Svaram.App;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private TrayIcon? _trayIcon;
    private HubWindow? _hubWindow;
    private SettingsStore? _settingsStore;
    private HistoryStore? _historyStore;
    private UsageStore? _usageStore;
    private Timer? _purgeTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        StoragePaths.InitializeFromArgs(e.Args);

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

        // Initialize local storage and perform initial retention purge
        _settingsStore = new SettingsStore();
        _historyStore = new HistoryStore(new ProtectedFile());
        _usageStore = new UsageStore();
        _historyStore.PurgeExpired(_settingsStore.Current.RetentionOption);

        // Schedule hourly retention purge
        _purgeTimer = new Timer(
            _ => RunRetentionPurge(),
            null,
            TimeSpan.FromHours(1),
            TimeSpan.FromHours(1));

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

    private void RunRetentionPurge()
    {
        try
        {
            if (_historyStore != null && _settingsStore != null)
            {
                _historyStore.PurgeExpired(_settingsStore.Current.RetentionOption);
            }
        }
        catch
        {
            // Ignore background purge errors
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
        _purgeTimer?.Dispose();
        _trayIcon?.Dispose();
        _singleInstance?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _purgeTimer?.Dispose();
        _trayIcon?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
