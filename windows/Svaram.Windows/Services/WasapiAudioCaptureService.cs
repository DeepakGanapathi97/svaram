using System;
using System.IO;
using NAudio.Wave;

namespace Svaram.Windows.Services;

public sealed record AudioCaptureResult(byte[] WavData, double DurationSeconds);

/// <summary>
/// Captures 16 kHz, 16-bit mono PCM WAV audio on Windows using NAudio (matching Wispr Flow's NAudio.Wasapi dependency).
/// Computes real-time RMS audio levels for the non-activating floating pill waveform.
/// </summary>
public sealed class WasapiAudioCaptureService : IDisposable
{
    private WaveInEvent? _waveIn;
    private MemoryStream? _pcmStream;
    private DateTime _startTime;

    public bool IsRecording { get; private set; }
    public event Action<float[]>? OnWaveformLevelsUpdated;

    public void StartRecording()
    {
        if (IsRecording) return;

        _pcmStream = new MemoryStream();
        _waveIn = new WaveInEvent
        {
            WaveFormat = new WaveFormat(16000, 16, 1),
            BufferMilliseconds = 50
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
        float baseLevel = (float)Math.Clamp(rms * 4.5, 0.08, 1.0);

        float[] bars = new float[12];
        for (int i = 0; i < bars.Length; i++)
        {
            double phase = Math.Sin(DateTime.UtcNow.Millisecond * 0.02 + i * 0.65) * 0.25 + 0.75;
            bars[i] = Math.Clamp(baseLevel * (float)phase, 0.12f, 1.0f);
        }
        OnWaveformLevelsUpdated?.Invoke(bars);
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
