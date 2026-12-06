using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;
using Windows.Win32.System.Com;

namespace Svaram.Platform;

[SupportedOSPlatform("windows6.0.6000")]
internal static class ComAudioHelpers
{
    public static IDisposable? TryEnterProAudioMmcss()
    {
        uint taskIndex = 0;
        AvRevertMmThreadCharacteristicsSafeHandle handle = PInvoke.AvSetMmThreadCharacteristics("Pro Audio", ref taskIndex);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }

        return handle;
    }

    public static void ReleaseComObject<T>(ref T? instance)
        where T : class
    {
        T? current = Interlocked.Exchange(ref instance, null);
        if (current is not null && Marshal.IsComObject(current))
        {
            Marshal.ReleaseComObject(current);
        }
    }

    public static unsafe T WrapComPointer<T>(void* ptr, string errorMessage)
        where T : class
    {
        if (ptr is null)
        {
            throw new InvalidOperationException(errorMessage);
        }

        try
        {
            object comObj = Marshal.GetObjectForIUnknown((nint)ptr);
            if (comObj is T typed)
            {
                return typed;
            }

            if (Marshal.IsComObject(comObj))
            {
                Marshal.ReleaseComObject(comObj);
            }

            throw new InvalidCastException(errorMessage);
        }
        finally
        {
            Marshal.Release((nint)ptr);
        }
    }
}

[SupportedOSPlatform("windows6.0.6000")]
internal sealed class ComAudioEndpointEnumerator : IAudioEndpointEnumerator
{
    private IMMDeviceEnumerator? _enumerator;

    public ComAudioEndpointEnumerator()
    {
        HRESULT hr = PInvoke.CoCreateInstance(
            typeof(MMDeviceEnumerator).GUID,
            null,
            CLSCTX.CLSCTX_ALL,
            out IMMDeviceEnumerator enumerator);
        hr.ThrowOnFailure();
        _enumerator = enumerator;
    }

    public IAudioEndpoint GetDefaultAudioEndpoint(AudioEndpointFlow flow, AudioEndpointRole role)
    {
        IMMDeviceEnumerator enumerator = _enumerator ?? throw new ObjectDisposedException(nameof(ComAudioEndpointEnumerator));
        enumerator.GetDefaultAudioEndpoint((EDataFlow)(int)flow, (ERole)(int)role, out IMMDevice device);
        return new ComAudioEndpoint(device);
    }

    public IDisposable RegisterEndpointNotificationCallback(IAudioEndpointNotificationSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        IMMDeviceEnumerator enumerator = _enumerator ?? throw new ObjectDisposedException(nameof(ComAudioEndpointEnumerator));
        ComAudioNotificationClient client = new(sink);
        enumerator.RegisterEndpointNotificationCallback(client);
        return new NotificationRegistration(enumerator, client);
    }

    public void Dispose()
    {
        ComAudioHelpers.ReleaseComObject(ref _enumerator);
    }

    [SupportedOSPlatform("windows6.0.6000")]
    private sealed class NotificationRegistration(IMMDeviceEnumerator enumerator, ComAudioNotificationClient client) : IDisposable
    {
        private IMMDeviceEnumerator? _enumerator = enumerator;
        private ComAudioNotificationClient? _client = client;

        public void Dispose()
        {
            IMMDeviceEnumerator? enumerator = Interlocked.Exchange(ref _enumerator, null);
            ComAudioNotificationClient? client = Interlocked.Exchange(ref _client, null);
            if (enumerator is null || client is null)
            {
                return;
            }

            try
            {
                enumerator.UnregisterEndpointNotificationCallback(client);
            }
            catch (COMException)
            {
            }
            catch (InvalidComObjectException)
            {
            }
        }
    }
}

[SupportedOSPlatform("windows6.0.6000")]
internal sealed class ComAudioEndpoint : IAudioEndpoint
{
    private IMMDevice? _device;
    private string? _cachedId;

    public ComAudioEndpoint(IMMDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
    }

