using Svaram.Audio;

namespace Svaram.Platform;

internal enum AudioEndpointRole
{
    Console = 0,
    Multimedia = 1,
    Communications = 2,
}

internal enum AudioEndpointFlow
{
    Render = 0,
    Capture = 1,
    All = 2,
}

internal enum AudioEndpointState
{
    Active = 1,
    Disabled = 2,
    NotPresent = 4,
    Unplugged = 8,
}

internal enum AudioSampleFormat
{
    Unknown = 0,
    IeeeFloat32 = 1,
    PcmInt16 = 2,
}

internal readonly record struct AudioMixFormat(
    AudioSampleFormat SampleFormat,
    int SampleRateHz,
    int Channels,
    int BitsPerSample,
    int BlockAlign);

internal delegate void AudioPacketConsumer(ReadOnlySpan<byte> payload, int frameCount, bool isSilent);

internal interface IAudioEndpointNotificationSink
{
    void OnDeviceStateChanged(string deviceId, AudioEndpointState newState);

    void OnDefaultDeviceChanged(AudioEndpointFlow flow, AudioEndpointRole role, string? defaultDeviceId);

    void OnDeviceRemoved(string deviceId);
}

internal interface IAudioEndpointEnumerator : IDisposable
{
    IAudioEndpoint GetDefaultAudioEndpoint(AudioEndpointFlow flow, AudioEndpointRole role);

    IDisposable RegisterEndpointNotificationCallback(IAudioEndpointNotificationSink sink);
}

internal interface IAudioEndpoint : IDisposable
{
    string Id { get; }

    IAudioClientSession ActivateAudioClient();
}

internal interface IAudioClientSession : IDisposable
{
    AudioMixFormat GetMixFormat();

    long GetDefaultDevicePeriodHns();

    void InitializeSharedEventDriven(AudioMixFormat mixFormat, long bufferDurationHns);

    void SetEventHandle(WaitHandle sampleReadyEvent);

    IAudioCaptureClientSession GetCaptureClient();

    void Start();

    void Stop();
}

internal interface IAudioCaptureClientSession : IDisposable
{
    uint GetNextPacketSize();

    bool ReadNextPacket(AudioPacketConsumer consumer);
}

internal interface IMicrophonePrivacyReader
{
    MicrophonePermissionState ReadConsentState();
}

internal static class WasapiHResults
{
    public const int AccessDenied = unchecked((int)0x80070005);
    public const int ErrorNotFound = unchecked((int)0x80070490);
    public const int AudclntDeviceInvalidated = unchecked((int)0x88890004);
    public const int AudclntEndpointCreateFailed = unchecked((int)0x8889000F);
    public const int AudclntServiceNotRunning = unchecked((int)0x88890010);

    public static bool IsAccessDenied(Exception ex) =>
        ex is UnauthorizedAccessException || ex.HResult == AccessDenied;

    public static bool IsDeviceInvalidated(Exception ex) =>
        ex.HResult == AudclntDeviceInvalidated;

    public static bool IsDeviceLostMidStream(Exception ex) =>
        ex.HResult is AudclntDeviceInvalidated or AudclntServiceNotRunning or AudclntEndpointCreateFailed;

    public static bool IsEndpointNotFound(Exception ex) =>
        ex.HResult == ErrorNotFound;
}
