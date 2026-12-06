using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Svaram.Core.Services;
using Svaram.Win32.Storage;

namespace Svaram.Win32.Audio;

/// <summary>
/// Event-driven WASAPI audio capture pipeline with real-time device disconnect monitoring,
/// 30 Hz RMS waveform metering, silence VAD guarding, trailing padding, and 24 kbps Ogg/Opus compression.
/// </summary>
public sealed class WasapiOpusAudioService : IAudioCaptureService, IMMNotificationClient
{
    private readonly object _lock = new();
    private WasapiCapture? _capture;
    private MMDeviceEnumerator? _enumerator;
    private MemoryStream? _pcm16Stream;
    private BufferedWaveProvider? _resampleSource;
    private IWaveProvider? _pcm16Converter;
    private WaveFormat? _captureFormat;
    private ManualResetEventSlim? _captureStoppedSignal;
    private readonly byte[] _resampleScratch = new byte[16384];
    private PeriodicTimer? _meterTimer;
    private CancellationTokenSource? _meterCts;

    private DateTimeOffset _startTime;
    private double _recordingDuration;
    private int _lastEmittedSecond = -1;
    private volatile bool _isRecording;
    private bool _hasDetectedSpeech;
    private int _consecutiveSpeechFrames;
    private double _maxPeakDb = -160.0;
    private double _maxAvgDb = -160.0;
    private double _latestRawLevel = 0.12;
    private double _latestAvgDb = -160.0;
    private double _latestPeakDb = -160.0;
    private readonly double[] _waveformLevels = [0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12, 0.12];
    private const int MaxPcmBytesCap = 10 * 60 * AudioWavProcessor.TargetSampleRate * (AudioWavProcessor.BitsPerSample / 8);

    private static readonly GCHandle StartCueHandle = PinnedCue(880, 0.055, 0.12);
    private static readonly GCHandle DoneCueHandle = PinnedCue(1046, 0.050, 0.10);
    private static readonly GCHandle AbortCueHandle = PinnedCue(392, 0.060, 0.12);

    public bool IsRecording => _isRecording;
    public double RecordingDurationSeconds => _recordingDuration;
    public bool MicPermissionGranted { get; private set; } = true;
    public bool HasCaptureDevice { get; private set; }
    public string DefaultDeviceName { get; private set; } = "No Capture Device";
    public double[] WaveformLevels
    {
        get { lock (_lock) return [.. _waveformLevels]; }
    }

    public event Action<double[]>? WaveformUpdated;
    public event Action<double>? DurationUpdated;
    public event Action<bool>? RecordingStateChanged;
    public event Action? SilenceTimeoutReached;
    public event Action<string>? DeviceStateChanged;

    public WasapiOpusAudioService(bool monitorDevices = true)
    {
        if (monitorDevices)
        {
            InitializeDeviceMonitor();
            RefreshPermissionAndDeviceStatus();
        }
    }

    private void InitializeDeviceMonitor()
    {
        try
        {
            _enumerator = new MMDeviceEnumerator();
            _enumerator.RegisterEndpointNotificationCallback(this);
        }
        catch (Exception ex)
        {
            AppLogger.Warn("Audio", $"Endpoint monitor unavailable: {ex.Message}");
        }
    }

