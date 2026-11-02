// Windows/src/Svaram.Platform/Audio/SoundPlayer.cs
// Preloaded audio player using native PlaySound (winmm.dll) for zero-latency memory playback

using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Svaram.Platform.Audio;

public sealed class SoundFeedbackPlayer : IDisposable
{
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_MEMORY = 0x0004;

    private byte[]? _startSoundBytes;
    private byte[]? _stopSoundBytes;
    private byte[]? _cancelSoundBytes;

    public SoundFeedbackPlayer(string? soundsDirectory = null)
    {
        try
        {
            var baseDir = soundsDirectory ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Sounds");
            var startPath = Path.Combine(baseDir, "start.wav");
            var stopPath = Path.Combine(baseDir, "stop.wav");
            var cancelPath = Path.Combine(baseDir, "cancel.wav");

            if (File.Exists(startPath)) _startSoundBytes = File.ReadAllBytes(startPath);
            if (File.Exists(stopPath)) _stopSoundBytes = File.ReadAllBytes(stopPath);
            if (File.Exists(cancelPath)) _cancelSoundBytes = File.ReadAllBytes(cancelPath);
        }
        catch
        {
            // Suppress IO failure during test initialization
        }
    }

    public void PlayStart() => PlayBytes(_startSoundBytes);
    public void PlayStop() => PlayBytes(_stopSoundBytes);
    public void PlayCancel() => PlayBytes(_cancelSoundBytes);

    private static void PlayBytes(byte[]? wavBytes)
    {
        if (wavBytes == null || wavBytes.Length == 0 || !RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        try
        {
            PlaySound(wavBytes, IntPtr.Zero, SND_ASYNC | SND_MEMORY | SND_NODEFAULT);
        }
        catch
        {
            // Suppress audio device playback errors
        }
    }

    [DllImport("winmm.dll", EntryPoint = "PlaySound", SetLastError = true)]
    private static extern bool PlaySound(byte[] ptrToSound, IntPtr hmod, uint fdwSound);

    public void Dispose()
    {
        _startSoundBytes = null;
        _stopSoundBytes = null;
        _cancelSoundBytes = null;
    }
}
