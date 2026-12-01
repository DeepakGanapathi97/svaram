using System.Text;
using Microsoft.Extensions.Time.Testing;
using Svaram.Models;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Tests.SystemServices;

/// <summary>Kills remaining non-trivial mutants across Svaram.System boundaries and guard clauses.</summary>
public sealed class SystemMutationKillerTests
{
    /// <summary>Verifies ClipboardFormatData and ClipboardSnapshot hash codes depend on every field.</summary>
    [Fact]
    public void ClipboardSnapshotAndFormatDataHashCodesReflectAllFields()
    {
        ClipboardFormatData baseFmt = new(13, "CF_UNICODETEXT", Encoding.UTF8.GetBytes("hello"));
        ClipboardFormatData sameFmt = new(13, "CF_UNICODETEXT", Encoding.UTF8.GetBytes("hello"));
        ClipboardFormatData diffId = new(14, "CF_UNICODETEXT", Encoding.UTF8.GetBytes("hello"));
        ClipboardFormatData diffName = new(13, "CF_TEXT", Encoding.UTF8.GetBytes("hello"));
        ClipboardFormatData diffBytes = new(13, "CF_UNICODETEXT", Encoding.UTF8.GetBytes("world"));

        Assert.Equal(baseFmt.GetHashCode(), sameFmt.GetHashCode());
        Assert.NotEqual(baseFmt.GetHashCode(), diffId.GetHashCode());
        Assert.NotEqual(baseFmt.GetHashCode(), diffName.GetHashCode());
        Assert.NotEqual(baseFmt.GetHashCode(), diffBytes.GetHashCode());

        ClipboardSnapshot snapA = new([baseFmt]);
        ClipboardSnapshot snapB = new([diffId]);
        Assert.NotEqual(snapA.GetHashCode(), snapB.GetHashCode());
    }