    public string Id => _cachedId ??= ReadId();

    public IAudioClientSession ActivateAudioClient()
    {
        IMMDevice device = _device ?? throw new ObjectDisposedException(nameof(ComAudioEndpoint));
        device.Activate(typeof(IAudioClient).GUID, CLSCTX.CLSCTX_ALL, null, out object ppInterface);
        if (ppInterface is IAudioClient audioClient)
        {
            return new ComAudioClientSession(audioClient);
        }

        if (Marshal.IsComObject(ppInterface))
        {
            Marshal.ReleaseComObject(ppInterface);
        }

        throw new InvalidCastException("Activated COM object does not implement IAudioClient.");
    }

    public void Dispose()
    {
        ComAudioHelpers.ReleaseComObject(ref _device);
    }

    private unsafe string ReadId()
    {
        IMMDevice device = _device ?? throw new ObjectDisposedException(nameof(ComAudioEndpoint));
        PWSTR idPtr = default;
        try
        {
            device.GetId(out idPtr);
            return idPtr.Value is null ? string.Empty : idPtr.ToString();
        }
        finally
        {
            if (idPtr.Value is not null)
            {
                PInvoke.CoTaskMemFree(idPtr.Value);
            }
        }
    }
}

[SupportedOSPlatform("windows6.0.6000")]
internal sealed class ComAudioClientSession : IAudioClientSession
{
    private IAudioClient? _client;
    private int _blockAlign;

    public ComAudioClientSession(IAudioClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    public unsafe AudioMixFormat GetMixFormat()
    {
        IAudioClient client = _client ?? throw new ObjectDisposedException(nameof(ComAudioClientSession));
        WAVEFORMATEX* pFormat = null;
        try
        {
            client.GetMixFormat(out pFormat);
            AudioMixFormat parsed = WasapiMixFormatParser.Parse(pFormat);
            _blockAlign = parsed.BlockAlign;
            return parsed;
        }
        finally
        {
            if (pFormat is not null)
            {
                PInvoke.CoTaskMemFree(pFormat);
            }
        }
    }

    public long GetDefaultDevicePeriodHns()
    {
        IAudioClient client = _client ?? throw new ObjectDisposedException(nameof(ComAudioClientSession));
        client.GetDevicePeriod(out long defaultPeriodHns, out _);
        return defaultPeriodHns;
    }

    public unsafe void InitializeSharedEventDriven(AudioMixFormat mixFormat, long bufferDurationHns)
    {
        IAudioClient client = _client ?? throw new ObjectDisposedException(nameof(ComAudioClientSession));
        _blockAlign = mixFormat.BlockAlign;

        WAVEFORMATEX* pFormat = null;
        try
        {
            client.GetMixFormat(out pFormat);
            client.Initialize(
                AUDCLNT_SHAREMODE.AUDCLNT_SHAREMODE_SHARED,
                PInvoke.AUDCLNT_STREAMFLAGS_EVENTCALLBACK,
                bufferDurationHns,
                0,
                pFormat,
                null);
        }
        finally
        {
            if (pFormat is not null)
            {
                PInvoke.CoTaskMemFree(pFormat);
            }
        }
    }

    public void SetEventHandle(WaitHandle sampleReadyEvent)
    {
        ArgumentNullException.ThrowIfNull(sampleReadyEvent);
        IAudioClient client = _client ?? throw new ObjectDisposedException(nameof(ComAudioClientSession));
        client.SetEventHandle(sampleReadyEvent.SafeWaitHandle);
    }

    public unsafe IAudioCaptureClientSession GetCaptureClient()
    {
        IAudioClient client = _client ?? throw new ObjectDisposedException(nameof(ComAudioClientSession));
        Guid captureClientIid = typeof(IAudioCaptureClient).GUID;
        client.GetService(&captureClientIid, out void* pCaptureClient);
        IAudioCaptureClient captureClient = ComAudioHelpers.WrapComPointer<IAudioCaptureClient>(
            pCaptureClient,
            "Activated WASAPI service does not implement IAudioCaptureClient.");
        return new ComAudioCaptureClientSession(captureClient, _blockAlign);
    }

    public void Start()
    {
        IAudioClient client = _client ?? throw new ObjectDisposedException(nameof(ComAudioClientSession));
        client.Start();
    }

    public void Stop()
    {
        IAudioClient? client = _client;
        client?.Stop();
    }

    public void Dispose()
    {
        ComAudioHelpers.ReleaseComObject(ref _client);
    }
}

[SupportedOSPlatform("windows6.0.6000")]
internal sealed class ComAudioCaptureClientSession : IAudioCaptureClientSession
{
    private IAudioCaptureClient? _captureClient;
    private readonly int _blockAlign;

