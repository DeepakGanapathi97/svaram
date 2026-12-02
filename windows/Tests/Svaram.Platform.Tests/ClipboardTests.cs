using System.ComponentModel;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using Svaram.SystemServices;
using Xunit;

namespace Svaram.Platform.Tests;

/// <summary>Verifies ClipboardTransaction retry, format filtering, history exclusion flags, and WindowsClipboard lifecycle with fakes.</summary>
public sealed class ClipboardTests
{
    /// <summary>
    /// Ports Swift AccessibilityAndHotkeyTests.pasteboardSnapshotRoundtrip:
    /// captures restorable formats, writes dictated text with history exclusion flags, and restores multi-format items intact.
    /// </summary>
    [Fact]
    [Trait("Parity", "AccessibilityAndHotkeyTests.pasteboardSnapshotRoundtrip")]
    public async Task CaptureSetTextAndRestoreRoundtripsRestorableFormatsAndExclusionFlags()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboardInterop interop = new();

        uint htmlFmt = interop.RegisterClipboardFormat("HTML Format");
        uint rtfFmt = interop.RegisterClipboardFormat("Rich Text Format");
        uint pngFmt = interop.RegisterClipboardFormat("PNG");
        uint unsupportedOleFmt = interop.RegisterClipboardFormat("Ole Private Data");

        byte[] unicodeBytes = Encoding.Unicode.GetBytes("rich text backup\0");
        byte[] hdropBytes = [0x14, 0x00, 0x00, 0x00, 0x01, 0x02, 0x03, 0x04];
        byte[] dibBytes = [0x28, 0x00, 0x00, 0x00, 0x10, 0x00, 0x00, 0x00];
        byte[] dibV5Bytes = [0x7C, 0x00, 0x00, 0x00, 0x20, 0x00, 0x00, 0x00];
        byte[] htmlBytes = Encoding.UTF8.GetBytes("Version:0.9\r\n<b>Hi</b>");
        byte[] rtfBytes = Encoding.ASCII.GetBytes(@"{\rtf1\ansi Hi}");
        byte[] pngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        interop.SetClipboardSlot(ClipboardTransaction.CfUnicodeText, unicodeBytes);
        interop.SetClipboardSlot(ClipboardTransaction.CfHDrop, hdropBytes);
        interop.SetClipboardSlot(ClipboardTransaction.CfDib, dibBytes);
        interop.SetClipboardSlot(ClipboardTransaction.CfDibV5, dibV5Bytes);
        interop.SetClipboardSlot(htmlFmt, htmlBytes);
        interop.SetClipboardSlot(rtfFmt, rtfBytes);
        interop.SetClipboardSlot(pngFmt, pngBytes);
        // Non-restorable formats (e.g. GDI CF_BITMAP = 2, Ole Private Data) must be skipped.
        interop.SetClipboardSlot(2u, [0xAA, 0xBB]);
        interop.SetClipboardSlot(unsupportedOleFmt, [0xCC, 0xDD]);

        WindowsClipboard clipboard = new(interop, time);

        ClipboardSnapshot? snapshot = await clipboard.CaptureSnapshotAsync(ct);
        Assert.NotNull(snapshot);
        Assert.Equal(7, snapshot.Entries.Count);
        Assert.Equal(
            [
                "CF_UNICODETEXT",
                "CF_HDROP",
                "CF_DIB",
                "CF_DIBV5",
                "HTML Format",
                "Rich Text Format",
                "PNG",
            ],
            snapshot.Entries.Select(e => e.FormatName).ToArray());

        uint seqAfterWrite = await clipboard.SetTextAsync("temporary dictated paste", excludeFromHistory: true, ct);
        Assert.Equal(seqAfterWrite, clipboard.GetSequenceNumber());

