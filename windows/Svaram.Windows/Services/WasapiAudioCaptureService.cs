using System;
using System.IO;
using NAudio.Wave;

namespace Svaram.Windows.Services;

public sealed record AudioCaptureResult(byte[] WavData, double DurationSeconds);

/// <summary>
/// Captures 16 kHz, 16-bit mono PCM WAV audio on Windows using NAudio.
/// Computes real-time 14-bar RMS audio levels matching Svara macOS AudioCaptureService.
/// </summary>
public sealed class WasapiAudioCaptureService : IDisposable
{
    private WaveInEvent? _waveIn;
    private MemoryStream? _pcmStream;
    private DateTime _startTime;
    private readonly float[] _bars = new float[14];
    private static readonly Random _rng = new();

    public bool IsRecording { get; private set; }
    public event Action<float[]>? OnWaveformLevelsUpdated;

    public WasapiAudioCaptureService()
    {
        Array.Fill(_bars, 0.12f);
    }

    public void StartRecording()
    {
        if (IsRecording) return;

        _pcmStream = new MemoryStream();
        _waveIn = new WaveInEvent
        {
            WaveFormat = new WaveFormat(16000, 16, 1),
            BufferMilliseconds = 33 // ~30 Hz sampling
        };

        _waveIn.DataAvailable += (_, e) =>
        {
            if (!IsRecording || _pcmStream == null) return;
            _pcmStream.Write(e.Buffer, 0, e.BytesRecorded);
            ComputeAndPublishWaveform(e.Buffer, e.BytesRecorded);
        };

        _startTime = DateTime.UtcNow;
        IsRecording = true;
        _waveIn.StartRecording();
    }

    public AudioCaptureResult? StopRecording()
    {
        if (!IsRecording) return null;
        IsRecording = false;

        try { _waveIn?.StopRecording(); } catch { }
        _waveIn?.Dispose();
        _waveIn = null;

        if (_pcmStream == null) return null;
        byte[] rawPcm = _pcmStream.ToArray();
        _pcmStream.Dispose();
        _pcmStream = null;

        double duration = (DateTime.UtcNow - _startTime).TotalSeconds;
        byte[] wavBytes = WrapPcmInWavContainer(rawPcm, 16000, 1, 16);
        Array.Fill(_bars, 0.12f);
        return new AudioCaptureResult(wavBytes, duration);
    }

    public void CancelRecording()
    {
        IsRecording = false;
        try { _waveIn?.StopRecording(); } catch { }
        _waveIn?.Dispose();
        _waveIn = null;
        _pcmStream?.Dispose();
        _pcmStream = null;
        Array.Fill(_bars, 0.12f);
    }

    private void ComputeAndPublishWaveform(byte[] buffer, int bytesRecorded)
    {
        int sampleCount = bytesRecorded / 2;
        if (sampleCount <= 0) return;

        double sumSquares = 0;
        for (int i = 0; i < bytesRecorded - 1; i += 2)
        {
            short sample = BitConverter.ToInt16(buffer, i);
            double norm = sample / 32768.0;
            sumSquares += norm * norm;
        }
        double rms = Math.Sqrt(sumSquares / sampleCount);

        // Convert to decibels with clamp (-52.0 dB to -2.0 dB) matching macOS AudioCaptureService
        double db = (rms > 1e-5) ? 20.0 * Math.Log10(rms) : -60.0;
        double clamped = Math.Clamp(db, -52.0, -2.0);
        double normalized = (clamped + 52.0) / 50.0;
        float curved = (float)Math.Clamp(Math.Pow(normalized, 1.25), 0.10, 1.0);

        // Shift queue and add new level with slight jitter
        for (int i = 0; i < _bars.Length - 1; i++)
        {
            _bars[i] = _bars[i + 1];
        }
        float jitter = (float)(0.88 + _rng.NextDouble() * (1.12 - 0.88));
        _bars[^1] = Math.Clamp(curved * jitter, 0.10f, 1.0f);

        float[] copy = (float[])_bars.Clone();
        OnWaveformLevelsUpdated?.Invoke(copy);
    }

    private static byte[] WrapPcmInWavContainer(byte[] pcm, int sampleRate, short channels, short bitsPerSample)
    {
        using var ms = new MemoryStream(44 + pcm.Length);
        using var bw = new BinaryWriter(ms);
        int byteRate = sampleRate * channels * (bitsPerSample / 8);
        short blockAlign = (short)(channels * (bitsPerSample / 8));

        bw.Write("RIFF"u8.ToArray());
        bw.Write(36 + pcm.Length);
        bw.Write("WAVE"u8.ToArray());
        bw.Write("fmt "u8.ToArray());
        bw.Write(16);
        bw.Write((short)1); // PCM
        bw.Write(channels);
        bw.Write(sampleRate);
        bw.Write(byteRate);
        bw.Write(blockAlign);
        bw.Write(bitsPerSample);
        bw.Write("data"u8.ToArray());
        bw.Write(pcm.Length);
        bw.Write(pcm);
        return ms.ToArray();
    }

    public void Dispose() => CancelRecording();
}
