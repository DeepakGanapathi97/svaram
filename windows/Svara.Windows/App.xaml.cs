using System.Threading;
using System.Windows;
using Svara.Windows.Services;
using Svara.Windows.Views;

namespace Svara.Windows;

public partial class App : System.Windows.Application
{
    private const string SingleInstanceEventName = "SvaraSingleInstanceEvent_Deepak";
    private static EventWaitHandle? _singleInstanceWaitHandle;

    private HubMainWindow? _hubWindow;
    private StatusPillOverlayWindow? _pillWindow;
    private Win32TrayIconService? _trayIconService;

    protected override void OnStartup(StartupEventArgs e)
    {
        string logPath = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Svara", "app.log");
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(logPath)!);
        System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] App starting up...\n");

        bool createdNew;
        _singleInstanceWaitHandle = new EventWaitHandle(false, EventResetMode.AutoReset, SingleInstanceEventName, out createdNew);
        if (!createdNew)
        {
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] Secondary instance detected. Signaling main instance...\n");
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
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] [CRITICAL] Unhandled: {ev.ExceptionObject}\n");
        };
        DispatcherUnhandledException += (s, ev) =>
        {
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] [CRITICAL] Dispatcher: {ev.Exception}\n");
        };
        AppDomain.CurrentDomain.ProcessExit += (s, ev) =>
        {
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] ProcessExit event triggered!\n");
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
                System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] HubMainWindow hidden to background.\n");
            };

            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] HubMainWindow created.\n");
            ShowHubWindow();
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] HubMainWindow shown and focused.\n");

            _pillWindow = new StatusPillOverlayWindow(AppState.Shared);
            _pillWindow.Closing += (s, ev) =>
            {
                ev.Cancel = true;
                _pillWindow.Hide();
            };
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] StatusPillOverlayWindow created.\n");
            _pillWindow.Hide();

            AppState.Shared.OnOpenHubRequested += () => Dispatcher.Invoke(ShowHubWindow);

            AppState.Shared.HotkeyService.Start();
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] HotkeyService started successfully.\n");

            try
            {
                _trayIconService = new Win32TrayIconService();
                _trayIconService.OnOpenRequested += () => Dispatcher.Invoke(ShowHubWindow);
                _trayIconService.OnExitRequested += () => Dispatcher.Invoke(Shutdown);
                System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] Win32 tray icon initialized.\n");
            }
            catch (Exception ex)
            {
                System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] [WARNING] Tray icon initialization failed: {ex.Message}\n");
            }
        }
        catch (Exception ex)
        {
            System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] [ERROR] Startup exception: {ex}\n");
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
        string logPath = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "Svara", "app.log");
        System.IO.File.AppendAllText(logPath, $"[{System.DateTime.Now}] OnExit called: code={e.ApplicationExitCode}\n");
        _trayIconService?.Dispose();
        _singleInstanceWaitHandle?.Dispose();
        AppState.Shared.HotkeyService.Dispose();
        AppState.Shared.AudioService.Dispose();
        base.OnExit(e);
    }
}
