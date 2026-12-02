using FsCheck.Xunit;
using Svaram.Models;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Property tests verifying browser address sanitization and baseline context building never throw, are deterministic, and hold invariants.</summary>
public sealed class BrowserAddressBarSanitizerPropertyTests
{
    private static readonly string[] AdversarialUrls =
    [
        string.Empty,
        "\0",
        "\uD800",
        "https://github.com/org/repo/pull/42?token=secret123#diff-1",
        "github.com/org/repo/pull/42?token=secret123#diff-1",
        "example.com?secret=abc#section",
        "file:///C:/Users/Dev/Projects/svaram/App.cs?token=1#L12",
        "https://example.com/नमस्ते/తెలుగు/👩‍🔬/e\u0301?q=hidden#frag",
        "?only_query=secret",
        "#only_fragment",
    ];

    /// <summary>Verifies browser address sanitization never throws, is stable when run twice, and strips query and fragment tokens.</summary>
    [Property(MaxTest = 1000)]
    public void BrowserAddressSanitizeNeverThrowsIsStableAndStripsQueryAndFragment(
        string? raw,
        byte variant,
        string? secretPart)
    {
        string prefix = AdversarialUrls[variant % AdversarialUrls.Length];
        string safeSecret = string.IsNullOrEmpty(secretPart)
            ? "topsecret"
            : secretPart.Replace('\r', '_').Replace('\n', '_').Replace('\t', '_').Trim();
        if (safeSecret.Length == 0)
        {
            safeSecret = "topsecret";
        }

        bool appendedQueryAndFragment = (variant & 1) == 1;
        string candidate = appendedQueryAndFragment
            ? $"{prefix}?token={safeSecret}#frag-{safeSecret}"
            : raw ?? string.Empty;

        string first = BrowserAddressBarSanitizer.Sanitize(candidate);
        string second = BrowserAddressBarSanitizer.Sanitize(candidate);

        Assert.NotNull(first);
        Assert.Equal(first, second);
        Assert.Equal(first.Trim(), first);
        Assert.DoesNotContain('\n', first);
        Assert.DoesNotContain('\r', first);
        Assert.DoesNotContain('\t', first);

        if (appendedQueryAndFragment)
        {
            Assert.DoesNotContain('?', first);
            Assert.DoesNotContain('#', first);
            Assert.DoesNotContain($"token={safeSecret}", first, StringComparison.Ordinal);
            Assert.DoesNotContain($"frag-{safeSecret}", first, StringComparison.Ordinal);
            Assert.Equal(first, BrowserAddressBarSanitizer.Sanitize(first));
        }
    }

    /// <summary>Verifies baseline context projection never throws, is deterministic, and strips own-window titles.</summary>
    [Property(MaxTest = 1000)]
    public void BaselineMappingNeverThrowsIsDeterministicAndProtectsOwnWindow(
        int pid,
        int ownPid,
        string? exeName,
        string? fileDescription,
        string? windowTitle,
        string? aumid,
        bool isFrameHost)
    {
        int safePid = pid == int.MinValue ? 0 : Math.Abs(pid);
        int safeOwnPid = ownPid == int.MinValue ? 1 : Math.Abs(ownPid);
        PlatformWindowProcessSnapshot snapshot = new(
            WindowHandle: new IntPtr(Math.Max(1, safePid)),
            ProcessId: safePid,
            ImagePath: exeName ?? string.Empty,
            ExecutableName: exeName ?? string.Empty,
            FileDescription: fileDescription ?? string.Empty,
            WindowTitle: windowTitle ?? string.Empty,
            ApplicationUserModelId: aumid ?? string.Empty,
            IsApplicationFrameHost: isFrameHost);

        (ActiveAppContext first, bool firstSkip) = UiaContextReader.BuildBaselineFromSnapshot(snapshot, safeOwnPid, foregroundWatcher: null);
        (ActiveAppContext second, bool secondSkip) = UiaContextReader.BuildBaselineFromSnapshot(snapshot, safeOwnPid, foregroundWatcher: null);

        Assert.Equal(first, second);
        Assert.Equal(firstSkip, secondSkip);
        Assert.NotNull(first.AppName);
        Assert.NotNull(first.BundleId);
        Assert.NotNull(first.Category);
        Assert.NotNull(first.WindowTitle);
        Assert.False(first.IsSecureField);
        Assert.Equal(string.Empty, first.SelectedText);
        Assert.Equal(string.Empty, first.SurroundingText);

        if (safePid > 0 && safePid == safeOwnPid)
        {
            Assert.True(firstSkip);
            Assert.Equal(string.Empty, first.WindowTitle);
        }
    }
}
