using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Models;

namespace Svaram.Core.Services;

public sealed class SettingsSnapshot
{
    public OutputMode SelectedMode { get; set; } = OutputMode.SmartContextual;
    public PromptStructurePreset PromptStructurePreset { get; set; } = PromptStructurePreset.StandardSpec;
    public HotkeyOption SelectedHotkey { get; set; } = HotkeyOption.RightAlt;
    public bool AutoPasteIntoActiveApp { get; set; } = true;
    public bool RestoreClipboardAfterPaste { get; set; } = true;
    public bool ShowFloatingPill { get; set; } = true;
    public bool ShowDailyStatistics { get; set; } = true;
    public bool IncludeCursorContext { get; set; } = true;
    public bool EnableDynamicPersona { get; set; } = true;
    public bool LaunchAtLogin { get; set; }
    public HistoryRetentionOption HistoryRetention { get; set; } = HistoryRetentionOption.SevenDays;
    public UsageCurrency SelectedCurrency { get; set; } = UsageCurrencyExtensions.DefaultCurrency();
    public double UsdToInrRate { get; set; } = 86.50;
    public long LastExchangeRateFetchUnixSeconds { get; set; }
    public bool HasSeededStarterHistory { get; set; }
    public Dictionary<string, string> CustomPrompts { get; set; } = new();
    public Dictionary<string, string> SelectedModePresets { get; set; } = new();
    public List<string> DictionaryTerms { get; set; } = [];
}

public interface ISettingsStore
{
    SettingsSnapshot Load();
    void Save(SettingsSnapshot snapshot);
}

public interface ISecureKeyStore
{
    string? LoadApiKey();
    void SaveApiKey(string apiKey);
    void DeleteApiKey();
}

public interface IHistoryStore
{
    List<DictationRecord> Load();
    void Save(IReadOnlyList<DictationRecord> records);
    void Flush();
}

public interface IUsageStore
{
    List<UsageEvent> Load();
    void Save(IReadOnlyList<UsageEvent> events);
    void Flush();
}

public sealed record AudioCaptureResult(
    byte[] PayloadBytes,
    string MimeType,
    byte[] WavData,
    double DurationSeconds,
    bool HasDetectedSpeech,
    double PeakDb,
    double AverageDb);

public interface IAudioCaptureService : IDisposable
{
    bool IsRecording { get; }
    double RecordingDurationSeconds { get; }
    bool MicPermissionGranted { get; }
    bool HasCaptureDevice { get; }
    string DefaultDeviceName { get; }
    double[] WaveformLevels { get; }

    event Action<double[]>? WaveformUpdated;
    event Action<double>? DurationUpdated;
    event Action<bool>? RecordingStateChanged;
    event Action? SilenceTimeoutReached;
    event Action<string>? DeviceStateChanged;

    void RefreshPermissionAndDeviceStatus();
    Task<bool> RequestMicrophonePermissionAsync();
    void StartRecording();
    AudioCaptureResult? StopRecording();
    void CancelRecording(bool playAbortSound = true);
    void PlayCompletionSound();
    void PlayAbortSound();
    void OpenMicrophonePrivacySettings();
}

public interface IGlobalHotkeyService : IDisposable
{
    HotkeyOption SelectedHotkey { get; set; }
    bool IsHookActive { get; }
    string LastHookError { get; }

    Func<bool>? IsCurrentlyRecording { get; set; }
    Func<bool>? IsSessionActive { get; set; }

    event Action? StartRecordingRequested;
    event Action? StopRecordingRequested;
    event Action? CancelRecordingRequested;
    event Action<bool>? HookStatusChanged;

    void Start();
    void Stop();
    void RestartHook();
}

public interface ITextAutomationBridge : IDisposable
{
    ActiveAppContext LastTargetApp { get; }
    string LastPasteDiagnostic { get; }
    bool LastTargetElevated { get; }

    void StartMonitoring();
    ActiveAppContext CaptureContext();
    ActiveAppContext CaptureFastContext() => CaptureContext();
    Task<ActiveAppContext> EnrichContextAsync(ActiveAppContext baseline, CancellationToken ct = default) => Task.FromResult(baseline);
    Task<bool> PasteTextAsync(string text, ActiveAppContext context, bool restoreClipboard);
    bool CopyTextToClipboard(string text, bool markPrivate);
    bool IsTargetElevatedWindow();
}

public sealed record GeminiUsageMetadata(
    int PromptTokenCount,
    int CandidatesTokenCount,
    int TotalTokenCount);

public sealed record GeminiAudioProcessResult(
    string OriginalTranscript,
    string StructuredOutput,
    string ActionTag,
    string DisplayStatus,
    GeminiUsageMetadata? Usage);

