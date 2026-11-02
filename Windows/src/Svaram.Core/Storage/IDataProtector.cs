// Windows/src/Svaram.Core/Storage/IDataProtector.cs
// Abstraction for data protection (DPAPI on Windows, AES fallback on non-Windows)
// Clean Code Rule 1: No file over 400 lines.

namespace Svaram.Core.Storage;

public interface IDataProtector
{
    byte[] Protect(byte[] unencryptedBytes);
    byte[] Unprotect(byte[] encryptedBytes);
}
