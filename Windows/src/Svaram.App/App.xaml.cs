using System.Net.Http;
using System.Runtime.Versioning;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Svaram.App.Pill;
using Svaram.App.Tray;
using Svaram.App.Validation;
using Svaram.App.Views;
using Svaram.Core.Services;
using Svaram.Platform.App;
using Svaram.Platform.Audio;
using Svaram.Platform.Context;
using Svaram.Platform.Input;
using Svaram.Platform.Insertion;
using Svaram.Platform.Storage;

namespace Svaram.App;

[SupportedOSPlatform("windows10.0.19041.0")]
public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private ServiceProvider? _services;
    private HubWindow? _hubWindow;
    private PillWindow? _pillWindow;
    private TrayIcon? _trayIcon;
    private SvaramCoordinator? _coordinator;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        int validateIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--validate-ui", StringComparison.OrdinalIgnoreCase));
        if (validateIndex >= 0)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            string? outDir = validateIndex + 1 < e.Args.Length ? e.Args[validateIndex + 1] : null;
            int code = UiValidator.Run(outDir);
            Shutdown(code);
            return;
        }

        _singleInstance = new SingleInstance();
        if (!_singleInstance.TryAcquire())
        {
            SingleInstance.SignalSecondInstance();
            Shutdown(0);
            return;
        }

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var collection = new ServiceCollection();
        collection.AddSingleton<ISvaramDataStore>(_ => new JsonFileAppStorage());
        collection.AddSingleton<ISecureKeyStore, WindowsApiKeyStore>();
        collection.AddSingleton<IAudioCaptureService, WasapiRecorder>();
        collection.AddSingleton<IContextBridge, UiaContextReader>();
        collection.AddSingleton<ClipboardTransaction>();
        collection.AddSingleton<ITextInserter, TextInserter>();
        collection.AddSingleton<IClipboardService, WpfClipboardService>();
        collection.AddSingleton<IHotkeyService, KeyboardHookThread>();
        collection.AddSingleton<IStartupRegistration, StartupRegistration>();
        collection.AddSingleton(_ => new HttpClient());
        collection.AddSingleton<GeminiService>();
        collection.AddSingleton<ExchangeRateService>();
        collection.AddSingleton<SvaramCoordinator>(sp => new SvaramCoordinator(
            store: sp.GetRequiredService<ISvaramDataStore>(),
            keyStore: sp.GetRequiredService<ISecureKeyStore>(),
            audio: sp.GetRequiredService<IAudioCaptureService>(),
            contextBridge: sp.GetRequiredService<IContextBridge>(),
            textInserter: sp.GetRequiredService<ITextInserter>(),
            clipboard: sp.GetRequiredService<IClipboardService>(),
            hotkey: sp.GetRequiredService<IHotkeyService>(),
            startup: sp.GetRequiredService<IStartupRegistration>(),
            gemini: sp.GetRequiredService<GeminiService>(),
            fx: sp.GetRequiredService<ExchangeRateService>(),
            uiDispatch: action => Dispatcher.BeginInvoke(action)));

        _services = collection.BuildServiceProvider();
        _coordinator = _services.GetRequiredService<SvaramCoordinator>();
        _hubWindow = new HubWindow(_coordinator);
        _pillWindow = new PillWindow(_coordinator);

        _coordinator.OpenHubRequested += ShowHub;
        _trayIcon = new TrayIcon(_coordinator, ShowHub, RequestQuit);
        _singleInstance.StartActivationListener(ShowHub);

        _coordinator.StartPlatformMonitors();

        bool startMinimized = e.Args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            ShowHub();
        }
    }

    private void ShowHub()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_hubWindow == null)
            {
                return;
            }
            if (!_hubWindow.IsVisible)
            {
                _hubWindow.Show();
            }
            if (_hubWindow.WindowState == WindowState.Minimized)
            {
                _hubWindow.WindowState = WindowState.Normal;
            }
            _hubWindow.Activate();
        });
    }

    private void RequestQuit()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_hubWindow != null)
            {
                _hubWindow.AllowClose = true;
                _hubWindow.Close();
            }
            if (_pillWindow != null)
            {
                _pillWindow.Close();
            }
            Shutdown(0);
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _coordinator?.StopPlatformMonitors();
        _trayIcon?.Dispose();
        _coordinator?.Dispose();
        if (_services?.GetService<IHotkeyService>() is IDisposable hotkeyDisp)
        {
            hotkeyDisp.Dispose();
        }
        if (_services?.GetService<IAudioCaptureService>() is IDisposable audioDisp)
        {
            audioDisp.Dispose();
        }
        _singleInstance?.Dispose();
        _services?.Dispose();
        base.OnExit(e);
    }
}
