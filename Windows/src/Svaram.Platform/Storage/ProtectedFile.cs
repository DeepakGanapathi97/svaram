using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Svaram.Platform.Storage;

public sealed class ProtectedFile
{
    // Non-Windows deterministic machine-test key derived solely for unit tests running off Windows.
    private static readonly byte[] NonWindowsTestKey = SHA256.HashData("Svaram.NonWindowsTestEntropy.v1"u8);

    public byte[] Protect(byte[] plainBytes)
    {
        ArgumentNullException.ThrowIfNull(plainBytes);
        if (plainBytes.Length == 0)
        {
            return [];
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
        }

        return EncryptAesGcm(plainBytes, NonWindowsTestKey);
    }

    public byte[] Unprotect(byte[] encryptedBytes)
    {
        if (encryptedBytes == null || encryptedBytes.Length == 0)
        {
            return [];
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
        }

        return DecryptAesGcm(encryptedBytes, NonWindowsTestKey);
    }

    public static void WriteProtectedText(string filePath, string plainText)
    {
        var protector = new ProtectedFile();
        byte[] encrypted = protector.Protect(Encoding.UTF8.GetBytes(plainText));
        AtomicFile.WriteAllBytes(filePath, encrypted);
    }

    public static string? ReadProtectedText(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        try
        {
            byte[] encrypted = File.ReadAllBytes(filePath);
            if (encrypted.Length == 0)
            {
                return null;
            }
            var protector = new ProtectedFile();
            byte[] plain = protector.Unprotect(encrypted);
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            return null;
        }
    }

    private static byte[] EncryptAesGcm(byte[] plainText, byte[] key)
    {
        using var aes = new AesGcm(key, 16);
        byte[] nonce = new byte[12];
        RandomNumberGenerator.Fill(nonce);

        byte[] cipherText = new byte[plainText.Length];
        byte[] tag = new byte[16];
        aes.Encrypt(nonce, plainText, cipherText, tag);

        byte[] result = new byte[28 + cipherText.Length];
        Buffer.BlockCopy(nonce, 0, result, 0, 12);
        Buffer.BlockCopy(tag, 0, result, 12, 16);
        Buffer.BlockCopy(cipherText, 0, result, 28, cipherText.Length);
        return result;
    }

    private static byte[] DecryptAesGcm(byte[] encryptedData, byte[] key)
    {
        if (encryptedData.Length < 28)
        {
            throw new CryptographicException("Ciphertext payload is too short.");
        }

        using var aes = new AesGcm(key, 16);
        byte[] nonce = new byte[12];
        byte[] tag = new byte[16];
        int cipherLen = encryptedData.Length - 28;
        byte[] cipherText = new byte[cipherLen];

        Buffer.BlockCopy(encryptedData, 0, nonce, 0, 12);
        Buffer.BlockCopy(encryptedData, 12, tag, 0, 16);
        Buffer.BlockCopy(encryptedData, 28, cipherText, 0, cipherLen);

        byte[] decrypted = new byte[cipherLen];
        aes.Decrypt(nonce, cipherText, tag, decrypted);
        return decrypted;
    }
}
