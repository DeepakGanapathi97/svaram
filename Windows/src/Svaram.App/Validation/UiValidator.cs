using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Svaram.App.Pill;
using Svaram.App.Views;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Svaram.Platform.Storage;

namespace Svaram.App.Validation;

/// <summary>
/// Renders offscreen PNG snapshots for every hub tab and floating pill state into an isolated temp directory,
/// without touching user preferences, history, Keychain/DPAPI storage, or microphone hardware.
/// Mirrors macOS <c>Svaram --validate-ui</c>.
/// </summary>
[SupportedOSPlatform("windows10.0.14393")]
public static class UiValidator
{
    public static int Run(string? outputDirectoryArg)
    {
        string tempStorage = Path.Combine(Path.GetTempPath(), $"SvaramUiValidation_{Guid.NewGuid():N}");
        string outDir = string.IsNullOrWhiteSpace(outputDirectoryArg)
            ? Path.Combine(Path.GetTempPath(), "SvaramUiSnapshots")
            : outputDirectoryArg;

        Directory.CreateDirectory(tempStorage);
        Directory.CreateDirectory(outDir);

        try
        {
            using var offlineHandler = new OfflineNoopHandler();
            using var httpClient = new HttpClient(offlineHandler);
            var store = new JsonFileAppStorage(tempStorage);
            using var coordinator = new SvaramCoordinator(
                store: store,
                keyStore: new EphemeralKeyStore("mock-ui-validation-key"),
                audio: new MockAudioService(),
                contextBridge: new MockContextBridge(),
                textInserter: new MockTextInserter(),
                clipboard: new MockClipboard(),
                hotkey: new MockHotkeyService(),
                startup: new MockStartup(),
                gemini: new GeminiService(httpClient),
                fx: new ExchangeRateService(store, httpClient),
                uiDispatch: action => action(),
                enableBackgroundLoops: false);

            var hub = new HubWindow(coordinator);
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "01_history.png"));

            coordinator.HistorySearchQuery = "Gemini";
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "02_history_search.png"));
            coordinator.HistorySearchQuery = string.Empty;

            coordinator.SelectedTab = HubTab.Record;
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "03_record_resting.png"));

            coordinator.StartVoiceSession();
            coordinator.WaveformLevels = [0.2, 0.45, 0.8, 0.95, 0.65, 0.4, 0.72, 0.9, 0.55, 0.3, 0.6, 0.85, 0.48, 0.25];
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "04_record_active.png"));
            coordinator.CancelVoiceSession();

            if (coordinator.HistoryCards.FirstOrDefault() is { } first)
            {
                coordinator.RequestDeleteHistoryRecord(first.Id);
                RenderElement(hub, 1120, 740, Path.Combine(outDir, "04b_record_confirm_delete.png"));
                coordinator.CancelDeleteHistoryRecord();
            }

            coordinator.SelectedTab = HubTab.Dictionaries;
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "05_dictionaries.png"));

            coordinator.SelectedTab = HubTab.Settings;
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "06_settings_top.png"));

            coordinator.SelectedOutputMode = OutputMode.PromptStructuring;
            coordinator.IsStylePresetsExpanded = true;
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "07_settings_presets.png"));

            coordinator.IsStylePresetsExpanded = false;
            coordinator.IsPromptEditorExpanded = true;
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "08_settings_editor.png"));

            coordinator.IsPromptEditorExpanded = false;
            coordinator.IsShortcutSettingsExpanded = true;
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "09_settings_shortcuts.png"));

            coordinator.SelectedTab = HubTab.HowItWorks;
            RenderElement(hub, 1120, 740, Path.Combine(outDir, "10_how_it_works.png"));

            var pill = new PillWindow(coordinator);
            coordinator.PillState = PillIndicatorState.Listening("Right Alt");
            RenderElement(pill, 360, 72, Path.Combine(outDir, "11_pill_listening.png"));

            coordinator.PillState = PillIndicatorState.Processing("Cursor • Agent Directive");
            RenderElement(pill, 360, 72, Path.Combine(outDir, "11b_pill_processing.png"));

            coordinator.PillState = PillIndicatorState.Completed("⚡ Cursor • Agent Directive");
            RenderElement(pill, 360, 72, Path.Combine(outDir, "12_pill_completed.png"));

            coordinator.PillState = PillIndicatorState.Error("Set Gemini API Key in Settings");
            RenderElement(pill, 360, 72, Path.Combine(outDir, "12b_pill_error.png"));

            hub.AllowClose = true;
            hub.Close();
            pill.Close();
            return 0;
        }
        finally
        {
            if (Directory.Exists(tempStorage))
            {
                try { Directory.Delete(tempStorage, recursive: true); } catch { }
            }
        }
    }

    private static void RenderElement(Window window, double width, double height, string path)
    {
        window.Width = width;
        window.Height = height;
        if (window.Content is FrameworkElement root)
        {
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using FileStream fs = File.Create(path);
            encoder.Save(fs);
        }
    }

    private sealed class OfflineNoopHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
    }

    private sealed class EphemeralKeyStore(string? initial) : ISecureKeyStore
    {
        private string? _key = initial;
        public string? LoadApiKey() => _key;
        public void SaveApiKey(string apiKey) => _key = apiKey;
        public void DeleteApiKey() => _key = null;
    }

    private sealed class MockAudioService : IAudioCaptureService
    {
        public bool IsRecording { get; private set; }
        public bool MicPermissionGranted => true;
        public bool HasInputDevice => true;
        public IReadOnlyList<double> WaveformLevels { get; } = Enumerable.Repeat(0.25, 14).ToArray();
#pragma warning disable CS0067
        public event Action<IReadOnlyList<double>>? WaveformUpdated;
        public event Action? SilenceTimeout;
        public event Action<string>? RecordingInterrupted;
#pragma warning restore CS0067
        public Task<bool> RequestMicrophonePermissionAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public void StartRecording() => IsRecording = true;
        public CapturedAudioData? StopRecording() { IsRecording = false; return null; }
        public void CancelRecording(bool playAbortSound = false) => IsRecording = false;
        public void PlayCompletionSound() { }
        public void PlayAbortSound() { }
    }

    private sealed class MockContextBridge : IContextBridge
    {
        public ActiveAppContext CaptureContext() => ActiveAppContext.Create("Cursor", windowTitle: "Svaram — HubWindow.xaml", documentName: "HubWindow.xaml");
        public string BuildDiagnosticsReport() => "UI Validation Mock Bridge";
    }

    private sealed class MockTextInserter : ITextInserter
    {
        public Task<bool> PasteTextAsync(string text, ActiveAppContext targetContext, bool restoreClipboard, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class MockClipboard : IClipboardService
    {
        private string? _text;
        public void SetText(string text) => _text = text;
        public string? GetText() => _text;
    }

    private sealed class MockHotkeyService : IHotkeyService
    {
        public HotkeyOption SelectedHotkey { get; set; } = HotkeyOption.RightAlt;
        public bool IsHookHealthy => true;
        public Func<bool>? IsCurrentlyRecording { get; set; }
        public Func<bool>? IsSessionActive { get; set; }
#pragma warning disable CS0067
        public event Action? StartRecordingRequested;
        public event Action? StopRecordingRequested;
        public event Action? CancelRecordingRequested;
#pragma warning restore CS0067
        public void Start() { }
        public void Stop() { }
    }

    private sealed class MockStartup : IStartupRegistration
    {
        public bool IsSupported => false;
        public void SetEnabled(bool enabled) { }
    }
}
