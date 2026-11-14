using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Svaram.Core.Audio;
using Svaram.Core.Services;
using Windows.Win32;

namespace Svaram.Platform.Audio;

[SupportedOSPlatform("windows10.0.19041.0")]
public sealed class WasapiRecorder : IAudioCaptureService, IDisposable
{
    private const int AudclntEBusyOrInvalidated = unchecked((int)0x88890004);
    private const int AudclntSBufferEmpty = 0x08890001;
    private const int AudclntStreamFlagsEventCallback = 0x00040000;
    private const int AudclntBufferFlagsSilent = 0x2;
    private const int AudclntShareModeShared = 0;
    private const int ECapture = 1;
    private const int ERoleConsole = 0;
    private const int ClsctxAll = 23;
    private const ushort WaveFormatPcm = 1;
    private const ushort WaveFormatIeeeFloat = 3;
    private const ushort WaveFormatExtensible = 0xFFFE;

    private static readonly Guid ClsidMMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IidIAudioClient = new("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
    private static readonly Guid IidIAudioCaptureClient = new("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
    private static readonly Guid KsSubTypeIeeeFloat = new("00000003-0000-0010-8000-00aa00389b71");
    private static readonly Guid KsSubTypePcm = new("00000001-0000-0010-8000-00aa00389b71");

    private readonly Lock _bufferLock = new();
    private readonly List<short> _capturedSamples16k = [];
    private readonly double[] _waveformBars = new double[14];
    private readonly string _soundsDir;

    private Thread? _captureThread;
    private CancellationTokenSource? _captureCts;
    private DateTimeOffset _recordingStartedAt;
    private DateTimeOffset _lastAudibleAt;
    private int _audibleWindowCount;
    private bool _silenceTimeoutFired;
    private volatile bool _isRecording;

    public WasapiRecorder(string? soundsDirectory = null)
    {
        _soundsDir = string.IsNullOrWhiteSpace(soundsDirectory)
            ? Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds")
            : soundsDirectory;
        Array.Fill(_waveformBars, 0.10);
    }

    public bool IsRecording => _isRecording;

    public bool MicPermissionGranted => CheckWindowsMicrophonePrivacyConsent();

    public bool HasInputDevice =>
        !RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || PInvoke.waveInGetNumDevs() > 0;

    public IReadOnlyList<double> WaveformLevels
    {
        get
        {
            lock (_bufferLock)
            {
                return _waveformBars.ToArray();
            }
        }
    }

    public event Action<IReadOnlyList<double>>? WaveformUpdated;
    public event Action? SilenceTimeout;
    public event Action<string>? RecordingInterrupted;

    public Task<bool> RequestMicrophonePermissionAsync(CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.FromResult(CheckWindowsMicrophonePrivacyConsent() && HasInputDevice);
    }

    public void StartRecording()
    {
        if (_isRecording)
        {
            return;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && !HasInputDevice)
        {
            throw new InvalidOperationException("No microphone input device was detected.");
        }

        lock (_bufferLock)
        {
            _capturedSamples16k.Clear();
            Array.Fill(_waveformBars, 0.10);
            _audibleWindowCount = 0;
            _silenceTimeoutFired = false;
            _recordingStartedAt = DateTimeOffset.UtcNow;
            _lastAudibleAt = _recordingStartedAt;
        }

        _captureCts?.Dispose();
        _captureCts = new CancellationTokenSource();
        _isRecording = true;

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        using ManualResetEventSlim initReady = new(false);
        Exception? startupError = null;

        _captureThread = new Thread(() => CaptureLoopEntry(initReady, ref startupError, _captureCts.Token))
        {
            IsBackground = true,
            Name = "Svaram-WASAPI-Capture",
            Priority = ThreadPriority.Highest
        };
        _captureThread.SetApartmentState(ApartmentState.MTA);
        _captureThread.Start();

        initReady.Wait(TimeSpan.FromSeconds(2));
        if (startupError != null)
        {
            _isRecording = false;
            throw startupError;
        }

        PlayWaveFile("start.wav");
    }

    public CapturedAudioData? StopRecording()
    {
        if (!_isRecording)
        {
            return null;
        }

        _isRecording = false;
        _captureCts?.Cancel();
        _captureThread?.Join(TimeSpan.FromMilliseconds(450));
        _captureThread = null;

        short[] samples;
        double elapsed;
        bool speechDetected;
        lock (_bufferLock)
        {
            samples = _capturedSamples16k.ToArray();
            _capturedSamples16k.Clear();
            elapsed = Math.Max(
                (DateTimeOffset.UtcNow - _recordingStartedAt).TotalSeconds,
                AudioBufferAnalyzer.PcmDurationSeconds(samples.Length, AudioBufferAnalyzer.TargetSampleRate, 1));
            speechDetected = _audibleWindowCount >= 3 || AudioBufferAnalyzer.HasAudibleSpeech(samples);
        }

        return new CapturedAudioData(
            Pcm16Samples: samples,
            SampleRate: AudioBufferAnalyzer.TargetSampleRate,
            DurationSeconds: elapsed,
            HasDetectedSpeech: speechDetected);
    }

    public void CancelRecording(bool playAbortSound = false)
    {
        bool wasRecording = _isRecording;
        _isRecording = false;
        _captureCts?.Cancel();
        _captureThread?.Join(TimeSpan.FromMilliseconds(300));
        _captureThread = null;

        lock (_bufferLock)
        {
            _capturedSamples16k.Clear();
            Array.Fill(_waveformBars, 0.10);
        }

        if (wasRecording && playAbortSound)
        {
            PlayAbortSound();
        }
    }

    public void PlayCompletionSound() => PlayWaveFile("stop.wav");
    public void PlayAbortSound() => PlayWaveFile("cancel.wav");

    public static double ComputeRmsNormalized(ReadOnlySpan<short> samples) =>
        AudioBufferAnalyzer.ComputeRollingWaveformLevel(samples);

    /// <summary>
    /// Converts raw WASAPI frames (32-bit IEEE float or 16-bit PCM, any channel count) to mono 16kHz PCM16.
    /// Extracted pure helper for deterministic cross-platform testing.
    /// </summary>
    public static short[] ConvertWasapiFramesToMono16k(
        ReadOnlySpan<byte> rawBytes,
        int frames,
        int channels,
        int sampleRate,
        bool isIeeeFloat,
        int bitsPerSample)
    {
        if (frames <= 0 || channels <= 0 || sampleRate <= 0)
        {
            return [];
        }

        int totalSamples = frames * channels;
        short[] interleavedPcm = new short[totalSamples];

        if (isIeeeFloat && bitsPerSample == 32)
        {
            int availableFloats = Math.Min(totalSamples, rawBytes.Length / 4);
            ReadOnlySpan<float> floats = MemoryMarshal.Cast<byte, float>(rawBytes[..(availableFloats * 4)]);
            for (int i = 0; i < availableFloats; i++)
            {
                float clamped = Math.Clamp(floats[i], -1.0f, 1.0f);
                interleavedPcm[i] = (short)Math.Round(clamped * 32767.0f);
            }
        }
        else if (bitsPerSample == 16)
        {
            int availableShorts = Math.Min(totalSamples, rawBytes.Length / 2);
            ReadOnlySpan<short> pcm = MemoryMarshal.Cast<byte, short>(rawBytes[..(availableShorts * 2)]);
            pcm.CopyTo(interleavedPcm);
        }
        else
        {
            return [];
        }

        return OpusOggEncoder.ResampleTo16kMono(interleavedPcm, sampleRate, channels);
    }

    private void CaptureLoopEntry(ManualResetEventSlim initReady, ref Exception? startupError, CancellationToken token)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;
        IAudioClient? audioClient = null;
        IAudioCaptureClient? captureClient = null;
        nint mixFormatPtr = 0;
        nint waitEventHandle = 0;

        try
        {
            Type? enumType = Type.GetTypeFromCLSID(ClsidMMDeviceEnumerator, throwOnError: false);
            if (enumType == null)
            {
                startupError = new PlatformNotSupportedException("MMDeviceEnumerator COM class is unavailable.");
                initReady.Set();
                return;
            }

            enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumType)!;
            Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(ECapture, ERoleConsole, out device));

            Guid iidClient = IidIAudioClient;
            Marshal.ThrowExceptionForHR(device.Activate(ref iidClient, ClsctxAll, 0, out object clientObj));
            audioClient = (IAudioClient)clientObj;

            Marshal.ThrowExceptionForHR(audioClient.GetMixFormat(out mixFormatPtr));
            WaveFormatInfo fmt = ParseWaveFormat(mixFormatPtr);

            // Request 200 ms shared-mode event-driven ring buffer
            long bufferDuration100Ns = 2_000_000;
            Guid emptySession = Guid.Empty;
            int initHr = audioClient.Initialize(
                AudclntShareModeShared,
                AudclntStreamFlagsEventCallback,
                bufferDuration100Ns,
                0,
                mixFormatPtr,
                ref emptySession);
            Marshal.ThrowExceptionForHR(initHr);

            waitEventHandle = CreateEventW(0, false, false, null);
            if (waitEventHandle == 0)
            {
                throw new InvalidOperationException("Failed to create WASAPI capture event handle.");
            }
            Marshal.ThrowExceptionForHR(audioClient.SetEventHandle(waitEventHandle));

            Guid iidCap = IidIAudioCaptureClient;
            Marshal.ThrowExceptionForHR(audioClient.GetService(ref iidCap, out object capObj));
            captureClient = (IAudioCaptureClient)capObj;

            Marshal.ThrowExceptionForHR(audioClient.Start());
            initReady.Set();

            DateTimeOffset lastMeterEmit = DateTimeOffset.UtcNow;

            while (!token.IsCancellationRequested)
            {
                uint waitRes = WaitForSingleObject(waitEventHandle, 100);
                _ = waitRes;

                DrainCapturePackets(captureClient, fmt, ref lastMeterEmit);
                CheckSilenceTimeout();
            }

            // Drain post-roll tail cleanly before stopping
            DrainCapturePackets(captureClient, fmt, ref lastMeterEmit);
            audioClient.Stop();
        }
        catch (Exception ex) when (!initReady.IsSet)
        {
            startupError = ex;
            initReady.Set();
        }
        catch (COMException comEx) when (comEx.HResult == AudclntEBusyOrInvalidated)
        {
            _isRecording = false;
            RecordingInterrupted?.Invoke("Microphone disconnected");
        }
        catch (Exception ex)
        {
            if (_isRecording)
            {
                _isRecording = false;
                RecordingInterrupted?.Invoke(ex.Message);
            }
        }
        finally
        {
            if (waitEventHandle != 0) CloseHandle(waitEventHandle);
            if (mixFormatPtr != 0) Marshal.FreeCoTaskMem(mixFormatPtr);
            if (captureClient != null) Marshal.ReleaseComObject(captureClient);
            if (audioClient != null) Marshal.ReleaseComObject(audioClient);
            if (device != null) Marshal.ReleaseComObject(device);
            if (enumerator != null) Marshal.ReleaseComObject(enumerator);
        }
    }

    private unsafe void DrainCapturePackets(IAudioCaptureClient captureClient, WaveFormatInfo fmt, ref DateTimeOffset lastMeterEmit)
    {
        while (captureClient.GetNextPacketSize(out uint packetFrames) == 0 && packetFrames > 0)
        {
            int hr = captureClient.GetBuffer(
                out nint pData,
                out uint numFrames,
                out uint flags,
                out _,
                out _);

            if (hr == AudclntSBufferEmpty || numFrames == 0)
            {
                break;
            }
            if (hr == AudclntEBusyOrInvalidated)
            {
                throw new COMException("Audio device invalidated", hr);
            }
            Marshal.ThrowExceptionForHR(hr);

            try
            {
                short[] chunk16k;
                if ((flags & AudclntBufferFlagsSilent) != 0)
                {
                    int silentOut = (int)Math.Max(1, Math.Round(numFrames * (double)AudioBufferAnalyzer.TargetSampleRate / fmt.SampleRate));
                    chunk16k = new short[silentOut];
                }
                else
                {
                    int byteCount = (int)numFrames * fmt.BlockAlign;
                    ReadOnlySpan<byte> raw = new((void*)pData, byteCount);
                    chunk16k = ConvertWasapiFramesToMono16k(
                        raw,
                        (int)numFrames,
                        fmt.Channels,
                        fmt.SampleRate,
                        fmt.IsIeeeFloat,
                        fmt.BitsPerSample);
                }

                if (chunk16k.Length > 0)
                {
                    double level = AudioBufferAnalyzer.ComputeRollingWaveformLevel(chunk16k);
                    bool chunkHasSpeech = AudioBufferAnalyzer.HasAudibleSpeech(chunk16k, AudioBufferAnalyzer.TargetSampleRate);
                    if (!chunkHasSpeech)
                    {
                        // Also check fast window energy for single chunk updates
                        int peak = 0;
                        double sumSq = 0;
                        for (int i = 0; i < chunk16k.Length; i++)
                        {
                            int abs = chunk16k[i] == short.MinValue ? short.MaxValue : Math.Abs((int)chunk16k[i]);
                            if (abs > peak) peak = abs;
                            sumSq += (double)chunk16k[i] * chunk16k[i];
                        }
                        double rms = Math.Sqrt(sumSq / chunk16k.Length);
                        chunkHasSpeech = rms > 350.0 && peak >= 1200;
                    }

                    double[]? snapshotBars = null;
                    lock (_bufferLock)
                    {
                        _capturedSamples16k.AddRange(chunk16k);
                        if (chunkHasSpeech)
                        {
                            _audibleWindowCount++;
                            _lastAudibleAt = DateTimeOffset.UtcNow;
                        }

                        // Shift rolling 14-bar visualizer
                        Array.Copy(_waveformBars, 1, _waveformBars, 0, _waveformBars.Length - 1);
                        _waveformBars[^1] = level;

                        DateTimeOffset now = DateTimeOffset.UtcNow;
                        if ((now - lastMeterEmit).TotalMilliseconds >= 33)
                        {
                            lastMeterEmit = now;
                            snapshotBars = _waveformBars.ToArray();
                        }
                    }

                    if (snapshotBars != null)
                    {
                        WaveformUpdated?.Invoke(snapshotBars);
                    }
                }
            }
            finally
            {
                captureClient.ReleaseBuffer(numFrames);
            }
        }
    }

    private void CheckSilenceTimeout()
    {
        bool shouldFire = false;
        lock (_bufferLock)
        {
            if (!_silenceTimeoutFired && _isRecording)
            {
                TimeSpan silentElapsed = DateTimeOffset.UtcNow - _lastAudibleAt;
                if (silentElapsed.TotalSeconds >= AudioBufferAnalyzer.NoSpeechTimeoutSeconds && _audibleWindowCount < 3)
                {
                    _silenceTimeoutFired = true;
                    shouldFire = true;
                }
            }
        }

        if (shouldFire)
        {
            SilenceTimeout?.Invoke();
        }
    }

    private static bool CheckWindowsMicrophonePrivacyConsent()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return true;
        }

        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone");
            string? value = key?.GetValue("Value") as string;
            if (string.Equals(value, "Deny", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        catch
        {
            // Default allow when registry key is absent
        }
        return true;
    }

    private void PlayWaveFile(string fileName)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        string path = Path.Combine(_soundsDir, fileName);
        if (File.Exists(path))
        {
            PlaySoundW(path, 0, 0x00020000 | 0x0001 | 0x0002); // SND_FILENAME | SND_ASYNC | SND_NODEFAULT
        }
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySoundW(string pszSound, nint hmod, uint fdwSound);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateEventW(nint lpEventAttributes, [MarshalAs(UnmanagedType.Bool)] bool bManualReset, [MarshalAs(UnmanagedType.Bool)] bool bInitialState, string? lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(nint hHandle, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint hObject);

    private static WaveFormatInfo ParseWaveFormat(nint pFormat)
    {
        ushort formatTag = (ushort)Marshal.ReadInt16(pFormat, 0);
        ushort channels = (ushort)Marshal.ReadInt16(pFormat, 2);
        int sampleRate = Marshal.ReadInt32(pFormat, 4);
        ushort blockAlign = (ushort)Marshal.ReadInt16(pFormat, 12);
        ushort bitsPerSample = (ushort)Marshal.ReadInt16(pFormat, 14);

        bool isFloat = formatTag == WaveFormatIeeeFloat;
        if (formatTag == WaveFormatExtensible)
        {
            ushort validBits = (ushort)Marshal.ReadInt16(pFormat, 18);
            if (validBits > 0) bitsPerSample = validBits;
            byte[] guidBytes = new byte[16];
            Marshal.Copy(pFormat + 24, guidBytes, 0, 16);
            Guid subFormat = new(guidBytes);
            isFloat = subFormat == KsSubTypeIeeeFloat;
            if (!isFloat && subFormat != KsSubTypePcm)
            {
                isFloat = bitsPerSample == 32;
            }
        }
        else if (formatTag != WaveFormatPcm && formatTag != WaveFormatIeeeFloat)
        {
            isFloat = bitsPerSample == 32;
        }

        return new WaveFormatInfo(sampleRate, channels, blockAlign, bitsPerSample, isFloat);
    }

    public void Dispose()
    {
        CancelRecording(playAbortSound: false);
        _captureCts?.Dispose();
        GC.SuppressFinalize(this);
    }

    private readonly record struct WaveFormatInfo(
        int SampleRate,
        int Channels,
        int BlockAlign,
        int BitsPerSample,
        bool IsIeeeFloat);

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int dwStateMask, out nint ppDevices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, nint pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, int streamFlags, long hnsBufferDuration, long hnsPeriodicity, nint pFormat, ref Guid audioSessionGuid);
        [PreserveSig] int GetBufferSize(out uint pNumBufferFrames);
        [PreserveSig] int GetStreamLatency(out long phnsLatency);
        [PreserveSig] int GetCurrentPadding(out uint pNumPaddingFrames);
        [PreserveSig] int IsFormatSupported(int shareMode, nint pFormat, out nint ppClosestMatch);
        [PreserveSig] int GetMixFormat(out nint ppDeviceFormat);
        [PreserveSig] int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(nint eventHandle);
        [PreserveSig] int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out nint ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
        [PreserveSig] int ReleaseBuffer(uint numFramesRead);
        [PreserveSig] int GetNextPacketSize(out uint pNumFramesInNextPacket);
    }
}
