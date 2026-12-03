using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Svaram.Audio;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;

namespace Svaram.Platform;

/// <summary>Plays lightweight in-memory PCM chimes via Win32 <c>PlaySoundW</c> for dictation start, finish, and abort.</summary>
public sealed class SoundCuePlayer : ISoundCues, IDisposable
{
    private readonly byte[] _startWav = BuildToneSequenceWav([(660.0, 55, 0.14), (880.0, 75, 0.16)]);
    private readonly byte[] _completionWav = BuildToneSequenceWav([(880.0, 50, 0.14), (1174.66, 85, 0.16)]);
    private readonly byte[] _abortWav = BuildToneSequenceWav([(440.0, 60, 0.14), (330.0, 95, 0.15)]);
    private readonly Lock _pinLock = new();
    private GCHandle? _activeHandle;
    private bool _disposed;

    /// <inheritdoc />
    public void Start() => PlayBuffer(_startWav);

    /// <inheritdoc />
    public void Completion() => PlayBuffer(_completionWav);

    /// <inheritdoc />
    public void Abort() => PlayBuffer(_abortWav);

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_pinLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _ = PInvoke.PlaySound(default(PCWSTR), default(HMODULE), default);
            FreePinnedLocked();
        }
    }

    private unsafe void PlayBuffer(byte[] wavBytes)
    {
        lock (_pinLock)
        {
            if (_disposed)
            {
                return;
            }

            _ = PInvoke.PlaySound(default(PCWSTR), default(HMODULE), default);
            FreePinnedLocked();

            GCHandle handle = GCHandle.Alloc(wavBytes, GCHandleType.Pinned);
            _activeHandle = handle;

            const SND_FLAGS Flags = SND_FLAGS.SND_MEMORY | SND_FLAGS.SND_ASYNC | SND_FLAGS.SND_NODEFAULT;
            _ = PInvoke.PlaySound(new PCWSTR((char*)handle.AddrOfPinnedObject()), default(HMODULE), Flags);
        }
    }

    private void FreePinnedLocked()
    {
        if (_activeHandle is { IsAllocated: true } existing)
        {
            existing.Free();
            _activeHandle = null;
        }
    }

    private static byte[] BuildToneSequenceWav(IReadOnlyList<(double FrequencyHz, int DurationMs, double Amplitude)> segments)
    {
        const int SampleRate = 22_050;
        const int BitsPerSample = 16;
        const int Channels = 1;

        int totalSamples = 0;
        foreach ((_, int durationMs, _) in segments)
        {
            totalSamples += (SampleRate * durationMs) / 1000;
        }

        int dataBytes = totalSamples * 2;
        byte[] wav = new byte[44 + dataBytes];

        "RIFF"u8.CopyTo(wav.AsSpan(0, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(4, 4), (uint)(36 + dataBytes));
        "WAVE"u8.CopyTo(wav.AsSpan(8, 4));
        "fmt "u8.CopyTo(wav.AsSpan(12, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(16, 4), 16u);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(20, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(22, 2), Channels);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(24, 4), SampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(28, 4), SampleRate * Channels * (BitsPerSample / 8));
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(32, 2), Channels * (BitsPerSample / 8));
        BinaryPrimitives.WriteUInt16LittleEndian(wav.AsSpan(34, 2), BitsPerSample);
        "data"u8.CopyTo(wav.AsSpan(36, 4));
        BinaryPrimitives.WriteUInt32LittleEndian(wav.AsSpan(40, 4), (uint)dataBytes);

        int offset = 44;
        foreach ((double freqHz, int durationMs, double amp) in segments)
        {
            int count = (SampleRate * durationMs) / 1000;
            int fadeSamples = Math.Min(count / 4, (SampleRate * 8) / 1000);
            for (int i = 0; i < count; i++)
            {
                double env = 1.0;
                if (fadeSamples > 0)
                {
                    if (i < fadeSamples)
                    {
                        env = (double)i / fadeSamples;
                    }
                    else if (i >= count - fadeSamples)
                    {
                        env = (double)(count - 1 - i) / fadeSamples;
                    }
                }

                double phase = 2.0 * Math.PI * freqHz * i / SampleRate;
                short sample = (short)Math.Clamp(Math.Sin(phase) * amp * env * short.MaxValue, short.MinValue, short.MaxValue);
                BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(offset, 2), sample);
                offset += 2;
            }
        }

        return wav;
    }
}