    public ComAudioCaptureClientSession(IAudioCaptureClient captureClient, int blockAlign)
    {
        _captureClient = captureClient ?? throw new ArgumentNullException(nameof(captureClient));
        _blockAlign = blockAlign;
    }

    public uint GetNextPacketSize()
    {
        IAudioCaptureClient captureClient = _captureClient ?? throw new ObjectDisposedException(nameof(ComAudioCaptureClientSession));
        captureClient.GetNextPacketSize(out uint frames);
        return frames;
    }

    public unsafe bool ReadNextPacket(AudioPacketConsumer consumer)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        IAudioCaptureClient captureClient = _captureClient ?? throw new ObjectDisposedException(nameof(ComAudioCaptureClientSession));

        byte* pData = null;
        captureClient.GetBuffer(&pData, out uint numFrames, out uint dwFlags, null, null);
        if (numFrames == 0)
        {
            return false;
        }

        try
        {
            bool isSilent = (dwFlags & (uint)_AUDCLNT_BUFFERFLAGS.AUDCLNT_BUFFERFLAGS_SILENT) != 0;
            ReadOnlySpan<byte> payload = isSilent || pData is null
                ? ReadOnlySpan<byte>.Empty
                : new ReadOnlySpan<byte>(pData, checked((int)numFrames * _blockAlign));
            consumer(payload, checked((int)numFrames), isSilent);
            return true;
        }
        finally
        {
            captureClient.ReleaseBuffer(numFrames);
        }
    }

    public void Dispose()
    {
        ComAudioHelpers.ReleaseComObject(ref _captureClient);
    }
}

[SupportedOSPlatform("windows6.0.6000")]
internal sealed class ComAudioNotificationClient(IAudioEndpointNotificationSink sink) : IMMNotificationClient
{
    private readonly IAudioEndpointNotificationSink _sink = sink;

    public unsafe void OnDeviceStateChanged(PCWSTR pwstrDeviceId, DEVICE_STATE dwNewState)
    {
        string deviceId = pwstrDeviceId.Value is null ? string.Empty : pwstrDeviceId.ToString();
        _sink.OnDeviceStateChanged(deviceId, (AudioEndpointState)(uint)dwNewState);
    }

    public void OnDeviceAdded(PCWSTR pwstrDeviceId)
    {
    }

    public unsafe void OnDeviceRemoved(PCWSTR pwstrDeviceId)
    {
        string deviceId = pwstrDeviceId.Value is null ? string.Empty : pwstrDeviceId.ToString();
        _sink.OnDeviceRemoved(deviceId);
    }

    public unsafe void OnDefaultDeviceChanged(EDataFlow flow, ERole role, PCWSTR pwstrDefaultDeviceId)
    {
        string? defaultDeviceId = pwstrDefaultDeviceId.Value is null ? null : pwstrDefaultDeviceId.ToString();
        _sink.OnDefaultDeviceChanged((AudioEndpointFlow)(int)flow, (AudioEndpointRole)(int)role, defaultDeviceId);
    }

    public void OnPropertyValueChanged(PCWSTR pwstrDeviceId, PROPERTYKEY key)
    {
    }
}
