using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Models;
using Svaram.Core.Services;
using Xunit;

namespace Svaram.Tests;

public sealed class ParityAndResponsivenessTests
{
    private sealed class SlowEnrichmentAudioCaptureService : IAudioCaptureService
    {
        public bool IsRecording { get; private set; }
        public double RecordingDurationSeconds { get; private set; }
        public bool MicPermissionGranted => true;
        public bool HasCaptureDevice => true;
        public string DefaultDeviceName => "Test Mic";
        public double[] WaveformLevels { get; } = [0.4, 0.7, 0.5];
        public List<bool> StateNotifications { get; } = new();

        public event Action<double[]>? WaveformUpdated;
        public event Action<double>? DurationUpdated;
        public event Action<bool>? RecordingStateChanged;
        public event Action? SilenceTimeoutReached { add { } remove { } }
        public event Action<string>? DeviceStateChanged { add { } remove { } }

        public void RefreshPermissionAndDeviceStatus() { }
        public Task<bool> RequestMicrophonePermissionAsync() => Task.FromResult(true);

        public void StartRecording()
        {
            IsRecording = true;
            RecordingDurationSeconds = 2.1;
            StateNotifications.Add(true);
            RecordingStateChanged?.Invoke(true);
            WaveformUpdated?.Invoke(WaveformLevels);
            DurationUpdated?.Invoke(RecordingDurationSeconds);
        }

        public AudioCaptureResult? StopRecording()
        {
            IsRecording = false;
            StateNotifications.Add(false);
            RecordingStateChanged?.Invoke(false);
            return new AudioCaptureResult(
                PayloadBytes: [1, 2, 3, 4],
                MimeType: "audio/wav",
                WavData: [0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0],
                DurationSeconds: 2.1,
                HasDetectedSpeech: true,
                PeakDb: -12,
                AverageDb: -22);
        }

        public void CancelRecording(bool playAbortSound = true)
        {
            IsRecording = false;
            RecordingStateChanged?.Invoke(false);
        }

        public void PlayCompletionSound() { }
        public void PlayAbortSound() { }
        public void OpenMicrophonePrivacySettings() { }
        public void Dispose() { }
    }

    private sealed class AsyncEnrichAutomationBridge : ITextAutomationBridge
    {
        private readonly TaskCompletionSource<ActiveAppContext> _enrichTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ActiveAppContext LastTargetApp { get; set; } = new(
            AppName: "Microsoft Outlook",
            ProcessName: "OUTLOOK",
            WindowTitle: "Inbox - Work Mail",
            ProcessId: 4242);

        public ActiveAppContext EnrichedResult { get; set; } = new(
            AppName: "Microsoft Outlook",
            ProcessName: "OUTLOOK",
            WindowTitle: "Inbox - Work Mail",
            SelectedText: "Quarterly planning follow-up",
            ProcessId: 4242);

        public string LastPasteDiagnostic => "Ready";
        public bool LastTargetElevated => false;
        public ActiveAppContext? LastCapturedProcessContext { get; private set; }

        public void StartMonitoring() { }
        public ActiveAppContext CaptureContext() => LastTargetApp;
        public ActiveAppContext CaptureFastContext() => LastTargetApp;

        public Task<ActiveAppContext> EnrichContextAsync(ActiveAppContext baseline, CancellationToken ct = default) =>
            _enrichTcs.Task.WaitAsync(ct);

        public void CompleteEnrichment() => _enrichTcs.TrySetResult(EnrichedResult);

        public Task<bool> PasteTextAsync(string text, ActiveAppContext context, bool restoreClipboard) =>
            Task.FromResult(true);

        public bool CopyTextToClipboard(string text, bool markPrivate) => true;
        public bool IsTargetElevatedWindow() => false;
        public void Dispose() { }
    }

    private sealed class CapturingGeminiClient : IGeminiClient
    {
        public ActiveAppContext? LastAudioContext { get; private set; }
        public ActiveAppContext? LastTransformContext { get; private set; }

