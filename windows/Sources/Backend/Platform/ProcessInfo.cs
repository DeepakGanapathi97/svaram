using Svaram.SystemServices;

namespace Svaram.Platform;

/// <summary>Queries Windows process token elevation and integrity levels to detect UIPI paste restrictions.</summary>
public sealed class ProcessInfo : IProcessInfo
{
    private readonly IProcessInterop _interop;
    private readonly Lazy<TokenProbeResult> _ownToken;

    /// <summary>Initializes a new <see cref="ProcessInfo"/> querying real Win32 process tokens.</summary>
    public ProcessInfo()
        : this(new Win32ProcessInterop())
    {
    }

    internal ProcessInfo(IProcessInterop interop)
    {
        _interop = interop ?? throw new ArgumentNullException(nameof(interop));
        CurrentProcessId = _interop.GetCurrentProcessId();
        _ownToken = new Lazy<TokenProbeResult>(_interop.ProbeCurrentProcessToken, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <inheritdoc />
    public int CurrentProcessId { get; }

    /// <inheritdoc />
    public bool IsCurrentProcessElevated => _ownToken.Value.TokenIsElevated;

    /// <inheritdoc />
    public bool IsProcessElevated(int processId)
    {
        if (processId <= 0 || processId == CurrentProcessId)
        {
            return false;
        }

        TokenProbeResult target = _interop.ProbeTargetProcessToken(processId);
        if (target.AccessDenied)
        {
            return true;
        }

        if (!target.Succeeded)
        {
            return false;
        }

        TokenProbeResult own = _ownToken.Value;
        if (own.Succeeded && target.IntegrityRid > 0 && own.IntegrityRid > 0 && target.IntegrityRid > own.IntegrityRid)
        {
            return true;
        }

        if (target.UiAccess && own.Succeeded && !own.UiAccess && !own.TokenIsElevated)
        {
            return true;
        }

        return target.TokenIsElevated && !own.TokenIsElevated;
    }
}
