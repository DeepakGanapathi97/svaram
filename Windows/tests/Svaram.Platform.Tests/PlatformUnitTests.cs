using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Svaram.Platform.Audio;
using Svaram.Platform.Context;
using Svaram.Platform.Storage;
using Svaram.Platform.Windowing;
using Xunit;

namespace Svaram.Platform.Tests;

[SupportedOSPlatform("windows10.0.19041.0")]
public sealed class PlatformUnitTests
{
    [Fact]
    public void WasapiConverter_Converts48kStereoIeeeFloatTo16kMonoPcm16()
    {
        int sampleRate = 48000;
        int channels = 2;
        int frames = 4800; // 100ms -> expects ~1600 mono 16kHz samples
        float[] floats = new float[frames * channels];
        for (int i = 0; i < frames; i++)
        {
            float sample = 0.5f * MathF.Sin(2.0f * MathF.PI * 440.0f * i / sampleRate);
            floats[i * 2] = sample;
            floats[i * 2 + 1] = sample;
        }

        ReadOnlySpan<byte> rawBytes = MemoryMarshal.AsBytes(floats.AsSpan());
        short[] pcm16 = WasapiRecorder.ConvertWasapiFramesToMono16k(
            rawBytes,
            frames,
            channels,
            sampleRate,
            isIeeeFloat: true,
            bitsPerSample: 32);

        Assert.Equal(1600, pcm16.Length);
        Assert.Contains(pcm16, s => Math.Abs((int)s) > 10000);
    }

    [Fact]
    public void NoActivateWindow_BottomCenterDipHandles100To200PercentDpiAndNegativeMonitor()
    {
        // Primary monitor 1920x1040 work area @ 100% DPI -> (1920 - 360) / 2 = 780, 1040 - 72 - 44 = 924
        (double left100, double top100) = NoActivateWindow.ComputeBottomCenterDip(0, 0, 1920, 1040, dpiScale: 1.0);
        Assert.Equal(780.0, left100, precision: 1);
        Assert.Equal(924.0, top100, precision: 1);

        // 150% DPI scaling on 2560x1380 work area -> 1706.67x920 DIP
        (double left150, double top150) = NoActivateWindow.ComputeBottomCenterDip(0, 0, 2560, 1380, dpiScale: 1.5);
        Assert.Equal(673.3, left150, precision: 1);
        Assert.Equal(804.0, top150, precision: 1);

        // Secondary left monitor with negative X coordinates [-1920, 0] @ 100% DPI
        (double leftNeg, double topNeg) = NoActivateWindow.ComputeBottomCenterDip(-1920, 0, 0, 1040, dpiScale: 1.0);
        Assert.Equal(-1140.0, leftNeg, precision: 1);
        Assert.Equal(924.0, topNeg, precision: 1);

        // WM_MOUSEACTIVATE returns MA_NOACTIVATE (3)
        bool handled = false;
        nint res = NoActivateWindow.WndProcNoActivate(0, NoActivateWindow.WmMouseActivate, 0, 0, ref handled);
        Assert.True(handled);
        Assert.Equal((nint)NoActivateWindow.MaNoActivate, res);
    }

    [Fact]
    public void UiaContextReader_PasswordStyleControlMapAndUtf16BalancedSurrogates()
    {
        Assert.True(UiaContextReader.IsPasswordWindowStyle(0x50010020));
        Assert.False(UiaContextReader.IsPasswordWindowStyle(0x50010000));
        Assert.Equal("Edit", UiaContextReader.MapControlTypeName(50004));
        Assert.Equal("Document", UiaContextReader.MapControlTypeName(50030));

        // Surrogate pair emoji boundary safety: ensure truncation never splits UTF-16 surrogate pairs
        string textWithEmoji = new string('a', 10) + "🚀✨" + "HELLO" + "🚀" + new string('b', 10);
        (string before, string after) = UiaContextReader.ExtractBalancedSurrounding(
            textWithEmoji,
            selectionStart: 14, // right at HELLO
            selectionLength: 5,
            maxBeforeChars: 3, // lands inside surrogate pair unless adjusted!
            maxAfterChars: 1); // lands inside surrogate pair unless adjusted!

        Assert.All(before, c => Assert.False(char.IsSurrogate(c) && before.IndexOf(c) == 0 && char.IsLowSurrogate(c)));
        Assert.DoesNotContain(after, c => after.Length > 0 && char.IsHighSurrogate(after[^1]));
    }

    [Fact]
    public void ProtectedFileAndWindowsApiKeyStore_RoundtripInIsolatedDirectory()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SvaramPlatformTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var store = new WindowsApiKeyStore(tempDir);
            Assert.Null(store.LoadApiKey());

            store.SaveApiKey("  mock-dpapi-test-key-9876  ");
            Assert.Equal("mock-dpapi-test-key-9876", store.LoadApiKey());

            // Verify persisted ciphertext file does not contain plaintext key
            string path = Path.Combine(tempDir, "gemini_api_key.dpapi");
            string rawDiskText = File.ReadAllText(path);
            Assert.DoesNotContain("mock-dpapi-test-key-9876", rawDiskText, StringComparison.Ordinal);

            store.DeleteApiKey();
            Assert.Null(store.LoadApiKey());
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
