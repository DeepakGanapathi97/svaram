using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Svaram.Audio;

namespace Svaram.Platform.Tests.Audio;

internal sealed class FakeMicrophonePrivacyReader : IMicrophonePrivacyReader
{
    public MicrophonePermissionState NextState { get; set; } = MicrophonePermissionState.Granted;
    public int ReadCount { get; private set; }

    public MicrophonePermissionState ReadConsentState()
    {
        ReadCount++;
        return NextState;
    }
}

internal sealed class FakeAudioEndpointEnumerator : IAudioEndpointEnumerator
{
    private readonly Lock _sync = new();
    private readonly List<FakeNotificationRegistration> _registrations = [];

    public FakeAudioEndpoint? CommunicationsEndpoint { get; set; }
    public FakeAudioEndpoint? ConsoleEndpoint { get; set; }
    public Exception? CommunicationsException { get; set; }
    public Exception? ConsoleException { get; set; }
    public List<(AudioEndpointFlow Flow, AudioEndpointRole Role)> RequestedRoles { get; } = [];
    public int DisposeCount { get; private set; }
    public bool AllNotificationRegistrationsDisposed
    {
        get
        {
            using (_sync.EnterScope())
            {
                return _registrations.All(r => r.IsDisposed);
            }
        }
    }

    public IAudioEndpoint GetDefaultAudioEndpoint(AudioEndpointFlow flow, AudioEndpointRole role)
    {
        using (_sync.EnterScope())
        {
            RequestedRoles.Add((flow, role));
        }

        if (role == AudioEndpointRole.Communications)
        {
            if (CommunicationsException is not null)
            {
                throw CommunicationsException;
            }

            if (CommunicationsEndpoint is not null)
            {
                return CommunicationsEndpoint;
            }

            throw CreateComException("No communications endpoint", WasapiHResults.ErrorNotFound);
        }

        if (role == AudioEndpointRole.Console)
        {
            if (ConsoleException is not null)
            {
                throw ConsoleException;
            }

            if (ConsoleEndpoint is not null)
            {
                return ConsoleEndpoint;
            }

            throw CreateComException("No console endpoint", WasapiHResults.ErrorNotFound);
        }

        throw CreateComException("Unsupported role", WasapiHResults.ErrorNotFound);
    }

    public IDisposable RegisterEndpointNotificationCallback(IAudioEndpointNotificationSink sink)
    {
        FakeNotificationRegistration registration = new(sink);
        using (_sync.EnterScope())
        {
            _registrations.Add(registration);
        }

        return registration;
    }

    public void RaiseDeviceStateChanged(string deviceId, AudioEndpointState newState)
    {
        foreach (FakeNotificationRegistration registration in ActiveRegistrations())
        {
            registration.Sink.OnDeviceStateChanged(deviceId, newState);
        }
    }

    public void RaiseDefaultDeviceChanged(AudioEndpointFlow flow, AudioEndpointRole role, string? defaultDeviceId)
    {
        foreach (FakeNotificationRegistration registration in ActiveRegistrations())
        {
            registration.Sink.OnDefaultDeviceChanged(flow, role, defaultDeviceId);
        }
    }

    public void RaiseDeviceRemoved(string deviceId)
    {
        foreach (FakeNotificationRegistration registration in ActiveRegistrations())
        {
            registration.Sink.OnDeviceRemoved(deviceId);
        }
    }

    public void Dispose()
    {
        DisposeCount++;
    }

    public static Exception CreateComException(string message, int hResult) =>
        Marshal.GetExceptionForHR(hResult, new IntPtr(-1))
        ?? new InvalidOperationException(message) { HResult = hResult };

    private FakeNotificationRegistration[] ActiveRegistrations()
    {
        using (_sync.EnterScope())
        {
            return _registrations.Where(r => !r.IsDisposed).ToArray();
        }
    }

    private sealed class FakeNotificationRegistration(IAudioEndpointNotificationSink sink) : IDisposable
    {
        public IAudioEndpointNotificationSink Sink { get; } = sink;
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}

internal sealed class FakeAudioEndpoint : IAudioEndpoint
{
    public FakeAudioEndpoint(string id, FakeAudioClientSession clientSession)
    {
        Id = id;
        ClientSession = clientSession;
    }

    public string Id { get; }
    public FakeAudioClientSession ClientSession { get; }
    public Exception? ActivateException { get; set; }
    public bool IsDisposed { get; private set; }

    public IAudioClientSession ActivateAudioClient()
    {
        if (ActivateException is not null)
        {
            throw ActivateException;
        }

        return ClientSession;
    }

    public void Dispose() => IsDisposed = true;
}

internal sealed class FakeAudioClientSession : IAudioClientSession
{
    private readonly AudioMixFormat _mixFormat;
    private EventWaitHandle? _sampleReadyEvent;

    public FakeAudioClientSession(AudioMixFormat mixFormat, FakeAudioCaptureClientSession? captureClient = null)
    {
        _mixFormat = mixFormat;
        CaptureClient = captureClient ?? new FakeAudioCaptureClientSession();
    }

