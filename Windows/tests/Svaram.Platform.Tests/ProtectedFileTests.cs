// Windows/tests/Svaram.Platform.Tests/ProtectedFileTests.cs
// Verification for DPAPI / ProtectedFile encryption roundtrips and disk obfuscation.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.IO;
using System.Text;
using Svaram.Platform.Storage;
using Xunit;

namespace Svaram.Platform.Tests;

public class ProtectedFileTests : IDisposable
{
    private readonly string _tempDir;

    public ProtectedFileTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "svaram_test_protect_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            try { Directory.Delete(_tempDir, true); } catch { }
        }
    }

    [Fact]
    public void ProtectAndUnprotect_RoundtripsSuccessfully()
    {
        var protector = new ProtectedFile();
        string secretText = "This is a confidential transcription: Review project proposal tomorrow.";
        byte[] originalBytes = Encoding.UTF8.GetBytes(secretText);

        byte[] encryptedBytes = protector.Protect(originalBytes);
        Assert.NotEmpty(encryptedBytes);
        Assert.NotEqual(originalBytes, encryptedBytes);

        // Verify that the plaintext does not appear in the encrypted bytes
        string rawEncryptedString = Encoding.UTF8.GetString(encryptedBytes);
        Assert.DoesNotContain(secretText, rawEncryptedString);

        byte[] decryptedBytes = protector.Unprotect(encryptedBytes);
        string decryptedText = Encoding.UTF8.GetString(decryptedBytes);

        Assert.Equal(secretText, decryptedText);
    }

    [Fact]
    public void WriteAndReadProtectedFile_WorksWithDiskFile()
    {
        string filePath = Path.Combine(_tempDir, "history.dat");
        string sampleHistory = "[{\"id\":\"1\",\"text\":\"Meeting notes regarding budget\"}]";
        byte[] original = Encoding.UTF8.GetBytes(sampleHistory);

        ProtectedFile.WriteProtectedFile(filePath, original);

        Assert.True(File.Exists(filePath));
        byte[] fileBytesOnDisk = File.ReadAllBytes(filePath);

        // Raw bytes on disk must NOT contain plaintext
        string rawOnDisk = Encoding.UTF8.GetString(fileBytesOnDisk);
        Assert.DoesNotContain("Meeting notes regarding budget", rawOnDisk);

        byte[] restored = ProtectedFile.ReadProtectedFile(filePath);
        string restoredText = Encoding.UTF8.GetString(restored);

        Assert.Equal(sampleHistory, restoredText);
    }
}