public sealed record GeminiSmartTransformResult(
    string TransformedText,
    string ActionTag,
    string DisplayStatus,
    GeminiUsageMetadata? Usage);

public interface IGeminiClient
{
    void PrewarmConnection(string apiKey);
    Task<List<string>> VerifyApiKeyAsync(string apiKey, CancellationToken ct = default);
    Task<GeminiAudioProcessResult> ProcessAudioAsync(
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
        CancellationToken ct = default);

    Task<GeminiSmartTransformResult> SmartTransformTextAsync(
        string sourceText,
        string apiKey,
        string modelId,
        ActiveAppContext appContext,
        IReadOnlyList<string> dictionaryTerms,
        bool includeCursorContext,
        bool enableDynamicPersona,
        CancellationToken ct = default);

    Task<(string TransformedText, GeminiUsageMetadata? Usage)> TransformTextAsync(
        string sourceText,
        string apiKey,
        string modelId,
        OutputMode targetMode,
        string customSystemInstruction,
        ActiveAppContext appContext,
        IReadOnlyList<string> dictionaryTerms,
        bool includeCursorContext,
        bool enableDynamicPersona,
        CancellationToken ct = default);
}

public sealed class NullAudioCaptureService : IAudioCaptureService
{
    public bool IsRecording { get; private set; }
    public double RecordingDurationSeconds => 0;
    public bool MicPermissionGranted => true;
    public bool HasCaptureDevice => true;
    public string DefaultDeviceName => "Default Microphone";
    public double[] WaveformLevels { get; } = [0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12];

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
        RecordingStateChanged?.Invoke(true);
        WaveformUpdated?.Invoke(WaveformLevels);
        DurationUpdated?.Invoke(8.0);
    }
    public AudioCaptureResult? StopRecording() { IsRecording = false; RecordingStateChanged?.Invoke(false); return null; }
    public void CancelRecording(bool playAbortSound = true) { IsRecording = false; RecordingStateChanged?.Invoke(false); }
    public void PlayCompletionSound() { }
    public void PlayAbortSound() { }
    public void OpenMicrophonePrivacySettings() { }
    public void Dispose() { }
}

public sealed class MockValidationAudioService : IAudioCaptureService
{
    public bool IsRecording { get; private set; }
    public double RecordingDurationSeconds { get; private set; }
    public bool MicPermissionGranted => true;
    public bool HasCaptureDevice => true;
    public string DefaultDeviceName => "Microphone Array (Intel SST)";
    public double[] WaveformLevels { get; } = [0.22, 0.42, 0.68, 0.86, 0.94, 0.72, 0.56, 0.34, 0.28, 0.50, 0.78, 0.90, 0.62, 0.36];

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
        RecordingDurationSeconds = 8.0;
        RecordingStateChanged?.Invoke(true);
        WaveformUpdated?.Invoke(WaveformLevels);
        DurationUpdated?.Invoke(RecordingDurationSeconds);
    }
    public AudioCaptureResult? StopRecording() { IsRecording = false; RecordingStateChanged?.Invoke(false); return null; }
    public void CancelRecording(bool playAbortSound = true) { IsRecording = false; RecordingDurationSeconds = 0; RecordingStateChanged?.Invoke(false); }
    public void PlayCompletionSound() { }
    public void PlayAbortSound() { }
    public void OpenMicrophonePrivacySettings() { }
    public void Dispose() { }
}

public sealed class NullHotkeyService : IGlobalHotkeyService
{
    public HotkeyOption SelectedHotkey { get; set; } = HotkeyOption.RightAlt;
    public bool IsHookActive => false;
    public string LastHookError => "";
    public Func<bool>? IsCurrentlyRecording { get; set; }
    public Func<bool>? IsSessionActive { get; set; }
    public event Action? StartRecordingRequested { add { } remove { } }
    public event Action? StopRecordingRequested { add { } remove { } }
    public event Action? CancelRecordingRequested { add { } remove { } }
    public event Action<bool>? HookStatusChanged { add { } remove { } }
    public void Start() { }
    public void Stop() { }
    public void RestartHook() { }
    public void Dispose() { }
}

public sealed class NullTextAutomationBridge : ITextAutomationBridge
{
    public ActiveAppContext LastTargetApp => ActiveAppContext.Empty;
    public string LastPasteDiagnostic => "Ready";
    public bool LastTargetElevated => false;
    public void StartMonitoring() { }
    public ActiveAppContext CaptureContext() => ActiveAppContext.Empty;
    public Task<bool> PasteTextAsync(string text, ActiveAppContext context, bool restoreClipboard) => Task.FromResult(true);
    public bool CopyTextToClipboard(string text, bool markPrivate) => true;
    public bool IsTargetElevatedWindow() => false;
    public void Dispose() { }
}
