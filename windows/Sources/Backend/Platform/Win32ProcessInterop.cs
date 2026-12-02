using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;

namespace Svaram.Platform;

internal readonly record struct TokenProbeResult(
    bool Succeeded,
    bool AccessDenied,
    bool TokenIsElevated,
    uint IntegrityRid,
    bool UiAccess);

internal interface IProcessInterop
{
    int GetCurrentProcessId();

    TokenProbeResult ProbeCurrentProcessToken();

    TokenProbeResult ProbeTargetProcessToken(int processId);
}

internal sealed unsafe class Win32ProcessInterop : IProcessInterop
{
    public int GetCurrentProcessId() => unchecked((int)PInvoke.GetCurrentProcessId());

    public TokenProbeResult ProbeCurrentProcessToken()
    {
        HANDLE tokenRaw = default;
        if (!PInvoke.OpenProcessToken(PInvoke.GetCurrentProcess(), TOKEN_ACCESS_MASK.TOKEN_QUERY, &tokenRaw))
        {
            bool accessDenied = Marshal.GetLastWin32Error() == (int)WIN32_ERROR.ERROR_ACCESS_DENIED;
            return new TokenProbeResult(false, accessDenied, false, 0, false);
        }

        using SafeFileHandle tokenHandle = new((nint)tokenRaw.Value, ownsHandle: true);
        if (tokenHandle.IsInvalid)
        {
            return new TokenProbeResult(false, false, false, 0, false);
        }

        return ProbeOpenToken(tokenHandle);
    }

    public TokenProbeResult ProbeTargetProcessToken(int processId)
    {
        if (processId <= 0)
        {
            return new TokenProbeResult(false, false, false, 0, false);
        }

        using SafeFileHandle processHandle = PInvoke.OpenProcess_SafeHandle(
            PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION,
            bInheritHandle: false,
            dwProcessId: unchecked((uint)processId));

        if (processHandle.IsInvalid)
        {
            bool accessDenied = Marshal.GetLastWin32Error() == (int)WIN32_ERROR.ERROR_ACCESS_DENIED;
            return new TokenProbeResult(false, accessDenied, false, 0, false);
        }

        if (!PInvoke.OpenProcessToken(processHandle, TOKEN_ACCESS_MASK.TOKEN_QUERY, out SafeFileHandle tokenHandle))
        {
            bool accessDenied = Marshal.GetLastWin32Error() == (int)WIN32_ERROR.ERROR_ACCESS_DENIED;
            return new TokenProbeResult(false, accessDenied, false, 0, false);
        }

        using (tokenHandle)
        {
            return ProbeOpenToken(tokenHandle);
        }
    }

    private static TokenProbeResult ProbeOpenToken(SafeFileHandle tokenHandle)
    {
        TOKEN_ELEVATION elevation = default;
        uint returnLength = 0;
        if (!PInvoke.GetTokenInformation(
                tokenHandle,
                TOKEN_INFORMATION_CLASS.TokenElevation,
                &elevation,
                (uint)sizeof(TOKEN_ELEVATION),
                out returnLength))
        {
            bool accessDenied = Marshal.GetLastWin32Error() == (int)WIN32_ERROR.ERROR_ACCESS_DENIED;
            return new TokenProbeResult(false, accessDenied, false, 0, false);
        }

        uint integrityRid = TryReadIntegrityRid(tokenHandle);
        bool uiAccess = TryReadUiAccess(tokenHandle);
        return new TokenProbeResult(
            Succeeded: true,
            AccessDenied: false,
            TokenIsElevated: elevation.TokenIsElevated != 0,
            IntegrityRid: integrityRid,
            UiAccess: uiAccess);
    }

    private static uint TryReadIntegrityRid(SafeFileHandle tokenHandle)
    {
        uint needed = 0;
        _ = PInvoke.GetTokenInformation(
            tokenHandle,
            TOKEN_INFORMATION_CLASS.TokenIntegrityLevel,
            null,
            0,
            out needed);

        if (needed == 0 || needed > 4096)
        {
            return 0;
        }

        Span<byte> buffer = stackalloc byte[(int)needed];
        fixed (byte* ptr = buffer)
        {
            if (!PInvoke.GetTokenInformation(
                    tokenHandle,
                    TOKEN_INFORMATION_CLASS.TokenIntegrityLevel,
                    ptr,
                    needed,
                    out _))
            {
                return 0;
            }

            TOKEN_MANDATORY_LABEL* label = (TOKEN_MANDATORY_LABEL*)ptr;
            PSID sid = label->Label.Sid;
            if (sid.Value is null)
            {
                return 0;
            }

            byte* subCountPtr = PInvoke.GetSidSubAuthorityCount(sid);
            if (subCountPtr is null || *subCountPtr == 0)
            {
                return 0;
            }

            uint* ridPtr = PInvoke.GetSidSubAuthority(sid, (uint)(*subCountPtr - 1));
            return ridPtr is not null ? *ridPtr : 0;
        }
    }

    private static bool TryReadUiAccess(SafeFileHandle tokenHandle)
    {
        uint uiAccess = 0;
        return PInvoke.GetTokenInformation(
                tokenHandle,
                TOKEN_INFORMATION_CLASS.TokenUIAccess,
                &uiAccess,
                sizeof(uint),
                out _)
            && uiAccess != 0;
    }
}
