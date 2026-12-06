using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Components;
using Svaram.Models;
using Svaram.Platform;
using Svaram.State;
using Svaram.Stores;

namespace Svaram.App;

/// <summary>WinUI desktop composition root coordinating single-instance lifetime, tray icon, windows, and Svaram state.</summary>
public sealed partial class App : Application, IDisposable
{
    private SingleInstanceGuard? _singleInstanceGuard;
    private WinUiDispatcher? _uiDispatcher;
    private MainWindow? _mainWindow;
    private FloatingPillWindow? _floatingPillWindow;
    private TrayIcon? _trayIcon;
    private AppState? _appState;
    private JsonSettingsStore? _settingsStore;
    private HistoryStore? _historyStore;
    private UsageStore? _usageStore;
    private StudioDraftStore? _studioDraftStore;
    private GeminiClient? _geminiClient;
    private LocalModelStore? _localModelStore;
    private LocalEngineSupervisor? _localEngineSupervisor;
    private OllamaFormatterService? _ollamaFormatter;
    private WasapiCapture? _audioCapture;
    private SoundCuePlayer? _soundCues;
    private KeyboardHook? _hotkeySource;
    private WindowsClipboard? _clipboard;
    private ForegroundWatcher? _foregroundWatcher;
    private bool _isExiting;

    /// <summary>Initializes the WinUI application instance.</summary>
    public App()
    {
        InitializeComponent();
    }

    /// <summary>Bootstraps either offscreen UI baseline rendering (<c>--validate-ui</c>) or the live Svaram desktop app.</summary>
    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        DispatcherQueue queue = DispatcherQueue.GetForCurrentThread();
        _uiDispatcher = new WinUiDispatcher(queue);

        if (Environment.GetCommandLineArgs().Any(a => string.Equals(a, "--validate-ui", StringComparison.Ordinal)))
        {
            int code = await UiValidationRunner.RunAsync(_uiDispatcher).ConfigureAwait(true);
            Environment.Exit(code);
            return;
        }

        _singleInstanceGuard = SingleInstanceGuard.Acquire("Svaram.Desktop");
        if (!_singleInstanceGuard.IsPrimaryInstance)
        {
            _singleInstanceGuard.SignalPrimaryInstance();
            _singleInstanceGuard.Dispose();
            _singleInstanceGuard = null;
            Exit();
            return;
        }

        _singleInstanceGuard.SecondInstanceActivated += (_, _) =>
            _uiDispatcher.Enqueue(() => _mainWindow?.ShowAndActivate());

        StoragePaths paths = new();
        _settingsStore = new JsonSettingsStore(paths);
        _historyStore = new HistoryStore(paths, _settingsStore, TimeProvider.System);
        _usageStore = new UsageStore(paths, TimeProvider.System);
        DictionaryStore dictionaryStore = new(_settingsStore);
        _studioDraftStore = new StudioDraftStore(paths, TimeProvider.System);

        _geminiClient = new GeminiClient();
        CredentialManagerStore secretStore = new();
        _localModelStore = new LocalModelStore(paths, discoverHuggingFaceCache: true);
        _localEngineSupervisor = new LocalEngineSupervisor(timeProvider: TimeProvider.System);
        _ollamaFormatter = new OllamaFormatterService();

        _audioCapture = new WasapiCapture();
        OpusOggEncoder audioEncoder = new();
        _soundCues = new SoundCuePlayer();
        ProcessInfo processInfo = new();
        _clipboard = new WindowsClipboard();

        _foregroundWatcher = new ForegroundWatcher(
            processInfo,
            isOwnTextFieldFocusedProvider: IsOwnTextFieldFocused);
        UiaContextReader contextReader = new(_foregroundWatcher);
        _hotkeySource = new KeyboardHook(
            _settingsStore.GetSelectedHotkey(),
            stateDispatcher: action => _uiDispatcher.Enqueue(action));
        TextInserter textInserter = new(
            _clipboard,
            _foregroundWatcher,
            processInfo,
            ownFieldPasteHandler: InsertIntoOwnFocusedTextBoxAsync);

        _appState = new AppState(
            _settingsStore,
            _historyStore,
            _usageStore,
            dictionaryStore,
            _studioDraftStore,
            _geminiClient,
            _audioCapture,
            audioEncoder,
            _soundCues,
            _hotkeySource,
            contextReader,
            textInserter,
            _clipboard,
            _foregroundWatcher,
            processInfo,
            TimeProvider.System,
            _uiDispatcher,
            enableSystemMonitors: true,
            secretStore: secretStore,
            localModelStore: _localModelStore,
            localEngineSupervisor: _localEngineSupervisor,
            ollamaFormatter: _ollamaFormatter);

        await _appState.InitializeAsync().ConfigureAwait(true);
        _appState.PrepareLaunchTab();

        _mainWindow = new MainWindow();
        PlatformUiServices platformUi = new(() => _mainWindow?.Handle ?? 0);
        _mainWindow.BindState(_appState, platformUi);