    public FakeAudioCaptureClientSession CaptureClient { get; }
    public long DefaultDevicePeriodHns { get; set; } = 100_000;
    public long? InitializedBufferDurationHns { get; private set; }
    public Exception? InitializeException { get; set; }
    public Exception? StartException { get; set; }
    public Action? OnBeforeInitialize { get; set; }
    public bool IsStarted { get; private set; }
    public bool IsStopped { get; private set; }
    public bool IsDisposed { get; private set; }

    public AudioMixFormat GetMixFormat() => _mixFormat;

    public long GetDefaultDevicePeriodHns() => DefaultDevicePeriodHns;

    public void InitializeSharedEventDriven(AudioMixFormat mixFormat, long bufferDurationHns)
    {
        OnBeforeInitialize?.Invoke();
        if (InitializeException is not null)
        {
            throw InitializeException;
        }

        InitializedBufferDurationHns = bufferDurationHns;
    }

    public void SetEventHandle(WaitHandle sampleReadyEvent)
    {
        _sampleReadyEvent = (EventWaitHandle)sampleReadyEvent;
        CaptureClient.AttachEvent(_sampleReadyEvent);
    }

    public IAudioCaptureClientSession GetCaptureClient() => CaptureClient;

    public void Start()
    {
        if (StartException is not null)
        {
            throw StartException;
        }

        IsStarted = true;
    }

    public void Stop()
    {
        IsStopped = true;
        IsStarted = false;
    }

    public void Dispose() => IsDisposed = true;
}

internal sealed class FakeAudioCaptureClientSession : IAudioCaptureClientSession
{
    private readonly ConcurrentQueue<FakePacket> _packets = new();
    private readonly ManualResetEventSlim _drainedSignal = new(true);
    private EventWaitHandle? _sampleReadyEvent;

    public bool IsDisposed { get; private set; }
    public Exception? NextPacketException { get; set; }

    public void AttachEvent(EventWaitHandle sampleReadyEvent)
    {
        _sampleReadyEvent = sampleReadyEvent;
        if (!_packets.IsEmpty)
        {
            _sampleReadyEvent.Set();
        }
    }

    public void EnqueuePacket(byte[] payload, int frameCount, bool isSilent = false)
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            _drainedSignal.Reset();
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        _packets.Enqueue(new FakePacket(payload, frameCount, isSilent, ErrorToThrow: null));
        _sampleReadyEvent?.Set();
    }

    public void EnqueueError(Exception exception)
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            _drainedSignal.Reset();
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        _packets.Enqueue(new FakePacket([], 0, false, exception));
        _sampleReadyEvent?.Set();
    }

    public bool WaitUntilDrained(int timeoutMs = 5000)
    {
        if (IsDisposed)
        {
            return true;
        }

        try
        {
            return _drainedSignal.Wait(timeoutMs);
        }
        catch (ObjectDisposedException)
        {
            return true;
        }
    }

    public uint GetNextPacketSize()
    {
        if (NextPacketException is not null)
        {
            throw NextPacketException;
        }

        if (_packets.TryPeek(out FakePacket? packet))
        {
            if (packet.ErrorToThrow is not null)
            {
                throw packet.ErrorToThrow;
            }

            return (uint)Math.Max(1, packet.FrameCount);
        }

        _drainedSignal.Set();
        return 0;
    }

    public bool ReadNextPacket(AudioPacketConsumer consumer)
    {
        if (!_packets.TryDequeue(out FakePacket? packet))
        {
            _drainedSignal.Set();
            return false;
        }

        if (packet.ErrorToThrow is not null)
        {
            if (_packets.IsEmpty)
            {
                _drainedSignal.Set();
            }

            throw packet.ErrorToThrow;
        }

        consumer(packet.Payload, packet.FrameCount, packet.IsSilent);
        if (_packets.IsEmpty)
        {
            _drainedSignal.Set();
        }

        return true;
    }

    public void Dispose()
    {
        IsDisposed = true;
        _drainedSignal.Set();
        _drainedSignal.Dispose();
    }

    private sealed record FakePacket(byte[] Payload, int FrameCount, bool IsSilent, Exception? ErrorToThrow);
}

internal static class FakeAudioSignalBuilder
{
    public static byte[] BuildSineFloat32(int sampleRate, int channels, double seconds, float amplitude = 0.5f, double frequencyHz = 440.0)
    {
        int frameCount = (int)Math.Round(sampleRate * seconds);
        float[] interleaved = new float[frameCount * channels];
        for (int f = 0; f < frameCount; f++)
        {
            float sample = amplitude * MathF.Sin((float)(2.0 * Math.PI * frequencyHz * f / sampleRate));
            for (int c = 0; c < channels; c++)
            {
                interleaved[(f * channels) + c] = sample;
            }
        }

        return MemoryMarshal.AsBytes(interleaved.AsSpan()).ToArray();
    }

    public static byte[] BuildSineInt16(int sampleRate, int channels, double seconds, short amplitude = 16_000, double frequencyHz = 440.0)
    {
        int frameCount = (int)Math.Round(sampleRate * seconds);
        short[] interleaved = new short[frameCount * channels];
        for (int f = 0; f < frameCount; f++)
        {
            short sample = (short)(amplitude * Math.Sin(2.0 * Math.PI * frequencyHz * f / sampleRate));
            for (int c = 0; c < channels; c++)
            {
                interleaved[(f * channels) + c] = sample;
            }
        }

        return MemoryMarshal.AsBytes(interleaved.AsSpan()).ToArray();
    }
}