    public void RefreshPermissionAndDeviceStatus()
    {
        bool privacyAllowed = QueryWindowsMicrophonePrivacy();
        bool hasDevice = false;
        string deviceName = "No Microphone Detected";

        try
        {
            using var enumerator = new MMDeviceEnumerator();
            MMDeviceCollection devices = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
            hasDevice = devices.Count > 0;
            if (hasDevice)
            {
                using MMDevice? defaultCap = TryGetDefaultCaptureEndpoint(enumerator, devices);
                if (defaultCap != null)
                {
                    deviceName = defaultCap.FriendlyName;
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Warn("Audio", $"Device query failed: {ex.Message}");
        }

        HasCaptureDevice = hasDevice;
        DefaultDeviceName = deviceName;
        MicPermissionGranted = privacyAllowed && hasDevice;
    }

    private static MMDevice? TryGetDefaultCaptureEndpoint(MMDeviceEnumerator enumerator, MMDeviceCollection activeDevices)
    {
        foreach (Role role in new[] { Role.Multimedia, Role.Communications, Role.Console })
        {
            try
            {
                return enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, role);
            }
            catch { }
        }
        return activeDevices.Count > 0 ? activeDevices[0] : null;
    }

    public Task<bool> RequestMicrophonePermissionAsync()
    {
        RefreshPermissionAndDeviceStatus();
        if (!MicPermissionGranted)
        {
            OpenMicrophonePrivacySettings();
        }
        return Task.FromResult(MicPermissionGranted);
    }

    public void OpenMicrophonePrivacySettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:privacy-microphone") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLogger.Warn("Audio", $"Unable to open Microphone Privacy settings: {ex.Message}");
        }
    }

    public void StartRecording()
    {
        StopCaptureInternal(disposeOnly: true);
        RefreshPermissionAndDeviceStatus();

        if (!QueryWindowsMicrophonePrivacy())
        {
            throw new InvalidOperationException("Microphone access is turned off in Windows Privacy settings.");
        }
        if (!HasCaptureDevice)
        {
            throw new InvalidOperationException("No active microphone input device was found.");
        }

        lock (_lock)
        {
            _pcm16Stream = new MemoryStream(64 * 1024);
            _hasDetectedSpeech = false;
            _consecutiveSpeechFrames = 0;
            _lastEmittedSecond = -1;
            _maxPeakDb = -160.0;
            _maxAvgDb = -160.0;
            _latestRawLevel = 0.12;
            _latestAvgDb = -160.0;
            _latestPeakDb = -160.0;
            Array.Fill(_waveformLevels, 0.12);

            using var enumerator = new MMDeviceEnumerator();
            MMDeviceCollection devices = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
            using MMDevice? defaultMic = TryGetDefaultCaptureEndpoint(enumerator, devices);
            if (defaultMic == null)
            {
                throw new InvalidOperationException("No active microphone input device was found.");
            }
            DefaultDeviceName = defaultMic.FriendlyName;

            var capture = new WasapiCapture(defaultMic, useEventSync: true, audioBufferMillisecondsLength: 50)
            {
                ShareMode = AudioClientShareMode.Shared
            };

            WaveFormat devFormat = capture.WaveFormat;
            ConfigureSessionResampler(devFormat);

            var stoppedSignal = new ManualResetEventSlim(false);
            _captureStoppedSignal = stoppedSignal;
            capture.DataAvailable += (_, e) => OnWasapiDataAvailable(e.Buffer, e.BytesRecorded);
            capture.RecordingStopped += (_, e) =>
            {
                stoppedSignal.Set();
                if (e.Exception != null)
                {
                    AppLogger.Warn("Audio", $"WASAPI stopped with exception: {e.Exception.Message}");
                    DeviceStateChanged?.Invoke($"Microphone disconnected: {e.Exception.Message}");
                }
            };

            _capture = capture;
            _startTime = DateTimeOffset.UtcNow;
            _recordingDuration = 0;
            _isRecording = true;

            capture.StartRecording();
        }

        PlayCue(StartCueHandle);
        RecordingStateChanged?.Invoke(true);
        StartMeterLoop();
    }

    public AudioCaptureResult? StopRecording()
    {
        WasapiCapture? cap;
        ManualResetEventSlim? stopSig;
        lock (_lock)
        {
            if (!_isRecording) return null;
            cap = _capture;
            stopSig = _captureStoppedSignal;
        }

        // Request capture stop outside lock and allow up to 120ms for trailing WASAPI packet flush
        if (cap != null)
        {
            try { cap.StopRecording(); } catch { }
            stopSig?.Wait(120);
        }

        byte[] rawPcm;
        double duration;
        bool detectedSpeech;
        double peakDb;
        double avgDb;

        lock (_lock)
        {
            if (!_isRecording) return null;
            duration = Math.Max(0, (DateTimeOffset.UtcNow - _startTime).TotalSeconds);
            detectedSpeech = _hasDetectedSpeech;
            peakDb = _maxPeakDb;
            avgDb = _maxAvgDb;
            StopCaptureInternal(disposeOnly: true);
            rawPcm = _pcm16Stream?.ToArray() ?? [];
            _pcm16Stream?.Dispose();
            _pcm16Stream = null;
        }

        RecordingStateChanged?.Invoke(false);
        if (rawPcm.Length < 1024) return null;

        byte[] wav = AudioWavProcessor.WrapPcmInWavContainer(rawPcm);
        byte[] paddedWav = AudioWavProcessor.AppendTrailingSilence(wav, 0.25);
        (byte[] payload, string mimeType) = AudioWavProcessor.EncodeWavToOggOpusOrFallback(paddedWav);

        return new AudioCaptureResult(payload, mimeType, paddedWav, duration, detectedSpeech, peakDb, avgDb);
    }

    public void CancelRecording(bool playAbortSound = true)
    {
        bool wasRec;
        lock (_lock)
        {
            wasRec = _isRecording;
            StopCaptureInternal(disposeOnly: true);
            _pcm16Stream?.Dispose();
            _pcm16Stream = null;
        }
        if (wasRec)
        {
            RecordingStateChanged?.Invoke(false);
        }
        if (playAbortSound)
        {
            PlayAbortSound();
        }
    }

    public void PlayCompletionSound() => PlayCue(DoneCueHandle);
    public void PlayAbortSound() => PlayCue(AbortCueHandle);

    private void ConfigureSessionResampler(WaveFormat sourceFormat)
    {
        _captureFormat = sourceFormat;
        if (sourceFormat.SampleRate == AudioWavProcessor.TargetSampleRate
            && sourceFormat.Channels == 1
            && sourceFormat.Encoding == WaveFormatEncoding.Pcm
            && sourceFormat.BitsPerSample == 16)
        {
            _resampleSource = null;
            _pcm16Converter = null;
            return;
        }

        var buffered = new BufferedWaveProvider(sourceFormat)
        {
            BufferDuration = TimeSpan.FromSeconds(2),
            DiscardOnBufferOverflow = true,
            ReadFully = false
        };
        ISampleProvider sampleProvider = buffered.ToSampleProvider();

        if (sourceFormat.Channels == 2)
        {
            sampleProvider = new StereoToMonoSampleProvider(sampleProvider)
            {
                LeftVolume = 0.5f,
                RightVolume = 0.5f
            };
        }
        else if (sourceFormat.Channels > 2)
        {
            sampleProvider = new MultiplexingSampleProvider([sampleProvider], 1);
        }

        if (sourceFormat.SampleRate != AudioWavProcessor.TargetSampleRate)
        {
            sampleProvider = new WdlResamplingSampleProvider(sampleProvider, AudioWavProcessor.TargetSampleRate);
        }

        _resampleSource = buffered;
        _pcm16Converter = new SampleToWaveProvider16(sampleProvider);
    }

    private void OnWasapiDataAvailable(byte[] buffer, int bytesRecorded)
    {
        if (bytesRecorded <= 0 || !_isRecording) return;

        lock (_lock)
        {
            if (!_isRecording || _pcm16Stream == null || _pcm16Stream.Length >= MaxPcmBytesCap) return;

            long beforeLen = _pcm16Stream.Position;
            if (_pcm16Converter == null || _resampleSource == null)
            {
                _pcm16Stream.Write(buffer, 0, bytesRecorded);
                (double level, double avgDb, double peakDb) = AudioWavProcessor.AnalyzePcmFrame(buffer.AsSpan(0, bytesRecorded));
                UpdateFrameTelemetry(level, avgDb, peakDb);
                return;
            }

            _resampleSource.AddSamples(buffer, 0, bytesRecorded);
            int read;
            while ((read = _pcm16Converter.Read(_resampleScratch, 0, _resampleScratch.Length)) > 0)
            {
                _pcm16Stream.Write(_resampleScratch, 0, read);
                if (read > 0)
                {
                    (double level, double avgDb, double peakDb) = AudioWavProcessor.AnalyzePcmFrame(_resampleScratch.AsSpan(0, read));
                    UpdateFrameTelemetry(level, avgDb, peakDb);
                }
            }
            _ = beforeLen;
        }
    }

    private void UpdateFrameTelemetry(double level, double avgDb, double peakDb)
    {
        _latestRawLevel = level;
        _latestAvgDb = avgDb;
        _latestPeakDb = peakDb;
        if (avgDb > _maxAvgDb) _maxAvgDb = avgDb;
        if (peakDb > _maxPeakDb) _maxPeakDb = peakDb;
    }

    private void StartMeterLoop()
    {
        _meterCts?.Cancel();
        var cts = new CancellationTokenSource();
        _meterCts = cts;
        _meterTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(33));

        _ = Task.Run(async () =>
        {
            try
            {
                while (await _meterTimer.WaitForNextTickAsync(cts.Token))
                {
                    double[] snapshot;
                    double elapsed;
                    bool silenceTimeout = false;

                    lock (_lock)
                    {
                        if (!_isRecording) break;
                        elapsed = (DateTimeOffset.UtcNow - _startTime).TotalSeconds;
                        _recordingDuration = elapsed;

                        // Silence blanking guard: ignore first 220ms cue transient
                        if (elapsed > 0.22)
                        {
                            bool voiced = _latestAvgDb > -36.0 || _latestPeakDb > -24.0;
                            if (voiced)
                            {
                                _consecutiveSpeechFrames++;
                                if (_consecutiveSpeechFrames >= 3)
                                {
                                    _hasDetectedSpeech = true;
                                }
                            }
                            else
                            {
                                _consecutiveSpeechFrames = 0;
                            }
                        }

                        if (elapsed >= 4.0 && !_hasDetectedSpeech)
                        {
                            silenceTimeout = true;
                        }

                        for (int i = 0; i < _waveformLevels.Length - 1; i++)
                        {
                            _waveformLevels[i] = _waveformLevels[i + 1];
                        }
                        _waveformLevels[^1] = _latestRawLevel;
                        snapshot = [.. _waveformLevels];
                    }

                    int totalSec = (int)Math.Floor(elapsed);
                    bool notifyDuration = totalSec != _lastEmittedSecond;
                    if (notifyDuration) _lastEmittedSecond = totalSec;

                    WaveformUpdated?.Invoke(snapshot);
                    if (notifyDuration)
                    {
                        DurationUpdated?.Invoke(elapsed);
                    }
                    if (silenceTimeout)
                    {
                        SilenceTimeoutReached?.Invoke();
                        break;
                    }
                }
            }
            catch (OperationCanceledException) { }
        });
    }

    private void StopCaptureInternal(bool disposeOnly)
    {
        _ = disposeOnly;
        _isRecording = false;
        _meterCts?.Cancel();
        _meterTimer?.Dispose();
        _meterTimer = null;

        if (_capture != null)
        {
            try { _capture.StopRecording(); } catch { }
            try { _capture.Dispose(); } catch { }
            _capture = null;
        }
        _captureStoppedSignal?.Dispose();
        _captureStoppedSignal = null;
        _resampleSource?.ClearBuffer();
        _resampleSource = null;
        _pcm16Converter = null;
        _captureFormat = null;
        Array.Fill(_waveformLevels, 0.12);
    }

    private static bool QueryWindowsMicrophonePrivacy()
    {
        try
        {
            const string nonPackaged = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged";
            const string rootStore = @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";

            using RegistryKey? root = Registry.CurrentUser.OpenSubKey(rootStore);
            if (root?.GetValue("Value") is string rootVal && string.Equals(rootVal, "Deny", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            using RegistryKey? np = Registry.CurrentUser.OpenSubKey(nonPackaged);
            if (np?.GetValue("Value") is string npVal && string.Equals(npVal, "Deny", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        catch { }
        return true;
    }

    private static void PlayCue(GCHandle pinnedWavHandle)
    {
        try
        {
            if (pinnedWavHandle.IsAllocated)
            {
                _ = PlaySound(pinnedWavHandle.AddrOfPinnedObject(), IntPtr.Zero, SndMemory | SndAsync | SndNoDefault);
            }
        }
        catch { }
    }

    private static GCHandle PinnedCue(double freqHz, double durationSec, double amplitude)
    {
        const int sampleRate = 22050;
        int samples = (int)(sampleRate * durationSec);
        byte[] pcm = new byte[samples * 2];
        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / sampleRate;
            double env = Math.Sin(Math.PI * i / samples);
            short val = (short)(Math.Sin(2.0 * Math.PI * freqHz * t) * env * amplitude * short.MaxValue);
            pcm[i * 2] = (byte)(val & 0xFF);
            pcm[i * 2 + 1] = (byte)((val >> 8) & 0xFF);
        }
        byte[] wav = AudioWavProcessor.WrapPcmInWavContainer(pcm, sampleRate, 1);
        return GCHandle.Alloc(wav, GCHandleType.Pinned);
    }

    public void OnDeviceStateChanged(string deviceId, DeviceState newState)
    {
        RefreshPermissionAndDeviceStatus();
        DeviceStateChanged?.Invoke($"Audio device changed ({newState})");
    }

    public void OnDeviceAdded(string pwstrDeviceId) => RefreshPermissionAndDeviceStatus();
    public void OnDeviceRemoved(string deviceId) => RefreshPermissionAndDeviceStatus();

    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow == DataFlow.Capture)
        {
            RefreshPermissionAndDeviceStatus();
            DeviceStateChanged?.Invoke($"Default microphone switched to {DefaultDeviceName}");
        }
    }

    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

    public void Dispose()
    {
        lock (_lock)
        {
            StopCaptureInternal(disposeOnly: true);
            _pcm16Stream?.Dispose();
            _pcm16Stream = null;
        }
        try
        {
            _enumerator?.UnregisterEndpointNotificationCallback(this);
            _enumerator?.Dispose();
        }
        catch { }
    }

    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;

    [DllImport("winmm.dll", SetLastError = true)]
    private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);
}
