using Svaram.Core.Models;

namespace Svaram.Core.Services;

public sealed record CapturedAudioData(
    short[] Pcm16Samples,
    int SampleRate,
    double DurationSeconds,
    bool HasDetectedSpeech);

public interface IAudioCaptureService
{
    bool IsRecording { get; }
    bool MicPermissionGranted { get; }
    bool HasInputDevice { get; }
    IReadOnlyList<double> WaveformLevels { get; }

    event Action<IReadOnlyList<double>>? WaveformUpdated;
    event Action? SilenceTimeout;
    event Action<string>? RecordingInterrupted;

    Task<bool> RequestMicrophonePermissionAsync(CancellationToken cancellationToken = default);
    void StartRecording();
    CapturedAudioData? StopRecording();
    void CancelRecording(bool playAbortSound = false);
    void PlayCompletionSound();
    void PlayAbortSound();
}

public interface IContextBridge
{
    ActiveAppContext CaptureContext();
    string BuildDiagnosticsReport();
}

public interface ITextInserter
{
    Task<bool> PasteTextAsync(string text, ActiveAppContext targetContext, bool restoreClipboard, CancellationToken cancellationToken = default);
}

public interface IClipboardService
{
    void SetText(string text);
    string? GetText();
}

public interface IHotkeyService
{
    HotkeyOption SelectedHotkey { get; set; }
    bool IsHookHealthy { get; }

    Func<bool>? IsCurrentlyRecording { get; set; }
    Func<bool>? IsSessionActive { get; set; }

    event Action? StartRecordingRequested;
    event Action? StopRecordingRequested;
    event Action? CancelRecordingRequested;

    void Start();
    void Stop();
}

public interface ISecureKeyStore
{
    string? LoadApiKey();
    void SaveApiKey(string apiKey);
    void DeleteApiKey();
}

public interface IStartupRegistration
{
    bool IsSupported { get; }
    void SetEnabled(bool enabled);
}

public interface ISvaramDataStore : IExchangeRateStore
{
    AppSettings LoadSettings();
    void SaveSettings(AppSettings settings);

    IReadOnlyList<DictationRecord>? LoadHistory();
    void SaveHistory(IReadOnlyList<DictationRecord> records);

    IReadOnlyList<UsageEvent>? LoadUsage();
    void SaveUsage(IReadOnlyList<UsageEvent> events);

    Task FlushAsync();
}
