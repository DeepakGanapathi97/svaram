// Windows/src/Svaram.Platform/Storage/ProtectedFile.cs
// DPAPI-backed data protection for local files on Windows, with cross-platform AES fallback for tests.
// Clean Code Rule 1: No file over 400 lines.

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Svaram.Core.Storage;

namespace Svaram.Platform.Storage;

public sealed class ProtectedFile : IDataProtector
{
    private static readonly byte[] FallbackKey = SHA256.HashData(Encoding.UTF8.GetBytes("Svaram_DPAPI_CrossPlatform_Key_" + Environment.UserName));

    public byte[] Protect(byte[] unencryptedBytes)
    {
        if (unencryptedBytes == null || unencryptedBytes.Length == 0)
        {
            return Array.Empty<byte>();
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return ProtectedData.Protect(unencryptedBytes, null, DataProtectionScope.CurrentUser);
        }

        // Cross-platform AES-GCM encryption for macOS/Linux test runners
        return EncryptAesGcm(unencryptedBytes, FallbackKey);
    }

    public byte[] Unprotect(byte[] encryptedBytes)
    {
        if (encryptedBytes == null || encryptedBytes.Length == 0)
        {
            return Array.Empty<byte>();
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
        }

        // Cross-platform AES-GCM decryption for macOS/Linux test runners
        return DecryptAesGcm(encryptedBytes, FallbackKey);
    }

    public static void WriteProtectedFile(string filePath, byte[] plainBytes)
    {
        var protector = new ProtectedFile();
        byte[] encrypted = protector.Protect(plainBytes);
        AtomicFile.WriteAllBytes(filePath, encrypted);
    }

    public static byte[] ReadProtectedFile(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return Array.Empty<byte>();
        }

        byte[] encrypted = File.ReadAllBytes(filePath);
        var protector = new ProtectedFile();
        return protector.Unprotect(encrypted);
    }

    private static byte[] EncryptAesGcm(byte[] plainText, byte[] key)
    {
        using var aes = new AesGcm(key, 16);
        byte[] nonce = new byte[12];
        RandomNumberGenerator.Fill(nonce);

        byte[] cipherText = new byte[plainText.Length];
        byte[] tag = new byte[16];

        aes.Encrypt(nonce, plainText, cipherText, tag);

        // Payload format: [Nonce: 12 bytes] + [Tag: 16 bytes] + [Cipher: N bytes]
        byte[] result = new byte[12 + 16 + cipherText.Length];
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
