using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies ProcessInfo UIPI token elevation checks, access-denied fallback, and own-token comparison.</summary>
public sealed class ProcessInfoTests
{
    /// <summary>
    /// Ports UIPI elevation fallback intent from AppState+VoiceSession.deliverOutput:
    /// detects elevated targets and ERROR_ACCESS_DENIED via OpenProcessToken/TokenElevation compared with own token.
    /// </summary>
    [Fact]
    [Trait("Parity", "AppState+VoiceSession.deliverOutput")]
    public void NonElevatedSvaramTreatsElevatedAndAccessDeniedTargetsAsElevated()
    {
        FakeProcessInterop interop = new()
        {
            CurrentPid = 1000,
            CurrentToken = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: false, IntegrityRid: 0x2000, UiAccess: false),
        };
        interop.TargetTokens[2000] = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: false, IntegrityRid: 0x2000, UiAccess: false);
        interop.TargetTokens[3000] = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: true, IntegrityRid: 0x3000, UiAccess: false);
        interop.TargetTokens[4000] = new TokenProbeResult(Succeeded: false, AccessDenied: true, TokenIsElevated: false, IntegrityRid: 0, UiAccess: false);
        interop.TargetTokens[5000] = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: false, IntegrityRid: 0x2010, UiAccess: true);
        interop.TargetTokens[6000] = new TokenProbeResult(Succeeded: false, AccessDenied: false, TokenIsElevated: false, IntegrityRid: 0, UiAccess: false);

        ProcessInfo processInfo = new(interop);

        Assert.Equal(1000, processInfo.CurrentProcessId);
        Assert.False(processInfo.IsCurrentProcessElevated);
        Assert.False(processInfo.IsProcessElevated(0));
        Assert.False(processInfo.IsProcessElevated(-42));
        Assert.False(processInfo.IsProcessElevated(1000));
        Assert.False(processInfo.IsProcessElevated(2000));
        Assert.True(processInfo.IsProcessElevated(3000));
        Assert.True(processInfo.IsProcessElevated(4000)); // ERROR_ACCESS_DENIED counts as elevated
        Assert.True(processInfo.IsProcessElevated(5000)); // UIAccess / higher integrity blocks UIPI
        Assert.False(processInfo.IsProcessElevated(6000)); // Exited / missing PID does not count as elevated
    }

    /// <summary>Verifies an elevated Svaram instance compares target privilege against its own token for UIPI.</summary>
    [Fact]
    public void ElevatedSvaramPermitsSamePrivilegeAdminTargetsWhileBlockingHigherSystemOrDeniedTargets()
    {
        FakeProcessInterop interop = new()
        {
            CurrentPid = 1000,
            CurrentToken = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: true, IntegrityRid: 0x3000, UiAccess: false),
        };
        interop.TargetTokens[2000] = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: false, IntegrityRid: 0x2000, UiAccess: false);
        interop.TargetTokens[3000] = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: true, IntegrityRid: 0x3000, UiAccess: false);
        interop.TargetTokens[4000] = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: true, IntegrityRid: 0x4000, UiAccess: false);
        interop.TargetTokens[5000] = new TokenProbeResult(Succeeded: false, AccessDenied: true, TokenIsElevated: false, IntegrityRid: 0, UiAccess: false);

        ProcessInfo processInfo = new(interop);

        Assert.True(processInfo.IsCurrentProcessElevated);
        Assert.False(processInfo.IsProcessElevated(1000)); // Own PID never self-blocked
        Assert.False(processInfo.IsProcessElevated(2000)); // Medium target reachable from High
        Assert.False(processInfo.IsProcessElevated(3000)); // Same-level High target reachable from High
        Assert.True(processInfo.IsProcessElevated(4000));  // System (0x4000) > High (0x3000) blocked by UIPI
        Assert.True(processInfo.IsProcessElevated(5000));  // Access denied still counts as elevated

        // When own token probe fails, elevated target still falls back to target.TokenIsElevated check.
        FakeProcessInterop failingOwnInterop = new()
        {
            CurrentPid = 1000,
            CurrentToken = new TokenProbeResult(Succeeded: false, AccessDenied: false, TokenIsElevated: false, IntegrityRid: 0, UiAccess: false),
        };
        failingOwnInterop.TargetTokens[7000] = new TokenProbeResult(Succeeded: true, AccessDenied: false, TokenIsElevated: true, IntegrityRid: 0x3000, UiAccess: false);
        ProcessInfo fallbackInfo = new(failingOwnInterop);
        Assert.False(fallbackInfo.IsCurrentProcessElevated);
        Assert.True(fallbackInfo.IsProcessElevated(7000));
    }

    private sealed class FakeProcessInterop : IProcessInterop
    {
        public int CurrentPid { get; set; } = 1000;
        public TokenProbeResult CurrentToken { get; set; }
        public Dictionary<int, TokenProbeResult> TargetTokens { get; } = [];

        public int GetCurrentProcessId() => CurrentPid;

        public TokenProbeResult ProbeCurrentProcessToken() => CurrentToken;

        public TokenProbeResult ProbeTargetProcessToken(int processId) =>
            TargetTokens.TryGetValue(processId, out TokenProbeResult result)
                ? result
                : new TokenProbeResult(Succeeded: false, AccessDenied: false, TokenIsElevated: false, IntegrityRid: 0, UiAccess: false);
    }
}
