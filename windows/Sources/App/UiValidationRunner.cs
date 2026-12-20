using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Svaram.AI;
using Svaram.Audio;
using Svaram.Design;
using Svaram.Features;
using Svaram.Models;
using Svaram.State;
using Svaram.Stores;
using Svaram.SystemServices;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Svaram.App;

/// <summary>Renders isolated headless WinUI 3 UI baseline PNG screenshots into <c>windows/ui/</c> when launched with <c>--validate-ui</c>.</summary>
internal static class UiValidationRunner
{
    public static async Task<int> RunAsync(WinUiDispatcher uiDispatcher)
    {
        ArgumentNullException.ThrowIfNull(uiDispatcher);
        Console.WriteLine("==> Running Automated Windows UI Screen Capture & Reference Generation...");

        string diagLog = Path.Combine(Path.GetTempPath(), "svaram_uivalidation_error.log");
        try
        {
            File.Delete(diagLog);
        }
        catch
        {
        }

        if (Application.Current is { } app)
        {
            app.UnhandledException += (_, exArgs) =>
            {
                string msg = $"[UI Validation UnhandledException] {exArgs.Message}\n{exArgs.Exception}";
                Console.Error.WriteLine(msg);
                try
                {
                    File.WriteAllText(diagLog, msg);
                }
                catch
                {
                }
            };
        }

        string tempRoot = Path.Combine(Path.GetTempPath(), $"svaram_uivalidation_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        Window? validationWindow = null;
        try
        {
            StoragePaths paths = new(tempRoot);
            using JsonSettingsStore settings = new(paths);
            using HistoryStore historyStore = new(paths, settings, TimeProvider.System);
            using UsageStore usageStore = new(paths, TimeProvider.System);
            DictionaryStore dictionaryStore = new(settings);
            using StudioDraftStore studioDraftStore = new(paths, TimeProvider.System);

            using AppState state = new(
                settings,
                historyStore,
                usageStore,
                dictionaryStore,
                studioDraftStore,
                new StubGeminiClient(),
                new StubAudioCapture(),
                new OpusOggEncoder(),
                new StubSoundCues(),
                new StubHotkeySource(),
                new StubContextReader(),
                new StubTextInserter(),
                new StubClipboard(),
                new StubForegroundWatcher(),
                new StubProcessInfo(),
                TimeProvider.System,
                uiDispatcher,
                enableSystemMonitors: false,
                exchangeRateService: new StubExchangeRateService(),
                secretStore: new InMemorySecretStore());

            await state.InitializeAsync().ConfigureAwait(true);

            string outputDir = ResolveUiDirectory();
            Directory.CreateDirectory(outputDir);

            validationWindow = new Window
            {
                Title = "Svaram UI Validation",
            };
            Grid stageHost = new()
            {
                Width = 1180,
                Height = 820,
            };
            validationWindow.Content = stageHost;
            validationWindow.AppWindow.Resize(new SizeInt32(1240, 960));
            validationWindow.Activate();

            await Task.Delay(150).ConfigureAwait(true);

            HubShellView hubShell = new(state, NoOpPlatformUiServices.Instance);

            state.SelectedTab = HubTab.Studio;
            state.SelectedMode = OutputMode.SmartContextual;
            state.StudioDraft = """
                Weekly update for the design team

                We shipped dark mode and the new Inter type scale on Windows. Studio is now a writing surface: dictate into the draft, format a selection, then copy it anywhere.

                Next week: open-source GGUF setup and installer polish. Priya will review the onboarding copy on Thursday.
                """;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "01_record_tab.png"), 1180, 780, ElementTheme.Light).ConfigureAwait(true);

            state.SelectedTab = HubTab.Transcripts;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "02_history_tab.png"), 1180, 780, ElementTheme.Light).ConfigureAwait(true);

            state.SelectedTab = HubTab.Vocabulary;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "03_dictionaries_tab.png"), 1180, 780, ElementTheme.Light).ConfigureAwait(true);

            state.SelectedTab = HubTab.Preferences;
            state.TranscriptionSource = TranscriptionSource.LocalOpenSource;
            state.SelectedMode = OutputMode.StructuredPrompt;
            state.IsPromptEditorExpanded = false;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "04_settings_compact_default.png"), 1180, 820, ElementTheme.Light).ConfigureAwait(true);

            state.SelectedMode = OutputMode.Direct;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "04b_settings_direct_verbatim_mode.png"), 1180, 820, ElementTheme.Light).ConfigureAwait(true);

            state.TranscriptionSource = TranscriptionSource.GeminiCloud;
            state.ApiKey = "AIzaValidationDemoKey1234";
            state.SelectModel("gemini-3.5-flash-lite");
            await state.VerifyAndSaveApiKeyAsync().ConfigureAwait(true);
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "05_settings_model_selector_expanded.png"), 1180, 820, ElementTheme.Light).ConfigureAwait(true);

            state.ReplaceApiKey();
            state.TranscriptionSource = TranscriptionSource.LocalOpenSource;
            state.SelectedMode = OutputMode.StructuredPrompt;
            state.EditingMode = OutputMode.StructuredPrompt;
            state.DraftInstructionText = state.Instruction(OutputMode.StructuredPrompt);
            state.IsPromptEditorExpanded = true;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "06_settings_style_presets_expanded.png"), 1180, 820, ElementTheme.Light).ConfigureAwait(true);

            state.SelectedMode = OutputMode.Polish;
            state.EditingMode = OutputMode.Polish;
            state.DraftInstructionText = state.Instruction(OutputMode.Polish);
            state.IsPromptEditorExpanded = true;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "07_settings_prompt_editor_expanded.png"), 1180, 820, ElementTheme.Light).ConfigureAwait(true);

            state.IsPromptEditorExpanded = false;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "08_settings_shortcuts_and_diagnostics_expanded.png"), 1180, 820, ElementTheme.Light).ConfigureAwait(true);

            state.SelectedTab = HubTab.Guide;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "09_setup_tab.png"), 1180, 780, ElementTheme.Light).ConfigureAwait(true);

            FloatingPillControl pill = new(state);
            state.PillState = PillIndicatorState.ListeningLocked;
            await CapturePillAsync(stageHost, pill, Path.Combine(outputDir, "10_floating_pill_listening.png")).ConfigureAwait(true);

            state.PillState = PillIndicatorState.Processing("Polishing text");
            await CapturePillAsync(stageHost, pill, Path.Combine(outputDir, "11_floating_pill_processing.png")).ConfigureAwait(true);

            state.PillState = PillIndicatorState.Completed("Polished and pasted");
            await CapturePillAsync(stageHost, pill, Path.Combine(outputDir, "12_floating_pill_completed.png")).ConfigureAwait(true);
            pill.Detach();

            state.PillState = PillIndicatorState.Resting;
            state.SelectedTab = HubTab.Studio;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "13_studio_dark.png"), 1180, 780, ElementTheme.Dark).ConfigureAwait(true);

            state.SelectedTab = HubTab.Transcripts;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "14_transcripts_dark.png"), 1180, 780, ElementTheme.Dark).ConfigureAwait(true);

            state.SelectedTab = HubTab.Preferences;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "15_preferences_dark.png"), 1180, 900, ElementTheme.Dark).ConfigureAwait(true);

            state.StudioDraft = string.Empty;
            state.SelectedTab = HubTab.Studio;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "16_studio_empty.png"), 1180, 780, ElementTheme.Light).ConfigureAwait(true);

            state.SelectedTab = HubTab.Guide;
            await CaptureHubAsync(stageHost, hubShell, Path.Combine(outputDir, "17_setup_dark.png"), 1180, 820, ElementTheme.Dark).ConfigureAwait(true);

            hubShell.Detach();

            if (!string.Equals(GeminiModelInfo.DefaultModelId, "gemini-3.5-flash-lite", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Default model ID drifted from gemini-3.5-flash-lite.");
            }

            Console.WriteLine("All 18 Windows Reference UI Screens Generated Successfully into windows/ui/");
            return 0;
        }
        finally
        {
            validationWindow?.Close();
            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch
            {
            }
        }
    }

    private static async Task CaptureHubAsync(
        Grid host,
        HubShellView shell,
        string outputPath,
        double width,
        double height,
        ElementTheme theme)
    {
        host.Children.Clear();
        host.Width = width;
        host.Height = height;
        host.RequestedTheme = theme;
        shell.RequestedTheme = theme;
        host.Children.Add(shell);
        shell.RefreshTheme(theme);

        host.UpdateLayout();
        await Task.Delay(120).ConfigureAwait(true);
        shell.RefreshTheme(theme);
        host.Background = SvaramDesignResources.ResolveBrush(host, "SvBgCanvasBrush");
        host.UpdateLayout();
        await RenderElementToPngAsync(host, outputPath).ConfigureAwait(true);
    }

    private static async Task CapturePillAsync(Grid host, FloatingPillControl pill, string outputPath)
    {
        host.Children.Clear();
        host.Width = 380;
        host.Height = 68;
        host.RequestedTheme = ElementTheme.Dark;
        host.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        host.Children.Add(pill);

        await Task.Delay(80).ConfigureAwait(true);
        host.UpdateLayout();
        await RenderElementToPngAsync(host, outputPath).ConfigureAwait(true);
    }

    private static async Task RenderElementToPngAsync(UIElement element, string outputPath)
    {
        RenderTargetBitmap rtb = new();
        await rtb.RenderAsync(element).AsTask().ConfigureAwait(true);
        IBuffer pixelBuffer = await rtb.GetPixelsAsync().AsTask().ConfigureAwait(true);
        byte[] pixels = pixelBuffer.ToArray();

        using FileStream fs = File.Create(outputPath);
        using IRandomAccessStream stream = fs.AsRandomAccessStream();
        BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream).AsTask().ConfigureAwait(true);
        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            (uint)rtb.PixelWidth,
            (uint)rtb.PixelHeight,
            96,
            96,
            pixels);
        await encoder.FlushAsync().AsTask().ConfigureAwait(true);
        Console.WriteLine($"  ✓ Captured UI Snapshot: {Path.GetFileName(outputPath)}");
    }

    private static string ResolveUiDirectory()
    {
        DirectoryInfo? current = new(Directory.GetCurrentDirectory());
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Svaram.slnx")))
            {
                return Path.Combine(current.FullName, "ui");
            }

            string nestedWindows = Path.Combine(current.FullName, "windows");
            if (File.Exists(Path.Combine(nestedWindows, "Svaram.slnx")))
            {
                return Path.Combine(nestedWindows, "ui");
            }

            current = current.Parent;
        }

        return Path.Combine(Directory.GetCurrentDirectory(), "ui");
    }

    private sealed class StubGeminiClient : IGeminiClient
    {
        public Task PrewarmConnectionAsync(string apiKey, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<string>> VerifyApiKeyAsync(string apiKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(["gemini-2.5-flash", "gemini-2.5-pro", "gemini-3.5-flash-lite"]);

        public Task<IReadOnlyList<string>> VerifyApiKeyAsync(string apiKey, TimeSpan timeout, CancellationToken cancellationToken = default) =>
            VerifyApiKeyAsync(apiKey, cancellationToken);

        public Task<GeminiDictationResult> ProcessAudioAsync(
            ReadOnlyMemory<byte> audioData,
            double? audioDurationSeconds = null,
            string mimeType = GeminiRequestBuilder.DefaultOpusMimeType,
            string apiKey = "",
            string modelId = GeminiModelInfo.DefaultModelId,
            OutputMode mode = OutputMode.SmartContextual,
            bool skipPolishing = false,
            string customSystemInstruction = "",
            ActiveAppContext? appContext = null,
            IReadOnlyList<string>? dictionaryTerms = null,
            bool includeCursorContext = true,
            bool enableDynamicPersona = true,
            Action<string>? onStatusUpdate = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new GeminiDictationResult("Sample transcript", "Sample transcript", "Formatted", "Formatted", null));

        public Task<GeminiSmartTransformResult> SmartTransformTextAsync(
            string sourceText,
            string apiKey = "",
            string modelId = GeminiModelInfo.DefaultModelId,
            ActiveAppContext? appContext = null,
            IReadOnlyList<string>? dictionaryTerms = null,
            bool includeCursorContext = true,
            bool enableDynamicPersona = true,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new GeminiSmartTransformResult(sourceText, "Edited", "Edited", null));

        public Task<string> TransformTextAsync(
            string sourceText,
            OutputMode targetMode,
            string apiKey = "",
            string modelId = GeminiModelInfo.DefaultModelId,
            string customSystemInstruction = "",
            ActiveAppContext? appContext = null,
            IReadOnlyList<string>? dictionaryTerms = null,
            bool includeCursorContext = true,
            bool enableDynamicPersona = true,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(sourceText);
    }

    private sealed class StubAudioCapture : IAudioCapture
    {
        public bool IsRecording => false;
        public bool HasDetectedSpeech => false;
        public double RecordingDurationSeconds => 0;
        public IReadOnlyList<double> WaveformLevels { get; } = [0.22, 0.45, 0.72, 0.56, 0.84, 0.38, 0.25, 0.16];
        public MicrophonePermissionState PermissionState => MicrophonePermissionState.Granted;
        public event EventHandler<IReadOnlyList<double>>? LevelsChanged { add { } remove { } }
        public event EventHandler? SilenceTimedOut { add { } remove { } }
        public event EventHandler? Interrupted { add { } remove { } }
        public void RefreshPermissionState() { }
        public Task<MicrophonePermissionState> RequestPermissionAsync(CancellationToken cancellationToken = default) => Task.FromResult(MicrophonePermissionState.Granted);
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<AudioCaptureResult?> StopAsync(CancellationToken cancellationToken = default) => Task.FromResult<AudioCaptureResult?>(null);
        public void Cancel() { }
    }

    private sealed class StubSoundCues : ISoundCues
    {
        public void Start() { }
        public void Completion() { }
        public void Abort() { }
    }

    private sealed class StubHotkeySource : IHotkeySource
    {
        public HotkeyOption SelectedHotkey { get; set; } = HotkeyOptionExtensions.Default;
        public CustomHotkeyBinding? CustomHotkey { get; set; }
        public bool AreTriggerModifiersDown => false;
        public event EventHandler? StartRequested { add { } remove { } }
        public event EventHandler? PromoteToLockedRequested { add { } remove { } }
        public event EventHandler? StopRequested { add { } remove { } }
        public event EventHandler? CancelRequested { add { } remove { } }
        public void StartMonitoring(Func<bool> isRecording, Func<bool> isSessionActive) { }
        public void StopMonitoring() { }
        public void BeginShortcutCapture(Action<IReadOnlyList<int>, bool> onCaptureUpdate) { }
        public void EndShortcutCapture() { }
        public void Dispose() { }
    }

    private sealed class StubContextReader : IContextReader
    {
        public ActiveAppContext CaptureBaseline() => ActiveAppContext.Empty;
        public Task<ActiveAppContext> CaptureAsync(TimeSpan budget, CancellationToken cancellationToken = default) => Task.FromResult(ActiveAppContext.Empty);
    }

    private sealed class StubTextInserter : ITextInserter
    {
        public Task<bool> SendPasteInputAsync(ActiveAppContext targetContext, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<bool> PasteIntoOwnFieldAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class StubClipboard : IClipboard
    {
        public uint GetSequenceNumber() => 1;
        public Task<ClipboardSnapshot?> CaptureSnapshotAsync(CancellationToken cancellationToken = default) => Task.FromResult<ClipboardSnapshot?>(null);
        public Task<uint> SetTextAsync(string text, bool excludeFromHistory = true, CancellationToken cancellationToken = default) => Task.FromResult(2u);
        public Task<bool> RestoreSnapshotAsync(ClipboardSnapshot snapshot, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class StubForegroundWatcher : IForegroundWatcher
    {
        public int OwnProcessId => Environment.ProcessId;
        public bool IsOwnAppFrontmost => true;
        public bool IsOwnTextFieldFocused => false;
        public ActiveAppContext LastTargetApp => ActiveAppContext.Empty;
        public event EventHandler<ActiveAppContext>? TargetAppChanged { add { } remove { } }
        public void StartMonitoring() { }
        public void StopMonitoring() { }
        public bool IsForegroundTarget(ActiveAppContext target) => true;
        public Task<bool> TryRestoreTargetFocusAsync(ActiveAppContext target, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public void Dispose() { }
    }

    private sealed class StubProcessInfo : IProcessInfo
    {
        public int CurrentProcessId => Environment.ProcessId;
        public bool IsCurrentProcessElevated => false;
        public bool IsProcessElevated(int processId) => false;
    }

    private sealed class StubExchangeRateService : IExchangeRateService
    {
        public Task<ExchangeRateResult?> FetchUsdToInrRateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<ExchangeRateResult?>(null);
    }
}