        public void PrewarmConnection(string apiKey) { }
        public Task<List<string>> VerifyApiKeyAsync(string apiKey, CancellationToken ct = default) =>
            Task.FromResult(new List<string> { "gemini-2.5-flash-lite" });

        public Task<GeminiAudioProcessResult> ProcessAudioAsync(
            byte[] audioBytes,
            string mimeType,
            string apiKey,
            string modelId,
            OutputMode mode,
            bool skipPolishing,
            string customSystemInstruction,
            ActiveAppContext appContext,
            IReadOnlyList<string> dictionaryTerms,
            bool includeCursorContext,
            bool enableDynamicPersona,
            Action<string>? onStatusUpdate = null,
            CancellationToken ct = default)
        {
            LastAudioContext = appContext;
            return Task.FromResult(new GeminiAudioProcessResult(
                "send quarterly mail",
                "Structured quarterly follow-up.",
                "Mail drafted",
                "Smart adapted & pasted",
                new GeminiUsageMetadata(120, 42, 162)));
        }

        public Task<GeminiSmartTransformResult> SmartTransformTextAsync(
            string sourceText,
            string apiKey,
            string modelId,
            ActiveAppContext appContext,
            IReadOnlyList<string> dictionaryTerms,
            bool includeCursorContext,
            bool enableDynamicPersona,
            CancellationToken ct = default)
        {
            LastTransformContext = appContext;
            return Task.FromResult(new GeminiSmartTransformResult(
                "Transformed text output",
                "Adapted",
                "Adapted",
                new GeminiUsageMetadata(90, 30, 120)));
        }

        public Task<(string TransformedText, GeminiUsageMetadata? Usage)> TransformTextAsync(
            string sourceText,
            string apiKey,
            string modelId,
            OutputMode targetMode,
            string customSystemInstruction,
            ActiveAppContext appContext,
            IReadOnlyList<string> dictionaryTerms,
            bool includeCursorContext,
            bool enableDynamicPersona,
            CancellationToken ct = default)
        {
            LastTransformContext = appContext;
            return Task.FromResult<(string, GeminiUsageMetadata?)>(("Mode transformed output", new GeminiUsageMetadata(80, 25, 105)));
        }
    }