        Assert.Equal(
            Encoding.Unicode.GetBytes("temporary dictated paste\0"),
            interop.GetWrittenBytes(ClipboardTransaction.CfUnicodeText));
        Assert.Equal(
            [1, 0, 0, 0],
            interop.GetWrittenBytes(interop.RegisterClipboardFormat(ClipboardTransaction.ExcludeFromMonitorProcessingFormatName)));
        Assert.Equal(
            [0, 0, 0, 0],
            interop.GetWrittenBytes(interop.RegisterClipboardFormat(ClipboardTransaction.CanIncludeInClipboardHistoryFormatName)));
        Assert.Equal(
            [0, 0, 0, 0],
            interop.GetWrittenBytes(interop.RegisterClipboardFormat(ClipboardTransaction.CanUploadToCloudClipboardFormatName)));

        Assert.True(await clipboard.RestoreSnapshotAsync(snapshot, ct));
        Assert.Equal(unicodeBytes, interop.GetWrittenBytes(ClipboardTransaction.CfUnicodeText));
        Assert.Equal(hdropBytes, interop.GetWrittenBytes(ClipboardTransaction.CfHDrop));
        Assert.Equal(dibBytes, interop.GetWrittenBytes(ClipboardTransaction.CfDib));
        Assert.Equal(dibV5Bytes, interop.GetWrittenBytes(ClipboardTransaction.CfDibV5));
        Assert.Equal(htmlBytes, interop.GetWrittenBytes(htmlFmt));
        Assert.Equal(rtfBytes, interop.GetWrittenBytes(rtfFmt));
        Assert.Equal(pngBytes, interop.GetWrittenBytes(pngFmt));
    }

    /// <summary>Verifies ClipboardRestorePolicy integrates with WindowsClipboard across FakeTimeProvider 500ms delay.</summary>
    [Fact]
    [Trait("Parity", "AccessibilityAndHotkeyTests.pasteboardSnapshotRoundtrip")]
    public async Task RestoreWithFakeTimeProviderWaits500MsAndPreservesOriginalBytes()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboardInterop interop = new();
        uint pngFmt = interop.RegisterClipboardFormat("PNG");
        byte[] originalPng = [0x89, 0x50, 0x4E, 0x47, 0x01, 0x02];
        interop.SetClipboardSlot(ClipboardTransaction.CfUnicodeText, Encoding.Unicode.GetBytes("before\0"));
        interop.SetClipboardSlot(pngFmt, originalPng);

        WindowsClipboard clipboard = new(interop, time);
        ClipboardSnapshot? snapshot = await clipboard.CaptureSnapshotAsync(ct);
        Assert.NotNull(snapshot);

        uint writtenSeq = await clipboard.SetTextAsync("dictated", excludeFromHistory: true, ct);
        Assert.Null(interop.GetWrittenBytes(pngFmt));

        Task<bool> restoreTask = ClipboardRestorePolicy.RestoreIfUnchangedAsync(
            clipboard,
            snapshot,
            writtenSeq,
            restoreClipboardSetting: true,
            timeProvider: time,
            cancellationToken: ct);

        time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.False(restoreTask.IsCompleted);

        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(await restoreTask);

        Assert.Equal(Encoding.Unicode.GetBytes("before\0"), interop.GetWrittenBytes(ClipboardTransaction.CfUnicodeText));
        Assert.Equal(originalPng, interop.GetWrittenBytes(pngFmt));
        Assert.Equal(0, interop.OpenTransactionsCount);
        Assert.Equal(0, interop.LiveOwnerWindowsCount);
    }

    /// <summary>Verifies OpenClipboard busy retries succeed within budget, throw on exhaustion, and cancel cleanly.</summary>
    [Fact]
    public async Task OpenClipboardRetriesWhenBusyAndRespectsTimeoutAndCancellation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboardInterop interop = new();
        WindowsClipboard clipboard = new(interop, time);

        // Fails 3 times with ERROR_ACCESS_DENIED (5), succeeds on 4th attempt (3 x 15ms = 45ms).
        interop.RemainingOpenFailures = 3;
        Task<uint> retryTask = clipboard.SetTextAsync("after retry", excludeFromHistory: false, ct);
        for (int i = 0; i < 3; i++)
        {
            Assert.False(retryTask.IsCompleted);
            time.Advance(ClipboardTransaction.OpenRetryDelay);
        }

        uint seq = await retryTask;
        Assert.True(seq > 0);
        Assert.Equal(4, interop.OpenAttemptCount);
        Assert.Equal(0, interop.LiveOwnerWindowsCount);
        Assert.Null(interop.GetWrittenBytes(interop.RegisterClipboardFormat(ClipboardTransaction.CanIncludeInClipboardHistoryFormatName)));

        // Exhausts all MaxOpenAttempts -> throws Win32Exception for SetTextAsync & CaptureSnapshotAsync; returns false for Restore.
        interop.ResetCounters();
        interop.RemainingOpenFailures = ClipboardTransaction.MaxOpenAttempts + 5;
        Task<uint> exhaustWrite = clipboard.SetTextAsync("fail", excludeFromHistory: true, ct);
        for (int i = 0; i < ClipboardTransaction.MaxOpenAttempts - 1; i++)
        {
            Assert.False(exhaustWrite.IsCompleted);
            time.Advance(ClipboardTransaction.OpenRetryDelay);
        }

        await Assert.ThrowsAsync<Win32Exception>(() => exhaustWrite);
        Assert.Equal(ClipboardTransaction.MaxOpenAttempts, interop.OpenAttemptCount);
        Assert.Equal(0, interop.LiveOwnerWindowsCount);

        interop.ResetCounters();
        interop.RemainingOpenFailures = ClipboardTransaction.MaxOpenAttempts;
        Task<ClipboardSnapshot?> exhaustCapture = clipboard.CaptureSnapshotAsync(ct);
        for (int i = 0; i < ClipboardTransaction.MaxOpenAttempts - 1; i++)
        {
            time.Advance(ClipboardTransaction.OpenRetryDelay);
        }

        await Assert.ThrowsAsync<Win32Exception>(() => exhaustCapture);

        interop.ResetCounters();
        interop.RemainingOpenFailures = ClipboardTransaction.MaxOpenAttempts;
        ClipboardSnapshot nonEmpty = new([new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("x\0"))]);
        Task<bool> exhaustRestore = clipboard.RestoreSnapshotAsync(nonEmpty, ct);
        for (int i = 0; i < ClipboardTransaction.MaxOpenAttempts - 1; i++)
        {
            time.Advance(ClipboardTransaction.OpenRetryDelay);
        }

        Assert.False(await exhaustRestore);

        // Cancellation mid-retry throws OperationCanceledException without leaking owner windows.
        interop.ResetCounters();
        interop.RemainingOpenFailures = 10;
        using CancellationTokenSource cts = new();
        Task<uint> cancelledWrite = clipboard.SetTextAsync("cancel me", excludeFromHistory: true, cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelledWrite);
        Assert.Equal(0, interop.LiveOwnerWindowsCount);
    }

    /// <summary>Verifies empty input, large payloads, Unicode (Hindi, Telugu, emoji, combining marks), and format-cap edges.</summary>
    [Fact]
    public async Task HandlesEmptyTextEmptyClipboardUnicodeAndMaximumPayloadBounds()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboardInterop interop = new();
        WindowsClipboard clipboard = new(interop, time);

        // Empty clipboard -> null snapshot.
        Assert.Null(await clipboard.CaptureSnapshotAsync(ct));

        // Empty snapshot restore -> false without emptying clipboard.
        await clipboard.SetTextAsync("keep", excludeFromHistory: false, ct);
        uint seqBefore = clipboard.GetSequenceNumber();
        Assert.False(await clipboard.RestoreSnapshotAsync(new ClipboardSnapshot([]), ct));
        Assert.Equal(seqBefore, clipboard.GetSequenceNumber());

        // Empty text -> valid null-terminated UTF-16LE buffer [0x00, 0x00].
        await clipboard.SetTextAsync(string.Empty, excludeFromHistory: true, ct);
        Assert.Equal(new byte[] { 0x00, 0x00 }, interop.GetWrittenBytes(ClipboardTransaction.CfUnicodeText));

        // Null text / snapshot guards.
        await Assert.ThrowsAsync<ArgumentNullException>(() => clipboard.SetTextAsync(null!, true, ct));
        await Assert.ThrowsAsync<ArgumentNullException>(() => clipboard.RestoreSnapshotAsync(null!, ct));

        // Multilingual Unicode (Hindi, Telugu, emoji ZWJ sequence, combining marks).
        const string multilingual = "नमस्ते తెలుగు 🚀👩‍🔬 café\u0301";
        await clipboard.SetTextAsync(multilingual, excludeFromHistory: true, ct);
        Assert.Equal(
            Encoding.Unicode.GetBytes(multilingual + "\0"),
            interop.GetWrittenBytes(ClipboardTransaction.CfUnicodeText));

        // Large text (100,000 chars) roundtrips intact.
        string huge = new string('अ', 100_000);
        await clipboard.SetTextAsync(huge, excludeFromHistory: false, ct);
        ClipboardSnapshot? hugeSnap = await clipboard.CaptureSnapshotAsync(ct);
        Assert.NotNull(hugeSnap);
        Assert.Equal((100_000 + 1) * 2, hugeSnap.Entries[0].Data.Length);

        // ReadFormatData respects MaxFormatPayloadBytes limit and skips zero-byte/null entries cleanly.
        interop.SetClipboardSlot(ClipboardTransaction.CfDib, []);
        interop.ReportedMaxReadLimitObserved = 0;
        _ = await clipboard.CaptureSnapshotAsync(ct);
        Assert.Equal(ClipboardTransaction.MaxFormatPayloadBytes, interop.ReportedMaxReadLimitObserved);
    }

    /// <summary>Verifies SetClipboardData failure rolls back safely without leaking handles and concurrent operations stay serialized.</summary>
    [Fact]
    public async Task WriteFailureAndConcurrentOperationsMaintainClipboardConsistency()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        FakeTimeProvider time = new();
        FakeClipboardInterop interop = new();
        WindowsClipboard clipboard = new(interop, time);

        interop.FailNextSetData = true;
        await Assert.ThrowsAsync<Win32Exception>(() => clipboard.SetTextAsync("boom", excludeFromHistory: true, ct));
        Assert.Equal(0, interop.OpenTransactionsCount);
        Assert.Equal(0, interop.LiveOwnerWindowsCount);

        interop.FailNextSetData = false;
        Task<uint>[] tasks = Enumerable.Range(0, 10)
            .Select(i => clipboard.SetTextAsync($"item-{i}", excludeFromHistory: i % 2 == 0, ct))
            .ToArray();
        uint[] seqs = await Task.WhenAll(tasks);
        Assert.Equal(10, seqs.Distinct().Count());
        Assert.Equal(0, interop.OpenTransactionsCount);

        // EmptyClipboard failures throw in WriteText and return false in RestoreSnapshot.
        interop.FailNextEmptyClipboard = true;
        await Assert.ThrowsAsync<Win32Exception>(() => clipboard.SetTextAsync("empty-fail", excludeFromHistory: true, ct));

        interop.FailNextEmptyClipboard = true;
        ClipboardSnapshot nonEmptySnap = new([new ClipboardFormatData(13, "CF_UNICODETEXT", Encoding.Unicode.GetBytes("x\0"))]);
        Assert.False(await clipboard.RestoreSnapshotAsync(nonEmptySnap, ct));

        // Restore skips entries with unresolved zero format id and empty format name, restores valid entries.
        ClipboardSnapshot mixedSnap = new(
        [
            new ClipboardFormatData(0, string.Empty, new byte[] { 1, 2, 3 }),
            new ClipboardFormatData(0, "com.svaram.custom", new byte[] { 4, 5, 6 }),
        ]);
        Assert.True(await clipboard.RestoreSnapshotAsync(mixedSnap, ct));

        // All-invalid snapshot entries -> returns false.
        ClipboardSnapshot invalidOnly = new([new ClipboardFormatData(0, string.Empty, new byte[] { 1 })]);
        Assert.False(await clipboard.RestoreSnapshotAsync(invalidOnly, ct));

        // Double Dispose and post-Dispose guards.
        clipboard.Dispose();
        clipboard.Dispose();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => clipboard.CaptureSnapshotAsync(ct));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => clipboard.SetTextAsync("after-dispose", true, ct));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => clipboard.RestoreSnapshotAsync(nonEmptySnap, ct));
    }

    private sealed class FakeClipboardInterop : IClipboardInterop
    {
        private readonly Lock _sync = new();
        private readonly Dictionary<string, uint> _registeredFormats = new(StringComparer.Ordinal);
        private readonly Dictionary<uint, byte[]> _formats = [];
        private uint _nextRegisteredId = 0xC000;
        private uint _sequenceNumber = 1;
        private int _openTransactions;
        private int _liveOwnerWindows;

        public int RemainingOpenFailures { get; set; }
        public int OpenAttemptCount { get; private set; }
        public bool FailNextSetData { get; set; }
        public bool FailNextEmptyClipboard { get; set; }
        public int ReportedMaxReadLimitObserved { get; set; }
        public int OpenTransactionsCount => Volatile.Read(ref _openTransactions);
        public int LiveOwnerWindowsCount => Volatile.Read(ref _liveOwnerWindows);

        public void ResetCounters()
        {
            OpenAttemptCount = 0;
            RemainingOpenFailures = 0;
        }

        public void SetClipboardSlot(uint formatId, byte[] bytes)
        {
            lock (_sync)
            {
                _formats[formatId] = bytes;
            }
        }

        public byte[]? GetWrittenBytes(uint formatId)
        {
            lock (_sync)
            {
                return _formats.TryGetValue(formatId, out byte[]? bytes) ? bytes.ToArray() : null;
            }
        }

        public uint GetClipboardSequenceNumber()
        {
            lock (_sync)
            {
                return _sequenceNumber;
            }
        }

        public uint RegisterClipboardFormat(string formatName)
        {
            lock (_sync)
            {
                if (_registeredFormats.TryGetValue(formatName, out uint existing))
                {
                    return existing;
                }

                uint id = _nextRegisteredId++;
                _registeredFormats[formatName] = id;
                return id;
            }
        }

        public nint CreateMessageOnlyOwnerWindow()
        {
            int next = Interlocked.Increment(ref _liveOwnerWindows);
            return new nint(1000 + next);
        }

        public void DestroyWindow(nint hwnd)
        {
            if (hwnd != 0)
            {
                Interlocked.Decrement(ref _liveOwnerWindows);
            }
        }

        public bool OpenClipboard(nint ownerHwnd, out int lastError)
        {
            _ = ownerHwnd;
            OpenAttemptCount++;
            if (RemainingOpenFailures > 0)
            {
                RemainingOpenFailures--;
                lastError = 5; // ERROR_ACCESS_DENIED
                return false;
            }

            Interlocked.Increment(ref _openTransactions);
            lastError = 0;
            return true;
        }

        public void CloseClipboard() => Interlocked.Decrement(ref _openTransactions);

        public bool EmptyClipboard()
        {
            if (FailNextEmptyClipboard)
            {
                FailNextEmptyClipboard = false;
                return false;
            }

            lock (_sync)
            {
                _formats.Clear();
                _sequenceNumber++;
                return true;
            }
        }

        public IReadOnlyList<uint> EnumerateFormats()
        {
            lock (_sync)
            {
                return _formats.Keys.ToArray();
            }
        }

        public byte[]? ReadFormatData(uint formatId, int maxBytes)
        {
            ReportedMaxReadLimitObserved = maxBytes;
            lock (_sync)
            {
                if (!_formats.TryGetValue(formatId, out byte[]? data) || data.Length == 0)
                {
                    return null;
                }

                return data.Length <= maxBytes ? data.ToArray() : data[..maxBytes];
            }
        }

        public bool WriteFormatData(uint formatId, ReadOnlySpan<byte> data)
        {
            if (FailNextSetData)
            {
                FailNextSetData = false;
                return false;
            }

            lock (_sync)
            {
                _formats[formatId] = data.ToArray();
                _sequenceNumber++;
                return true;
            }
        }
    }
}
