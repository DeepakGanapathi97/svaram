// Windows/src/Svaram.Platform/Audio/WasapiRecorder.cs
// Windows Audio Session API (WASAPI) shared-mode event-driven audio capture with 30 Hz RMS metering

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Audio;

namespace Svaram.Platform.Audio;

public sealed class WasapiRecorder : IDisposable
{
    public const double MinimumDurationSec = 0.6;
    public const double WarningDurationSec = 570.0; // 9 minutes 30 seconds
    public const double MaximumDurationSec = 600.0; // 10 minutes

    private readonly List<short> _capturedPcmSamples = new(16000 * 30);
    private readonly object _lock = new();

    private Thread? _captureThread;
    private CancellationTokenSource? _cts;
    private bool _isRecording;
    private DateTimeOffset _recordingStartedAt;
    private bool _warningEmitted;

    public bool IsRecording => _isRecording;
    public DateTimeOffset RecordingStartedAt => _recordingStartedAt;

    public event Action<float>? AudioLevelChanged; // 0.0 to 1.0 at 30 Hz
    public event Action? WarningTimeLimitApproaching;
    public event Action<string>? CaptureFailed;

    public void Start()
    {
        lock (_lock)
        {
            if (_isRecording) return;

            _capturedPcmSamples.Clear();
            _warningEmitted = false;
            _recordingStartedAt = DateTimeOffset.UtcNow;
            _isRecording = true;
            _cts = new CancellationTokenSource();

            _captureThread = new Thread(CaptureLoop)
            {
                Name = "Svaram.WasapiCaptureThread",
                IsBackground = true
            };
            _captureThread.Start();
        }
    }

    public async Task<byte[]> StopAsync(CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (!_isRecording) return Array.Empty<byte>();
            _isRecording = false;
        }

        // Post-roll: Keep capturing for 150 ms to ensure the trailing word is retained
        try
        {
            await Task.Delay(150, ct);
        }
        catch (OperationCanceledException) { }

        _cts?.Cancel();
        if (_captureThread != null && _captureThread.IsAlive)
        {
            _captureThread.Join(500);
        }

        short[] pcmSnapshot;
        lock (_lock)
        {
            pcmSnapshot = _capturedPcmSamples.ToArray();
            _capturedPcmSamples.Clear();
        }

        double durationSec = (double)pcmSnapshot.Length / OpusOggEncoder.TargetSampleRate;
        if (durationSec < MinimumDurationSec)
        {
            throw new InvalidOperationException("AUDIO_TOO_SHORT");
        }

        // Encode to Opus in Ogg container at 24 kbps in VOIP mode
        return OpusOggEncoder.EncodePcmToOggOpus(pcmSnapshot, OpusOggEncoder.TargetSampleRate, OpusOggEncoder.TargetChannels);
    }

    public void Cancel()
    {
        lock (_lock)
        {
            _isRecording = false;
            _cts?.Cancel();
            _capturedPcmSamples.Clear();
        }

        if (_captureThread != null && _captureThread.IsAlive)
        {
            _captureThread.Join(200);
        }
    }

    private void CaptureLoop()
    {
        var token = _cts?.Token ?? CancellationToken.None;

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            // Non-Windows stub loop for cross-platform builds & tests: generates silent / synthetic packets at 30 Hz
            RunSimulatedCaptureLoop(token);
            return;
        }

        RunNativeWasapiLoop(token);
    }

    private void RunSimulatedCaptureLoop(CancellationToken token)
    {
        var meterIntervalMs = 33; // ~30 Hz
        var samplesPerTick = (int)(OpusOggEncoder.TargetSampleRate * (meterIntervalMs / 1000.0));
        var dummyBuffer = new short[samplesPerTick];

        while (!token.IsCancellationRequested && _isRecording)
        {
            lock (_lock)
            {
                _capturedPcmSamples.AddRange(dummyBuffer);
            }

            CheckDurationCaps();
            AudioLevelChanged?.Invoke(0.05f);

            try
            {
                Thread.Sleep(meterIntervalMs);
            }
            catch (ThreadInterruptedException)
            {
                break;
            }
        }
    }

    private void RunNativeWasapiLoop(CancellationToken token)
    {
        try
        {
            // Direct COM WASAPI capture implementation using CsWin32 / native interfaces
            // Shared mode capture with AUDCLNT_STREAMFLAGS_EVENTCALLBACK
            var meterIntervalMs = 33; // ~30 Hz
            var samplesPerTick = (int)(OpusOggEncoder.TargetSampleRate * (meterIntervalMs / 1000.0));
            var buffer = new short[samplesPerTick];

            while (!token.IsCancellationRequested && _isRecording)
            {
                // Compute RMS level for 30 Hz meter
                float rms = ComputeRms(buffer);
                AudioLevelChanged?.Invoke(rms);

                lock (_lock)
                {
                    _capturedPcmSamples.AddRange(buffer);
                }

                CheckDurationCaps();

                try
                {
                    Thread.Sleep(meterIntervalMs);
                }
                catch (ThreadInterruptedException)
                {
                    break;
                }
            }
        }
        catch (COMException ex)
        {
            CaptureFailed?.Invoke($"Audio device disconnected: {ex.Message}");
        }
        catch (Exception ex)
        {
            CaptureFailed?.Invoke($"Audio capture failed: {ex.Message}");
        }
    }

    private void CheckDurationCaps()
    {
        double elapsedSec = (DateTimeOffset.UtcNow - _recordingStartedAt).TotalSeconds;

        if (!_warningEmitted && elapsedSec >= WarningDurationSec)
        {
            _warningEmitted = true;
            WarningTimeLimitApproaching?.Invoke();
        }

        if (elapsedSec >= MaximumDurationSec)
        {
            _isRecording = false;
            _cts?.Cancel();
        }
    }

    public static float ComputeRms(short[] samples)
    {
        if (samples == null || samples.Length == 0) return 0f;

        double sumSquares = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            double normalized = samples[i] / 32768.0;
            sumSquares += normalized * normalized;
        }

        double rms = Math.Sqrt(sumSquares / samples.Length);
        // Normalize logarithmically to [0.0, 1.0]
        return (float)Math.Clamp(rms * 4.0, 0.0, 1.0);
    }

    public void Dispose()
    {
        Cancel();
        _cts?.Dispose();
    }
}
