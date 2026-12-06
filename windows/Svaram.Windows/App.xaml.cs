using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Win32.Audio;
using Svaram.Win32.Automation;
using Svaram.Win32.Hotkeys;
using Svaram.Win32.Shell;
using Svaram.Win32.Storage;
using Svaram.Windows.Views;

namespace Svaram.Windows;

public partial class App : Application
{
    private const string SingleInstanceMutexName = "SvaramWindowsMutex_Deepak";
    private const string SingleInstancePipeName = "SvaramWindowsIpc_Deepak";
    private const int UoiName = 2;

    private Mutex? _instanceMutex;
    private CancellationTokenSource? _ipcCts;
    private string _desktopKey = "unknown";
    private AppState? _appState;
    private HubMainWindow? _hubWindow;
    private StatusPillOverlayWindow? _pillWindow;
    private Win32TrayIconService? _trayIconService;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppDomain.CurrentDomain.UnhandledException += (_, ev) =>
            AppLogger.Error("AppDomain", ev.ExceptionObject.ToString() ?? "Unknown fatal exception");
        DispatcherUnhandledException += (_, ev) =>
        {
            AppLogger.Error("Dispatcher", ev.Exception.Message);
            ev.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, ev) =>
        {
            AppLogger.Warn("TaskScheduler", ev.Exception.Message);
            ev.SetObserved();
        };

        if (e.Args.Contains("--validate-ui", StringComparer.OrdinalIgnoreCase))
        {
            int code = RunUiValidationSnapshots();
            Shutdown(code);
            return;
        }

        _desktopKey = GetCurrentDesktopKey();
        bool isMinimizedArg = e.Args.Contains("--minimized", StringComparer.OrdinalIgnoreCase);
        AppLogger.Info("Startup", $"Launching Svaram PID={Environment.ProcessId} Desktop='{_desktopKey}' Args=[{string.Join(", ", e.Args)}]");

        if (!AcquireSingleInstanceOrSignalExisting(_desktopKey, isMinimizedArg))
        {
            Shutdown(0);
            return;
        }

        _ipcCts = new CancellationTokenSource();
        StartIpcServerLoop(_desktopKey, _ipcCts.Token);