        _floatingPillWindow = new FloatingPillWindow(_appState);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Svaram.ico");
        _trayIcon = new TrayIcon(
            onOpenHub: () => _mainWindow?.ShowAndActivate(),
            onToggleDictation: () => _appState?.ToggleVoiceSessionFromUi(),
            onOpenSetup: () =>
            {
                if (_appState is not null)
                {
                    _appState.OpenSetup();
                }

                _mainWindow?.ShowAndActivate();
            },
            onQuit: BeginShutdown,
            onPreviewPill: () => _appState?.PreviewFloatingPill(),
            onToggleFloatingPill: () =>
            {
                if (_appState is not null)
                {
                    _appState.ShowFloatingPill = !_appState.ShowFloatingPill;
                }
            },
            getSelectedMode: () => _appState?.SelectedMode ?? OutputMode.SmartContextual,
            onSelectMode: mode =>
            {
                if (_appState is not null)
                {
                    _appState.SelectedMode = mode;
                }
            },
            getFloatingPillVisible: () => _appState?.ShowFloatingPill ?? false,
            tooltip: "Svaram",
            iconFilePath: File.Exists(iconPath) ? iconPath : null,
            uiDispatcher: action => _uiDispatcher.Enqueue(action));
        _trayIcon.Start();

        _mainWindow.ShowAndActivate();
    }

    private bool IsOwnTextFieldFocused()
    {
        if (_isExiting || _uiDispatcher is null || _mainWindow is null)
        {
            return false;
        }

        if (_uiDispatcher.HasThreadAccess)
        {
            return _mainWindow.Content?.XamlRoot is { } root &&
                FocusManager.GetFocusedElement(root) is TextBox or PasswordBox or RichEditBox;
        }

        bool focused = false;
        using ManualResetEventSlim completed = new(false);
        if (!_uiDispatcher.TryEnqueue(() =>
        {
            try
            {
                if (!_isExiting && _mainWindow?.Content?.XamlRoot is { } root)
                {
                    focused = FocusManager.GetFocusedElement(root) is TextBox or PasswordBox or RichEditBox;
                }
            }
            finally
            {
                completed.Set();
            }
        }))
        {
            return false;
        }

        return completed.Wait(200) && focused;
    }

    private async Task<bool> InsertIntoOwnFocusedTextBoxAsync(string text, CancellationToken cancellationToken)
    {
        if (_isExiting || _uiDispatcher is null || _mainWindow is null || string.IsNullOrEmpty(text))
        {
            return false;
        }

        bool inserted = false;
        await _uiDispatcher.InvokeAsync(() =>
        {
            if (_mainWindow?.Content?.XamlRoot is { } root &&
                FocusManager.GetFocusedElement(root) is TextBox box &&
                !box.IsReadOnly)
            {
                int start = Math.Clamp(box.SelectionStart, 0, box.Text.Length);
                int length = Math.Clamp(box.SelectionLength, 0, box.Text.Length - start);
                SvaramUiControls.ReplaceTextBoxRange(box, start, length, text, start + text.Length, 0);
                inserted = true;
            }
        }, cancellationToken).ConfigureAwait(false);

        return inserted;
    }

    private async void BeginShutdown()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;

        if (_appState is not null)
        {
            _hotkeySource?.StopMonitoring();
            _ = await _appState.WaitForPendingDictationsAsync(
                TimeSpan.FromSeconds(AppState.QuitDeferralTimeoutSeconds)).ConfigureAwait(true);
            await _appState.FlushStorageAsync().ConfigureAwait(true);
        }

        Dispose();
        Exit();
    }

    /// <summary>Disposes managed desktop services and closes native windows.</summary>
    public void Dispose()
    {
        _trayIcon?.Dispose();
        _trayIcon = null;

        _floatingPillWindow?.Shutdown();
        _floatingPillWindow = null;

        _mainWindow?.CloseForShutdown();
        _mainWindow = null;

        _appState?.Dispose();
        _appState = null;

        _hotkeySource?.Dispose();
        _hotkeySource = null;
        _foregroundWatcher?.Dispose();
        _foregroundWatcher = null;
        _audioCapture?.Dispose();
        _audioCapture = null;
        _soundCues?.Dispose();
        _soundCues = null;
        _clipboard?.Dispose();
        _clipboard = null;
        _ollamaFormatter?.Dispose();
        _ollamaFormatter = null;
        _localEngineSupervisor?.Dispose();
        _localEngineSupervisor = null;
        _localModelStore?.Dispose();
        _localModelStore = null;
        _geminiClient?.Dispose();
        _geminiClient = null;
        _studioDraftStore?.Dispose();
        _studioDraftStore = null;
        _usageStore?.Dispose();
        _usageStore = null;
        _historyStore?.Dispose();
        _historyStore = null;
        _settingsStore?.Dispose();
        _settingsStore = null;
        _singleInstanceGuard?.Dispose();
        _singleInstanceGuard = null;
    }
}
