using System.Runtime.InteropServices;
using System.Text;
using Svaram.SystemServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security.Credentials;

namespace Svaram.Platform;

/// <summary>Stores the user's Gemini API key in Windows Credential Manager (<c>CRED_TYPE_GENERIC</c>).</summary>
// macOS: KeychainHelper
public sealed class CredentialManagerStore : ISecretStore
{
    /// <summary>Default Windows Credential Manager target name for Svaram's Gemini API key.</summary>
    public const string DefaultTargetName = "Svaram/GeminiApiKey";

    private const string CredentialUserName = "Svaram";
    private readonly string _targetName;

    /// <summary>Initializes a Windows Credential Manager secret store for the given target name.</summary>
    public CredentialManagerStore(string targetName = DefaultTargetName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetName);
        _targetName = targetName;
    }

    /// <inheritdoc />
    public unsafe string? LoadApiKey()
    {
        if (!PInvoke.CredRead(_targetName, CRED_TYPE.CRED_TYPE_GENERIC, out CredFreeCREDENTIALWPointerSafeHandle credHandle)
            || credHandle.IsInvalid)
        {
            credHandle?.Dispose();
            return null;
        }

        using (credHandle)
        {
            CREDENTIALW* rawCred = (CREDENTIALW*)credHandle.DangerousGetHandle();
            if (rawCred is null || rawCred->CredentialBlob is null || rawCred->CredentialBlobSize == 0)
            {
                return null;
            }

            int byteCount = checked((int)rawCred->CredentialBlobSize);
            ReadOnlySpan<byte> blob = new(rawCred->CredentialBlob, byteCount);
            string decoded = Encoding.Unicode.GetString(blob).Trim();
            return decoded.Length == 0 ? null : decoded;
        }
    }

    /// <inheritdoc />
    public unsafe bool SaveApiKey(string apiKey)
    {
        string trimmed = (apiKey ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        byte[] utf16Bytes = Encoding.Unicode.GetBytes(trimmed);
        fixed (char* targetPtr = _targetName)
        fixed (char* userPtr = CredentialUserName)
        fixed (byte* blobPtr = utf16Bytes)
        {
            CREDENTIALW cred = new()
            {
                Type = CRED_TYPE.CRED_TYPE_GENERIC,
                TargetName = new PWSTR(targetPtr),
                UserName = new PWSTR(userPtr),
                CredentialBlobSize = checked((uint)utf16Bytes.Length),
                CredentialBlob = blobPtr,
                Persist = CRED_PERSIST.CRED_PERSIST_LOCAL_MACHINE,
            };
            return PInvoke.CredWrite(in cred, 0);
        }
    }

    /// <inheritdoc />
    public bool DeleteApiKey()
    {
        if (PInvoke.CredDelete(_targetName, CRED_TYPE.CRED_TYPE_GENERIC))
        {
            return true;
        }

        int lastError = Marshal.GetLastPInvokeError();
        return lastError == (int)WIN32_ERROR.ERROR_NOT_FOUND;
    }
}
