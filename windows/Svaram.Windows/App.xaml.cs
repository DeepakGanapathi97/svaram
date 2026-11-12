using System;
using System.IO;
using System.Threading;
using System.Windows;
using Svaram.Windows.Services;
using Svaram.Windows.Views;

namespace Svaram.Windows;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceEventName = "SvaramSingleInstanceEvent_Deepak";
    private static EventWaitHandle? _singleInstanceWaitHandle;

    private HubMainWindow? _hubWindow;
    private StatusPillOverlayWindow? _pillWindow;
    private Win32TrayIconService? _trayIconService;

    protected override void OnStartup(StartupEventArgs e)
    {
        string logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Svaram", "app.log");
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        File.AppendAllText(logPath, $"[{DateTime.Now}] Svaram starting up...\n");

        bool createdNew;
        _singleInstanceWaitHandle = new EventWaitHandle(false, EventResetMode.AutoReset, SingleInstanceEventName, out createdNew);
        if (!createdNew)
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] Secondary instance detected. Signaling main instance...\n");
            _singleInstanceWaitHandle.Set();
            Shutdown();
            return;
        }

        new Thread(() =>
        {
            while (_singleInstanceWaitHandle.WaitOne())
            {
                Dispatcher.Invoke(ShowHubWindow);
            }
        }) { IsBackground = true }.Start();

        AppDomain.CurrentDomain.UnhandledException += (s, ev) =>
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] [CRITICAL] Unhandled: {ev.ExceptionObject}\n");
        };
        DispatcherUnhandledException += (s, ev) =>
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] [CRITICAL] Dispatcher: {ev.Exception}\n");
        };
        AppDomain.CurrentDomain.ProcessExit += (s, ev) =>
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] ProcessExit event triggered!\n");
        };

        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        try
        {
            _hubWindow = new HubMainWindow(AppState.Shared);
            MainWindow = _hubWindow;
            _hubWindow.Closing += (s, ev) =>
            {
                ev.Cancel = true;
                _hubWindow.Hide();
                File.AppendAllText(logPath, $"[{DateTime.Now}] HubMainWindow hidden to background.\n");
            };

            File.AppendAllText(logPath, $"[{DateTime.Now}] HubMainWindow created.\n");
            ShowHubWindow();
            File.AppendAllText(logPath, $"[{DateTime.Now}] HubMainWindow shown and focused.\n");

            _pillWindow = new StatusPillOverlayWindow(AppState.Shared);
            _pillWindow.Closing += (s, ev) =>
            {
                ev.Cancel = true;
                _pillWindow.Hide();
            };
            File.AppendAllText(logPath, $"[{DateTime.Now}] StatusPillOverlayWindow created.\n");
            _pillWindow.Hide();

            AppState.Shared.OnOpenHubRequested += () => Dispatcher.Invoke(ShowHubWindow);

            AppState.Shared.HotkeyService.Start();
            File.AppendAllText(logPath, $"[{DateTime.Now}] HotkeyService started successfully.\n");

            try
            {
                _trayIconService = new Win32TrayIconService();
                _trayIconService.OnOpenRequested += () => Dispatcher.Invoke(ShowHubWindow);
                _trayIconService.OnExitRequested += () => Dispatcher.Invoke(Shutdown);
                File.AppendAllText(logPath, $"[{DateTime.Now}] Win32 tray icon initialized.\n");
            }
            catch (Exception ex)
            {
                File.AppendAllText(logPath, $"[{DateTime.Now}] [WARNING] Tray icon initialization failed: {ex.Message}\n");
            }
        }
        catch (Exception ex)
        {
            File.AppendAllText(logPath, $"[{DateTime.Now}] [ERROR] Startup exception: {ex}\n");
        }
    }

    private void ShowHubWindow()
    {
        if (_hubWindow == null) return;
        _hubWindow.Show();
        if (_hubWindow.WindowState == WindowState.Minimized)
        {
            _hubWindow.WindowState = WindowState.Normal;
        }
        _hubWindow.Activate();
        _hubWindow.Focus();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        string logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Svaram", "app.log");
        File.AppendAllText(logPath, $"[{DateTime.Now}] OnExit called: code={e.ApplicationExitCode}\n");
        _trayIconService?.Dispose();
        _singleInstanceWaitHandle?.Dispose();
        AppState.Shared.HotkeyService.Dispose();
        AppState.Shared.AudioService.Dispose();
        base.OnExit(e);
    }
}