    [Fact]
    public void SmartPromptBuilder_SmartContextual_ContainsFullIntentRoutingAndExampleAnchors()
    {
        var ctx = new ActiveAppContext(
            AppName: "Visual Studio Code",
            ProcessName: "Code",
            WindowTitle: "Program.cs - svaram");

        string prompt = SmartPromptBuilder.BuildSystemInstruction(
            OutputMode.SmartContextual,
            skipPolishing: false,
            ctx,
            ["Svaram"]);

        Assert.Contains("<intent_routing>", prompt, StringComparison.Ordinal);
        Assert.Contains("<example_anchors>", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void ActiveAppContext_InboxWindowTitle_InfersEmailCategory()
    {
        var ctx = new ActiveAppContext(
            AppName: "Microsoft Edge",
            ProcessName: "msedge",
            WindowTitle: "Inbox - deepak@company.com");

        Assert.Equal("Email", ctx.EffectiveCategory);
    }

    [Fact]
    public async Task AppState_StartVoiceSession_StartsImmediatelyAndMergesEnrichedContextOnFinish()
    {
        var settings = new InMemorySettingsStore();
        var keys = new InMemorySecureKeyStore("AIzaSyTestKey12345");
        var audio = new SlowEnrichmentAudioCaptureService();
        var bridge = new AsyncEnrichAutomationBridge();
        var gemini = new CapturingGeminiClient();

        using var state = new AppState(
            settings,
            keys,
            new InMemoryHistoryStore(),
            new InMemoryUsageStore(),
            audio,
            new NullHotkeyService(),
            bridge,
            gemini,
            enableSystemMonitors: false);

        Task startTask = state.StartVoiceSessionAsync(locked: true);
        await startTask;

        // Recording & pill must become active immediately even though UIA enrichment has not resolved yet.
        Assert.True(audio.IsRecording);
        Assert.Equal([true], audio.StateNotifications);
        Assert.Equal(PillStateKind.ListeningLocked, state.PillState.Kind);

        bridge.CompleteEnrichment();
        await state.FinishVoiceSessionAsync();

        Assert.Equal([true, false], audio.StateNotifications);
        Assert.NotNull(gemini.LastAudioContext);
        Assert.Equal("Quarterly planning follow-up", gemini.LastAudioContext!.SelectedText);
    }

    [Fact]
    public void AppState_LoadState_ResetsLegacyPlaceholder95Rate_AndUsesLaunchAtLoginGetter()
    {
        var settings = new InMemorySettingsStore();
        settings.Save(new SettingsSnapshot { UsdToInrRate = 95.0, LaunchAtLogin = false });

        using var state = new AppState(
            settings,
            new InMemorySecureKeyStore("AIzaSyTestKey12345"),
            new InMemoryHistoryStore(),
            new InMemoryUsageStore(),
            new NullAudioCaptureService(),
            new NullHotkeyService(),
            new NullTextAutomationBridge(),
            new CapturingGeminiClient(),
            enableSystemMonitors: false,
            launchAtLoginGetter: () => true);

        Assert.Equal(86.50, state.UsdToInrRate, 2);
        Assert.True(state.LaunchAtLogin);
    }

    [Fact]
    public void AppState_NavigationMethods_SelectPreferencesAndRaiseEvents()
    {
        using var state = new AppState(
            new InMemorySettingsStore(),
            new InMemorySecureKeyStore("AIzaSyTestKey12345"),
            new InMemoryHistoryStore(),
            new InMemoryUsageStore(),
            new NullAudioCaptureService(),
            new NullHotkeyService(),
            new NullTextAutomationBridge(),
            new CapturingGeminiClient(),
            enableSystemMonitors: false);

        int shortcutEvents = 0;
        int usageEvents = 0;
        state.ShortcutSettingsRequested += () => shortcutEvents++;
        state.UsageSettingsRequested += () => usageEvents++;

        state.SelectedTab = HubTab.Studio;
        state.NavigateToShortcutSettings();
        Assert.Equal(HubTab.Preferences, state.SelectedTab);
        Assert.Equal(1, shortcutEvents);

        state.SelectedTab = HubTab.Studio;
        state.NavigateToUsageSettings();
        Assert.Equal(HubTab.Preferences, state.SelectedTab);
        Assert.Equal(1, usageEvents);
    }

    [Fact]
    public async Task AppState_CreateCardFromQuickTextAsync_UsesLastNonSvaramTargetApp()
    {
        var bridge = new AsyncEnrichAutomationBridge
        {
            LastTargetApp = new ActiveAppContext(
                AppName: "Slack",
                ProcessName: "slack",
                WindowTitle: "#engineering - Slack",
                SelectedText: "ship this today")
        };
        var gemini = new CapturingGeminiClient();

        using var state = new AppState(
            new InMemorySettingsStore(),
            new InMemorySecureKeyStore("AIzaSyTestKey12345"),
            new InMemoryHistoryStore(),
            new InMemoryUsageStore(),
            new NullAudioCaptureService(),
            new NullHotkeyService(),
            bridge,
            gemini,
            enableSystemMonitors: false);

        state.SelectedMode = OutputMode.SmartContextual;
        state.QuickComposeText = "ping the release channel";
        await state.CreateCardFromQuickTextAsync();

        Assert.NotNull(gemini.LastTransformContext);
        Assert.Equal("Slack", gemini.LastTransformContext!.AppName);
        Assert.NotNull(state.LatestRecord);
        Assert.Equal("Svaram Studio", state.LatestRecord!.TargetAppName);

        bridge.LastTargetApp = new ActiveAppContext(
            AppName: "Svaram",
            ProcessName: "Svaram",
            WindowTitle: "Svaram");
        state.QuickComposeText = "second quick compose check";
        await state.CreateCardFromQuickTextAsync();
        Assert.Equal("Windows", gemini.LastTransformContext!.AppName);
    }
}
