// Windows/src/Svaram.Platform/Auth/CredentialStore.cs
// Secure storage for refresh tokens in Windows Credential Manager

using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Auth;

namespace Svaram.Platform.Auth;

public sealed class WindowsCredentialStore : ITokenStore
{
    private const string TargetName = "in.svaram.windows.refreshtoken";
    private const int CRED_TYPE_GENERIC = 1;
    private const int CRED_PERSIST_LOCAL_MACHINE = 2;

    private readonly ITokenStore _memoryFallback = new InMemoryTokenStore();

    public string? AccessToken => _memoryFallback.AccessToken;
    public bool HasValidAccessToken => _memoryFallback.HasValidAccessToken;

    public void SetAccessToken(string token, int expiresInSeconds) =>
        _memoryFallback.SetAccessToken(token, expiresInSeconds);

    public void ClearAccessToken() =>
        _memoryFallback.ClearAccessToken();

    public Task<string?> LoadRefreshTokenAsync(CancellationToken ct = default)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return _memoryFallback.LoadRefreshTokenAsync(ct);
        }

        try
        {
            if (CredRead(TargetName, CRED_TYPE_GENERIC, 0, out var pCredential))
            {
                try
                {
                    var cred = Marshal.PtrToStructure<CREDENTIAL>(pCredential);
                    if (cred.CredentialBlob != IntPtr.Zero && cred.CredentialBlobSize > 0)
                    {
                        var bytes = new byte[cred.CredentialBlobSize];
                        Marshal.Copy(cred.CredentialBlob, bytes, 0, cred.CredentialBlobSize);
                        var token = Encoding.UTF8.GetString(bytes);
                        return Task.FromResult<string?>(token);
                    }
                }
                finally
                {
                    CredFree(pCredential);
                }
            }
        }
        catch
        {
            // Fallback to memory on exception
        }

        return _memoryFallback.LoadRefreshTokenAsync(ct);
    }

    public Task SaveRefreshTokenAsync(string refreshToken, CancellationToken ct = default)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return _memoryFallback.SaveRefreshTokenAsync(refreshToken, ct);
        }

        try
        {
            var bytes = Encoding.UTF8.GetBytes(refreshToken);
            var blobPtr = Marshal.AllocHGlobal(bytes.Length);
            try
            {
                Marshal.Copy(bytes, 0, blobPtr, bytes.Length);

                var cred = new CREDENTIAL
                {
                    Type = CRED_TYPE_GENERIC,
                    TargetName = TargetName,
                    CredentialBlobSize = bytes.Length,
                    CredentialBlob = blobPtr,
                    Persist = CRED_PERSIST_LOCAL_MACHINE,
                    UserName = "SvaramUser"
                };

                if (!CredWrite(ref cred, 0))
                {
                    return _memoryFallback.SaveRefreshTokenAsync(refreshToken, ct);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(blobPtr);
            }
        }
        catch
        {
            return _memoryFallback.SaveRefreshTokenAsync(refreshToken, ct);
        }

        return Task.CompletedTask;
    }

    public Task DeleteRefreshTokenAsync(CancellationToken ct = default)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                CredDelete(TargetName, CRED_TYPE_GENERIC, 0);
            }
            catch
            {
                // Ignore delete errors
            }
        }

        return _memoryFallback.DeleteRefreshTokenAsync(ct);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public int Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public long LastWritten;
        public int CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public int AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredRead(string target, int type, int reservedFlag, out IntPtr credentialPtr);

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredWrite(ref CREDENTIAL userCredential, int flags);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CredDelete(string target, int type, int flags);

    [DllImport("advapi32.dll", EntryPoint = "CredFree", SetLastError = true)]
    private static extern void CredFree(IntPtr buffer);
}