    /// <summary>Verifies ClipboardRestorePolicy and ModifierReleasePolicy argument and pre-cancellation guards.</summary>
    [Fact]
    public async Task ClipboardAndModifierPoliciesEnforceNullAndPreCancellationGuards()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using CancellationTokenSource cancelledCts = new();
        await cancelledCts.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            ClipboardRestorePolicy.RestoreIfUnchangedAsync(null!, null, 1u, false, null, ct));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ClipboardRestorePolicy.RestoreIfUnchangedAsync(new DummyClipboard(), null, 1u, false, null, cancelledCts.Token));

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            ModifierReleasePolicy.WaitForReleaseAsync(null!, null, ct));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ModifierReleasePolicy.WaitForReleaseAsync(() => false, null, cancelledCts.Token));
    }

    /// <summary>Verifies PastePolicy zero/negative PID guards and Studio actionTag formatting conditions.</summary>
    [Fact]
    public void PastePolicyHandlesZeroPidAndStudioActionTagBranches()
    {
        ActiveAppContext zeroPidExternal = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 0);
        ActiveAppContext negPidExternal = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: -1);

        Assert.False(PastePolicy.IsOwnApplication(zeroPidExternal, ownProcessId: 0));
        Assert.False(PastePolicy.IsOwnApplication(negPidExternal, ownProcessId: -1));

        PastePolicyDecision blankTagSmart = PastePolicy.Evaluate(
            DictationTarget.Studio,
            ActiveAppContext.Studio,
            ownProcessId: 100,
            ownWindowFocusedWithTextField: false,
            selectedTab: HubTab.Studio,
            autoPaste: true,
            targetElevated: false,
            foregroundMatchesTarget: true,
            mode: OutputMode.SmartContextual,
            actionTag: "   ");
        Assert.Equal(SystemStrings.AddedToStudio, blankTagSmart.PillStatusText);

        PastePolicyDecision taggedPolish = PastePolicy.Evaluate(
            DictationTarget.Studio,
            ActiveAppContext.Studio,
            ownProcessId: 100,
            ownWindowFocusedWithTextField: false,
            selectedTab: HubTab.Studio,
            autoPaste: true,
            targetElevated: false,
            foregroundMatchesTarget: true,
            mode: OutputMode.Polish,
            actionTag: "Executive Email");
        Assert.Equal(SystemStrings.AddedToStudio, taggedPolish.PillStatusText);
    }

    /// <summary>Verifies ContextSanitizer exact length limits, hex boundaries, URL port/bracket trimming, and budget guards.</summary>
    [Fact]
    public async Task ContextSanitizerKillsBoundaryHexAndBudgetMutants()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider fakeTime = new();

        // Exact 120-character document boundary vs 121 characters.
        string exact120 = "dir/" + new string('a', 116);
        string over121 = "dir/" + new string('a', 117);
        Assert.Equal(exact120, ContextSanitizer.SanitizeDocumentName(exact120));
        Assert.Equal(over121[1..], ContextSanitizer.SanitizeDocumentName(over121));

        // Exact hex decode boundaries ('0','9','a','f','A','F') and malformed trailing escapes.
        Assert.Equal("a\u0009\u00af\u00AF/name%0", ContextSanitizer.SanitizeDocumentName("https://example.com/a%09%c2%af%C2%AF/name%0"));
        Assert.Equal("bad%0g%0G%0:%0@", ContextSanitizer.SanitizeDocumentName("https://example.com/bad%0g%0G%0:%0@"));
        Assert.Equal("trailing%a", ContextSanitizer.SanitizeDocumentName("https://example.com/trailing%a"));

        // StripPort with trailing colon, IPv6 host without port, and file UNC root.
        Assert.Equal("example.com", ContextSanitizer.SanitizeDocumentName("https://example.com:"));
        Assert.Equal("[::1]", ContextSanitizer.SanitizeDocumentName("https://[::1]"));
        Assert.Equal("/", ContextSanitizer.SanitizeDocumentName("file:////fileserver/"));
        Assert.Equal("/", ContextSanitizer.SanitizeDocumentName(@"\\fileserver\/"));

        // Balanced surrounding text with huge selection and null length.
        string longText = new string('p', 650) + "SEL" + new string('s', 900);
        string withNullLen = ContextSanitizer.ExtractBalancedSurroundingText(longText, 650, null);
        Assert.Contains("SEL", withNullLen, StringComparison.Ordinal);
        string hugeSel = ContextSanitizer.ExtractBalancedSurroundingText(longText, 100, 900, 100, 100, 300);
        Assert.True(hugeSel.Length <= 310);

        // ExecuteWithBudgetAsync guards and exact 50ms boundary.
        ActiveAppContext baseline = new("Notepad", "notepad.exe", "Notes / Docs", processIdentifier: 7);
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            ContextSanitizer.ExecuteWithBudgetAsync(null!, _ => Task.FromResult(baseline), ContextSanitizer.DefaultCaptureBudget, fakeTime, ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            ContextSanitizer.ExecuteWithBudgetAsync(baseline, null!, ContextSanitizer.DefaultCaptureBudget, fakeTime, ct));

        using CancellationTokenSource preCanceled = new();
        await preCanceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ContextSanitizer.ExecuteWithBudgetAsync(baseline, _ => Task.FromResult(baseline), ContextSanitizer.DefaultCaptureBudget, fakeTime, preCanceled.Token));

        TaskCompletionSource<ActiveAppContext> exact50Tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<ActiveAppContext> exact50Task = ContextSanitizer.ExecuteWithBudgetAsync(
            baseline,
            _ => exact50Tcs.Task,
            ContextSanitizer.MinimumCaptureBudget,
            fakeTime,
            ct);
        fakeTime.Advance(TimeSpan.FromMilliseconds(49));
        Assert.False(exact50Task.IsCompleted);
        fakeTime.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(baseline, await exact50Task);
    }

    /// <summary>Verifies Indic virama conjunct boundaries at minimum and maximum consonant codepoints across scripts.</summary>
    [Theory]
    [InlineData("\u0915\u094D\u0915", "क\u094Dक")]
    [InlineData("\u0939\u094D\u0939", "ह\u094Dह")]
    [InlineData("\u0958\u094D\u0958", "\u0958\u094D\u0958")]
    [InlineData("\u095F\u094D\u095F", "\u095F\u094D\u095F")]
    [InlineData("\u0995\u09CD\u0995", "ক\u09CDক")]
    [InlineData("\u09B9\u09CD\u09B9", "হ\u09CDহ")]
    [InlineData("\u09DC\u09CD\u09DC", "\u09DC\u09CD\u09DC")]
    [InlineData("\u09DF\u09CD\u09DF", "\u09DF\u09CD\u09DF")]
    [InlineData("\u0C15\u0C4D\u0C15", "క\u0C4Dక")]
    [InlineData("\u0C39\u0C4D\u0C39", "హ\u0C4Dహ")]
    [InlineData("\u0B95\u0BCD\u0B95", "க\u0BCDக")]
    [InlineData("\u0BB9\u0BCD\u0BB9", "ஹ\u0BCDஹ")]
    [InlineData("\u0C95\u0CCD\u0C95", "ಕ\u0CCDಕ")]
    [InlineData("\u0CB9\u0CCD\u0CB9", "ಹ\u0CCDಹ")]
    [InlineData("\u0D15\u0D4D\u0D15", "ക\u0D4Dക")]
    [InlineData("\u0D3A\u0D4D\u0D3A", "\u0D3A\u0D4D\u0D3A")]
    public void IndicConjunctBoundariesAreNotSplitByCapSelectedText(string conjunct, string expectedFirstCluster)
    {
        string result = ContextSanitizer.CapSelectedText(conjunct + "x", maxChars: 1);
        Assert.Equal(expectedFirstCluster + "\n...[truncated]", result);
    }

    private sealed class DummyClipboard : IClipboard
    {
        public uint GetSequenceNumber() => 0;

        public Task<ClipboardSnapshot?> CaptureSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<ClipboardSnapshot?>(null);

        public Task<uint> SetTextAsync(string text, bool excludeFromHistory = true, CancellationToken cancellationToken = default) =>
            Task.FromResult(0u);

        public Task<bool> RestoreSnapshotAsync(ClipboardSnapshot snapshot, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
