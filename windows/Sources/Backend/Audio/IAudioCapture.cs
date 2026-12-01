namespace Svaram.Audio;

/// <summary>Provides platform-abstracted microphone capture, metering, permission checks, and silence/interruption events.</summary>
public interface IAudioCapture
{
    /// <summary>Gets whether microphone capture is currently active.</summary>
    bool IsRecording { get; }

    /// <summary>Gets whether live voice activity detection observed speech during the current session.</summary>
    bool HasDetectedSpeech { get; }

    /// <summary>Gets the elapsed recording duration in seconds for the active session.</summary>
    double RecordingDurationSeconds { get; }

    /// <summary>Gets the current rolling waveform meter levels.</summary>
    IReadOnlyList<double> WaveformLevels { get; }

    /// <summary>Gets the current microphone permission state.</summary>
    MicrophonePermissionState PermissionState { get; }

    /// <summary>Raised when a new meter sample shifts the rolling waveform levels buffer.</summary>
    event EventHandler<IReadOnlyList<double>>? LevelsChanged;

    /// <summary>Raised when recording reaches the silence timeout without detecting speech.</summary>
    event EventHandler? SilenceTimedOut;

    /// <summary>Raised when the active audio stream stops unexpectedly due to device loss or system interruption.</summary>
    event EventHandler? Interrupted;

    /// <summary>Refreshes the cached microphone permission state from the platform.</summary>
    void RefreshPermissionState();

    /// <summary>Requests microphone capture permission from the user or operating system.</summary>
    Task<MicrophonePermissionState> RequestPermissionAsync(CancellationToken cancellationToken = default);

    /// <summary>Starts microphone capture for a new dictation session.</summary>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>Stops the active capture session and returns the padded WAV result, or null if capture was too small or inactive.</summary>
    Task<AudioCaptureResult?> StopAsync(CancellationToken cancellationToken = default);

    /// <summary>Cancels and discards any active capture session immediately.</summary>
    void Cancel();
}