        try
        {
            SynchronizationContext? uiSync = SynchronizationContext.Current ?? new DispatcherSynchronizationContext(Dispatcher);
            _appState = new AppState(
                new JsonSettingsStore(),
                new DpapiSecureKeyStore(),
                new JsonHistoryStore(),
                new JsonUsageStore(),
                new WasapiOpusAudioService(monitorDevices: true),
                new LowLevelKeyboardHookService(uiSync),
                new UiAutomationPasteBridge(),
                new GeminiService(),
                launchAtLoginSetter: StartupRegistryManager.SetEnabled,
                uiContext: uiSync,
                enableSystemMonitors: true,
                launchAtLoginGetter: StartupRegistryManager.IsEnabled);

            _appState.DiagnosticLogged += msg => AppLogger.Warn("AppState", msg);
            _appState.OpenHubRequested += () => Dispatcher.InvokeAsync(ShowHubWindow);

            _hubWindow = new HubMainWindow(_appState);
            MainWindow = _hubWindow;
            _hubWindow.Activated += (_, _) =>
            {
                _hubWindow.RefreshDiagnosticsOnActivation();
                if (_appState != null && !_appState.HotkeyService.IsHookActive)
                {
                    AppLogger.Warn("Hotkey", "Low-level hook inactive on window activation; restarting.");
                    _appState.HotkeyService.RestartHook();
                }
            };
            _pillWindow = new StatusPillOverlayWindow(_appState);

            _trayIconService = new Win32TrayIconService(_appState);
            _trayIconService.OpenRequested += () => Dispatcher.InvokeAsync(ShowHubWindow);
            _trayIconService.ExitRequested += () => Dispatcher.InvokeAsync(ExitApplication);

            _appState.HotkeyService.Start();
            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            if (!isMinimizedArg)
            {
                ShowHubWindow();
            }
            else
            {
                AppLogger.Info("Startup", "Started minimized in tray (--minimized).");
            }

            AppLogger.Info("Startup", $"Svaram initialized cleanly on Desktop='{_desktopKey}'.");
        }
        catch (Exception ex)
        {
            AppLogger.Error("Startup", $"Startup exception: {ex}");
            MessageBox.Show($"Svaram failed to initialize: {ex.Message}", "Svaram", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private bool AcquireSingleInstanceOrSignalExisting(string desktopKey, bool isMinimized)
    {
        var mutex = new Mutex(false, SingleInstanceMutexName);
        if (TryWaitMutex(mutex, 0))
        {
            _instanceMutex = mutex;
            return true;
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            IpcProbeResult probe = QueryExistingInstance(desktopKey, isMinimized);
            if (probe.Kind == IpcProbeKind.SignaledSameDesktop)
            {
                AppLogger.Info("SingleInstance", $"Signaled running PID={probe.Pid} on matching Desktop='{probe.Desktop}'. Exiting secondary process.");
                mutex.Dispose();
                return false;
            }

            if (probe.Kind == IpcProbeKind.TakeOverRequested)
            {
                AppLogger.Warn("SingleInstance", $"Existing PID={probe.Pid} ran on mismatching Desktop='{probe.Desktop}' (current='{desktopKey}'). Attempting graceful takeover.");
                if (TryWaitMutex(mutex, 1400))
                {
                    _instanceMutex = mutex;
                    return true;
                }

                try
                {
                    if (probe.Pid > 0 && probe.Pid != Environment.ProcessId)
                    {
                        using Process p = Process.GetProcessById(probe.Pid);
                        if (string.Equals(p.ProcessName, "Svaram", StringComparison.OrdinalIgnoreCase))
                        {
                            p.Kill();
                            p.WaitForExit(1000);
                        }
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("SingleInstance", $"Orphan process termination note: {ex.Message}");
                }

                if (TryWaitMutex(mutex, 800))
                {
                    _instanceMutex = mutex;
                    return true;
                }
            }

            Thread.Sleep(250);
            if (TryWaitMutex(mutex, 0))
            {
                _instanceMutex = mutex;
                return true;
            }
        }

        AppLogger.Warn("SingleInstance", "Existing instance mutex held without responsive IPC server; proceeding carefully without tray takeover conflict.");
        mutex.Dispose();
        return false;
    }

    private static bool TryWaitMutex(Mutex mutex, int timeoutMs)
    {
        try
        {
            return mutex.WaitOne(timeoutMs, false);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    private enum IpcProbeKind { NoServer, SignaledSameDesktop, TakeOverRequested }
    private readonly record struct IpcProbeResult(IpcProbeKind Kind, int Pid, string Desktop);

    private static IpcProbeResult QueryExistingInstance(string currentDesktop, bool isMinimized)
    {
        try
        {
            using var cts = new CancellationTokenSource(900);
            return Task.Run(async () =>
            {
                using var client = new NamedPipeClientStream(".", SingleInstancePipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                await client.ConnectAsync(550, cts.Token).ConfigureAwait(false);

                await WritePipeLineAsync(client, "HELLO", cts.Token).ConfigureAwait(false);
                string? info = await ReadPipeLineAsync(client, cts.Token).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(info) || !info.StartsWith("INFO:", StringComparison.Ordinal))
                {
                    return new IpcProbeResult(IpcProbeKind.NoServer, 0, "");
                }

                string[] parts = info.Split(':', 3);
                int otherPid = parts.Length > 1 && int.TryParse(parts[1], out int parsedPid) ? parsedPid : 0;
                string otherDesktop = parts.Length > 2 ? parts[2] : "";

                if (string.Equals(otherDesktop, currentDesktop, StringComparison.OrdinalIgnoreCase))
                {
                    if (otherPid > 0) AllowSetForegroundWindow(otherPid);
                    await WritePipeLineAsync(client, isMinimized ? "NOOP" : "SHOW", cts.Token).ConfigureAwait(false);
                    _ = await ReadPipeLineAsync(client, cts.Token).ConfigureAwait(false);
                    return new IpcProbeResult(IpcProbeKind.SignaledSameDesktop, otherPid, otherDesktop);
                }

                await WritePipeLineAsync(client, "QUIT", cts.Token).ConfigureAwait(false);
                _ = await ReadPipeLineAsync(client, cts.Token).ConfigureAwait(false);
                return new IpcProbeResult(IpcProbeKind.TakeOverRequested, otherPid, otherDesktop);
            }, cts.Token).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            AppLogger.Warn("IPC", $"Client probe note: {ex.Message}");
            return new IpcProbeResult(IpcProbeKind.NoServer, 0, "");
        }
    }

    private void StartIpcServerLoop(string desktopKey, CancellationToken ct)
    {
        Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(
                        SingleInstancePipeName,
                        PipeDirection.InOut,
                        4,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                    using var connCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    connCts.CancelAfter(1200);

                    string? hello = await ReadPipeLineAsync(server, connCts.Token).ConfigureAwait(false);
                    if (hello == "HELLO")
                    {
                        await WritePipeLineAsync(server, $"INFO:{Environment.ProcessId}:{desktopKey}", connCts.Token).ConfigureAwait(false);
                        string? cmd = await ReadPipeLineAsync(server, connCts.Token).ConfigureAwait(false);
                        await WritePipeLineAsync(server, "OK", connCts.Token).ConfigureAwait(false);
                        AppLogger.Info("IPC", $"Handled peer command '{cmd}' on Desktop='{desktopKey}'.");

                        if (cmd == "SHOW")
                        {
                            _ = Dispatcher.InvokeAsync(ShowHubWindow);
                        }
                        else if (cmd == "QUIT")
                        {
                            _ = Dispatcher.InvokeAsync(ExitApplication);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    AppLogger.Warn("IPC", $"NamedPipe loop note: {ex.Message}");
                    try { await Task.Delay(150, ct).ConfigureAwait(false); } catch { break; }
                }
            }
        }, ct);
    }

    private static async Task WritePipeLineAsync(Stream pipe, string text, CancellationToken ct)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text + "\n");
        await pipe.WriteAsync(bytes, ct).ConfigureAwait(false);
        await pipe.FlushAsync(ct).ConfigureAwait(false);
    }

    private static async Task<string?> ReadPipeLineAsync(Stream pipe, CancellationToken ct)
    {
        var oneByte = new byte[1];
        var buf = new System.Collections.Generic.List<byte>(128);
        while (buf.Count < 4096)
        {
            int n = await pipe.ReadAsync(oneByte.AsMemory(0, 1), ct).ConfigureAwait(false);
            if (n == 0) break;
            if (oneByte[0] == (byte)'\n') break;
            if (oneByte[0] != (byte)'\r') buf.Add(oneByte[0]);
        }
        return buf.Count == 0 ? null : Encoding.UTF8.GetString(buf.ToArray());
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume && _appState != null)
        {
            AppLogger.Info("Power", "System resumed from sleep; restarting global hook and refreshing audio endpoints.");
            _appState.HotkeyService.RestartHook();
            _appState.AudioService.RefreshPermissionAndDeviceStatus();
        }
    }

    private void ShowHubWindow()
    {
        if (_hubWindow == null) return;

        double vLeft = SystemParameters.VirtualScreenLeft;
        double vTop = SystemParameters.VirtualScreenTop;
        double vRight = vLeft + SystemParameters.VirtualScreenWidth;
        double vBottom = vTop + SystemParameters.VirtualScreenHeight;
        if (!double.IsNaN(_hubWindow.Left) && !double.IsNaN(_hubWindow.Top)
            && (_hubWindow.Left + _hubWindow.Width < vLeft + 40
                || _hubWindow.Left > vRight - 40
                || _hubWindow.Top + 40 > vBottom
                || _hubWindow.Top < vTop - 20))
        {
            Rect work = SystemParameters.WorkArea;
            _hubWindow.Left = work.Left + Math.Max(0, (work.Width - _hubWindow.Width) / 2.0);
            _hubWindow.Top = work.Top + Math.Max(0, (work.Height - _hubWindow.Height) / 2.0);
        }

        if (!_hubWindow.IsVisible)
        {
            _hubWindow.Show();
        }
        if (_hubWindow.WindowState == WindowState.Minimized)
        {
            _hubWindow.WindowState = WindowState.Normal;
        }

        IntPtr hwnd = new WindowInteropHelper(_hubWindow).EnsureHandle();
        if (!_hubWindow.IsActive)
        {
            _hubWindow.Topmost = true;
            _hubWindow.Topmost = false;
        }
        if (hwnd != IntPtr.Zero)
        {
            SetForegroundWindow(hwnd);
            BringWindowToTop(hwnd);
        }
        _hubWindow.Activate();
        _hubWindow.Focus();

        AppLogger.Info("Window", $"ShowHubWindow HWND=0x{hwnd.ToInt64():X} IsVisible={_hubWindow.IsVisible} NativeVis={hwnd != IntPtr.Zero && IsWindowVisible(hwnd)} Active={_hubWindow.IsActive} State={_hubWindow.WindowState} Pos=({_hubWindow.Left:0},{_hubWindow.Top:0}) Desktop='{_desktopKey}'");
    }

    private void ExitApplication()
    {
        if (_hubWindow != null) _hubWindow.AllowProcessExit = true;
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { SystemEvents.PowerModeChanged -= OnPowerModeChanged; } catch { }
        try { _ipcCts?.Cancel(); } catch { }
        _ipcCts?.Dispose();
        _ipcCts = null;

        _trayIconService?.Dispose();
        _appState?.HotkeyService.Dispose();
        _appState?.AudioService.Dispose();
        _appState?.AutomationBridge.Dispose();
        _appState?.FlushStores();
        _appState?.Dispose();

        if (_instanceMutex != null)
        {
            try { _instanceMutex.ReleaseMutex(); } catch { }
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }
        AppLogger.Info("Shutdown", $"Svaram exited with code {e.ApplicationExitCode}.");
        base.OnExit(e);
    }

    private static string GetCurrentDesktopKey()
    {
        string winSta = ReadUserObjectName(GetProcessWindowStation()) ?? "?WinSta";
        string desk = ReadUserObjectName(GetThreadDesktop(GetCurrentThreadId())) ?? "?Desktop";
        return $"{winSta}\\{desk}";
    }

    private static string? ReadUserObjectName(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return null;
        byte[] buf = new byte[512];
        if (!GetUserObjectInformationW(handle, UoiName, buf, (uint)buf.Length, out uint len) || len < 2)
        {
            return null;
        }
        return Encoding.Unicode.GetString(buf, 0, (int)len - 2).TrimEnd('\0');
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetProcessWindowStation();

    [DllImport("user32.dll")]
    private static extern IntPtr GetThreadDesktop(uint dwThreadId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetUserObjectInformationW(IntPtr hObj, int nIndex, [Out] byte[] pvInfo, uint nLength, out uint lpnLengthNeeded);

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int dwProcessId);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    /// <summary>
    /// Isolated visual regression harness generating 11 Windows Warm Stone Light + Obsidian PNG baselines.
    /// Never modifies live user settings, DPAPI credentials, or history stores.
    /// </summary>
    private static int RunUiValidationSnapshots()
    {
        try
        {
            string outDir = Path.Combine(Directory.GetCurrentDirectory(), "ui");
            Directory.CreateDirectory(outDir);

            using var state = new AppState(
                new InMemorySettingsStore(),
                new InMemorySecureKeyStore("AIzaSyDummyValidationKeyForSnapshotOnly"),
                new InMemoryHistoryStore(),
                new InMemoryUsageStore(),
                new MockValidationAudioService(),
                new NullHotkeyService(),
                new NullTextAutomationBridge(),
                new GeminiService(),
                uiContext: new DispatcherSynchronizationContext(Current.Dispatcher),
                enableSystemMonitors: false);

            var hub = new HubMainWindow(state) { ShowInTaskbar = false, Left = -2400, Top = 0 };
            hub.Show();

            state.SelectedTab = HubTab.Studio;
            state.SelectedMode = OutputMode.StructuredPrompt;
            CaptureWindow(hub, Path.Combine(outDir, "01_studio_idle.png"), 1180, 780);

            state.AudioService.StartRecording();
            hub.SyncTopBarAndTab();
            CaptureWindow(hub, Path.Combine(outDir, "01b_studio_live.png"), 1180, 780);
            state.AudioService.CancelRecording(false);

            state.SelectedTab = HubTab.Transcripts;
            CaptureWindow(hub, Path.Combine(outDir, "02_transcripts.png"), 1180, 780);

            state.SelectedTab = HubTab.Vocabulary;
            CaptureWindow(hub, Path.Combine(outDir, "03_vocabulary.png"), 1180, 780);

            state.SelectedTab = HubTab.Preferences;
            state.EditingMode = OutputMode.StructuredPrompt;
            CaptureWindow(hub, Path.Combine(outDir, "04_preferences_prompt.png"), 1180, 820);

            state.EditingMode = OutputMode.Direct;
            CaptureWindow(hub, Path.Combine(outDir, "04b_preferences_direct.png"), 1180, 820);

            state.SelectedTab = HubTab.HowItWorks;
            CaptureWindow(hub, Path.Combine(outDir, "05_how_it_works.png"), 1180, 860);

            hub.AllowProcessExit = true;
            hub.Close();

            var pill = new StatusPillOverlayWindow(state) { Left = -2400, Top = 0 };
            pill.Show();

            state.PillState = PillIndicatorState.ListeningLocked();
            pill.SyncVisualState();
            CaptureWindow(pill, Path.Combine(outDir, "06_pill_listening.png"), 380, 84);

            state.PillState = PillIndicatorState.Processing("Formatting for Antigravity");
            pill.SyncVisualState();
            CaptureWindow(pill, Path.Combine(outDir, "07_pill_processing.png"), 380, 84);

            state.PillState = PillIndicatorState.Completed("Smart adapted & pasted");
            pill.SyncVisualState();
            CaptureWindow(pill, Path.Combine(outDir, "08_pill_completed.png"), 380, 84);

            state.PillState = PillIndicatorState.Error("Set Gemini API Key in Preferences");
            pill.SyncVisualState();
            CaptureWindow(pill, Path.Combine(outDir, "09_pill_error.png"), 380, 84);

            pill.Close();
            Console.WriteLine($"Captured 11 isolated Svaram Windows UI snapshots into {outDir}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"UI validation failed: {ex}");
            return 1;
        }
    }

    private static void CaptureWindow(Window win, string path, double width, double height)
    {
        win.Width = width;
        win.Height = height;
        win.UpdateLayout();
        PumpDispatcher();

        int pxW = (int)Math.Ceiling(width);
        int pxH = (int)Math.Ceiling(height);
        var rtb = new RenderTargetBitmap(pxW, pxH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(win);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using FileStream fs = File.Create(path);
        encoder.Save(fs);
    }

    private static void PumpDispatcher()
    {
        var frame = new DispatcherFrame();
        Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new DispatcherOperationCallback(_ =>
        {
            frame.Continue = false;
            return null;
        }), null);
        Dispatcher.PushFrame(frame);
    }
}
