using System.Text;
using Svaram.Models;
using Svaram.Stores;
using Xunit;

namespace Svaram.Tests.Stores;

/// <summary>Verifies AtomicFile temp-then-move atomicity, crash safety, corrupt-file preservation, and cancellation.</summary>
public sealed class AtomicFileTests
{
    /// <summary>Verifies writes go through .tmp and leave no leftover .tmp files.</summary>
    [Fact]
    public async Task WriteTextAndBytesLeaveNoTempFiles()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        const string sample = "नमस्ते తెలుగు 🚀 e\u0301\nLine 2";
        await AtomicFile.WriteTextAsync(scope.Paths.StudioDraftFilePath, sample, ct);

        Assert.True(File.Exists(scope.Paths.StudioDraftFilePath));
        Assert.False(File.Exists(scope.Paths.StudioDraftFilePath + ".tmp"));
        byte[] rawBytes = await File.ReadAllBytesAsync(scope.Paths.StudioDraftFilePath, ct);
        Assert.False(rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF);
        Assert.Equal(sample, await AtomicFile.ReadTextOrEmptyAsync(scope.Paths.StudioDraftFilePath, scope.Time, ct));
    }

    /// <summary>Verifies a simulated crash between temp write and move leaves the previous target file intact.</summary>
    [Fact]
    public async Task SimulatedCrashBetweenTempWriteAndMovePreservesPreviousFile()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        byte[] original = "original-valid-content"u8.ToArray();
        byte[] replacement = "replacement-new-content"u8.ToArray();
        await AtomicFile.WriteBytesAsync(scope.Paths.SettingsFilePath, original, ct);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AtomicFile.WriteBytesAsync(
                scope.Paths.SettingsFilePath,
                replacement,
                () => throw new InvalidOperationException("Simulated power loss before move"),
                ct));

        byte[] actual = await File.ReadAllBytesAsync(scope.Paths.SettingsFilePath, ct);
        Assert.Equal(original, actual);
        Assert.False(File.Exists(scope.Paths.SettingsFilePath + ".tmp"));

        // Subsequent clean write succeeds cleanly.
        await AtomicFile.WriteBytesAsync(scope.Paths.SettingsFilePath, replacement, ct);
        Assert.Equal(replacement, await File.ReadAllBytesAsync(scope.Paths.SettingsFilePath, ct));
    }

    /// <summary>Verifies corrupt JSON is moved once to a timestamped .corrupt backup and returns default.</summary>
    [Fact]
    public async Task CorruptJsonIsPreservedOnceWithUtcTimestampAndReturnsEmpty()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 17, 53, 42, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;

        byte[] corruptBytes = "{ not valid json"u8.ToArray();
        await File.WriteAllBytesAsync(scope.Paths.HistoryFilePath, corruptBytes, ct);

        (List<DictationRecord>? value, bool fileExisted, bool wasCorrupt) = await AtomicFile.ReadJsonAsync(
            scope.Paths.HistoryFilePath,
            SvaramJsonContext.Default.ListDictationRecord,
            scope.Time,
            ct);

        Assert.Null(value);
        Assert.True(fileExisted);
        Assert.True(wasCorrupt);
        Assert.False(File.Exists(scope.Paths.HistoryFilePath));

        string expectedBackup = scope.Paths.HistoryFilePath + ".corrupt-20261130175342";
        Assert.True(File.Exists(expectedBackup));
        Assert.Equal(corruptBytes, await File.ReadAllBytesAsync(expectedBackup, ct));

        // Second read sees missing file and creates no duplicate .corrupt file.
        scope.Time.Advance(TimeSpan.FromSeconds(5));
        (List<DictationRecord>? secondValue, bool secondExisted, bool secondCorrupt) = await AtomicFile.ReadJsonAsync(
            scope.Paths.HistoryFilePath,
            SvaramJsonContext.Default.ListDictationRecord,
            scope.Time,
            ct);

        Assert.Null(secondValue);
        Assert.False(secondExisted);
        Assert.False(secondCorrupt);
        string[] corruptFiles = Directory.GetFiles(scope.RootDirectory, "*.corrupt-*");
        Assert.Single(corruptFiles);
    }

    /// <summary>Verifies a top-level JSON null literal is treated as corrupt and quarantined.</summary>
    [Fact]
    public async Task TopLevelNullJsonIsTreatedAsCorrupt()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;

        await File.WriteAllTextAsync(scope.Paths.UsageFilePath, "null", Encoding.UTF8, ct);
        (List<UsageEvent>? value, bool fileExisted, bool wasCorrupt) = await AtomicFile.ReadJsonAsync(
            scope.Paths.UsageFilePath,
            SvaramJsonContext.Default.ListUsageEvent,
            scope.Time,
            ct);

        Assert.Null(value);
        Assert.True(fileExisted);
        Assert.True(wasCorrupt);
        Assert.True(File.Exists(scope.Paths.UsageFilePath + ".corrupt-20261130080000"));
    }

    /// <summary>Verifies same-second multiple corrupt files preserve all backups without throwing or overwriting.</summary>
    [Fact]
    public async Task SameSecondMultipleCorruptFilesDoNotOverwriteFirstBackup()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 9, 10, 11, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;

        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, "{bad1", Encoding.UTF8, ct);
        _ = await AtomicFile.ReadJsonAsync(
            scope.Paths.HistoryFilePath,
            SvaramJsonContext.Default.ListDictationRecord,
            scope.Time,
            ct);

        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, "{bad2", Encoding.UTF8, ct);
        _ = await AtomicFile.ReadJsonAsync(
            scope.Paths.HistoryFilePath,
            SvaramJsonContext.Default.ListDictationRecord,
            scope.Time,
            ct);

        string firstBackup = scope.Paths.HistoryFilePath + ".corrupt-20261130091011";
        Assert.True(File.Exists(firstBackup));
        Assert.Equal("{bad1", await File.ReadAllTextAsync(firstBackup, ct));
        string[] backups = Directory.GetFiles(scope.RootDirectory, "*.corrupt-20261130091011*");
        Assert.Equal(2, backups.Length);
    }

    /// <summary>Verifies cancellation mid-operation throws OperationCanceledException without leaving temp files or quarantining.</summary>
    [Fact]
    public async Task CancelledReadAndWriteThrowWithoutCorruptingOrQuarantining()
    {
        using TempStorageScope scope = new();
        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, "[]", Encoding.UTF8, TestContext.Current.CancellationToken);

        using CancellationTokenSource cts = new();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AtomicFile.ReadJsonAsync(
                scope.Paths.HistoryFilePath,
                SvaramJsonContext.Default.ListDictationRecord,
                scope.Time,
                cts.Token));

        Assert.True(File.Exists(scope.Paths.HistoryFilePath));
        Assert.Empty(Directory.GetFiles(scope.RootDirectory, "*.corrupt-*"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AtomicFile.WriteBytesAsync(scope.Paths.HistoryFilePath, "[]"u8.ToArray(), cts.Token));

        Assert.Equal("[]", await File.ReadAllTextAsync(scope.Paths.HistoryFilePath, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(scope.Paths.HistoryFilePath + ".tmp"));

        // Cancellation occurring mid-write before File.Move aborts move, cleans .tmp, and preserves target.
        using CancellationTokenSource midCts = new();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AtomicFile.WriteBytesAsync(
                scope.Paths.HistoryFilePath,
                "[1]"u8.ToArray(),
                () => midCts.Cancel(),
                midCts.Token));

        Assert.Equal("[]", await File.ReadAllTextAsync(scope.Paths.HistoryFilePath, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(scope.Paths.HistoryFilePath + ".tmp"));
    }

    /// <summary>Verifies UTF-8 BOM-prefixed text and JSON files load cleanly without corrupting content.</summary>
    [Fact]
    public async Task Utf8BomTextAndJsonDecodeCleanly()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        byte[] bomPrefix = [0xEF, 0xBB, 0xBF];
        await File.WriteAllBytesAsync(scope.Paths.StudioDraftFilePath, [.. bomPrefix, .. Encoding.UTF8.GetBytes("नमस्ते 🚀")], ct);
        Assert.Equal("नमस्ते 🚀", await AtomicFile.ReadTextOrEmptyAsync(scope.Paths.StudioDraftFilePath, scope.Time, ct));

        await File.WriteAllBytesAsync(scope.Paths.UsageFilePath, [.. bomPrefix, .. Encoding.UTF8.GetBytes("[]")], ct);
        (List<UsageEvent>? list, bool existed, bool wasCorrupt) = await AtomicFile.ReadJsonAsync(
            scope.Paths.UsageFilePath,
            SvaramJsonContext.Default.ListUsageEvent,
            scope.Time,
            ct);
        Assert.NotNull(list);
        Assert.Empty(list);
        Assert.True(existed);
        Assert.False(wasCorrupt);
    }

    /// <summary>Verifies DeleteIfExists removes both target and leftover temp file safely.</summary>
    [Fact]
    public async Task DeleteIfExistsRemovesTargetAndTempWithoutThrowingWhenMissing()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;

        AtomicFile.DeleteIfExists(scope.Paths.StudioDraftFilePath);

        await File.WriteAllTextAsync(scope.Paths.StudioDraftFilePath, "draft", Encoding.UTF8, ct);
        await File.WriteAllTextAsync(scope.Paths.StudioDraftFilePath + ".tmp", "temp", Encoding.UTF8, ct);
        AtomicFile.DeleteIfExists(scope.Paths.StudioDraftFilePath);

        Assert.False(File.Exists(scope.Paths.StudioDraftFilePath));
        Assert.False(File.Exists(scope.Paths.StudioDraftFilePath + ".tmp"));
    }

    /// <summary>Verifies invalid UTF-8 and 0-byte JSON files quarantine once while 0-byte plain text returns empty cleanly.</summary>
    [Fact]
    public async Task InvalidUtf8AndEmptyJsonFilesQuarantineOnceWhileEmptyTextDoesNot()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 16, 0, 0, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;

        byte[] invalidUtf8 = [0xFF, 0xFE, 0x80, 0x81];
        await File.WriteAllBytesAsync(scope.Paths.HistoryFilePath, invalidUtf8, ct);
        (List<DictationRecord>? badHistory, bool historyExisted, bool historyCorrupt) = await AtomicFile.ReadJsonAsync(
            scope.Paths.HistoryFilePath,
            SvaramJsonContext.Default.ListDictationRecord,
            scope.Time,
            ct);

        Assert.Null(badHistory);
        Assert.True(historyExisted);
        Assert.True(historyCorrupt);
        Assert.True(File.Exists(scope.Paths.HistoryFilePath + ".corrupt-20261130160000"));

        await File.WriteAllBytesAsync(scope.Paths.SettingsFilePath, [], ct);
        (Dictionary<string, System.Text.Json.JsonElement>? emptyJson, bool settingsExisted, bool settingsCorrupt) = await AtomicFile.ReadJsonAsync(
            scope.Paths.SettingsFilePath,
            StoresJsonContext.Default.DictionaryStringJsonElement,
            scope.Time,
            ct);

        Assert.Null(emptyJson);
        Assert.True(settingsExisted);
        Assert.True(settingsCorrupt);
        Assert.True(File.Exists(scope.Paths.SettingsFilePath + ".corrupt-20261130160000"));

        await File.WriteAllBytesAsync(scope.Paths.StudioDraftFilePath, [], ct);
        string emptyDraft = await AtomicFile.ReadTextOrEmptyAsync(scope.Paths.StudioDraftFilePath, scope.Time, ct);
        Assert.Equal(string.Empty, emptyDraft);
        Assert.True(File.Exists(scope.Paths.StudioDraftFilePath));
        Assert.DoesNotContain(Directory.GetFiles(scope.RootDirectory, "*.corrupt-*"), f => f.Contains("studio-draft", StringComparison.Ordinal));
    }

    /// <summary>Verifies synchronous WriteBytes cleans up its .tmp file when moving onto a directory fails with IOException or UnauthorizedAccessException.</summary>
    [Fact]
    public void SyncWriteBytesFailureCleansTempFile()
    {
        using TempStorageScope scope = new();
        string directoryTarget = Path.Combine(scope.RootDirectory, "blocked");
        Directory.CreateDirectory(directoryTarget);

        // Windows: File.Move(..., overwrite: true) onto an existing directory throws UnauthorizedAccessException (ERROR_ACCESS_DENIED), whereas Unix throws IOException.
        Exception? ex = Record.Exception(() => AtomicFile.WriteBytes(directoryTarget, "abc"u8));
        Assert.NotNull(ex);
        Assert.True(
            ex is IOException or UnauthorizedAccessException,
            $"Expected IOException or UnauthorizedAccessException, got {ex.GetType().FullName}.");
        Assert.False(File.Exists(directoryTarget + ".tmp"));
        Assert.True(Directory.Exists(directoryTarget));
    }

    /// <summary>Verifies async WriteBytesAsync cleans up its .tmp file when moving onto a directory fails with IOException or UnauthorizedAccessException.</summary>
    [Fact]
    public async Task AsyncWriteBytesFailureOntoDirectoryCleansTempFile()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        string directoryTarget = Path.Combine(scope.RootDirectory, "blocked_async");
        Directory.CreateDirectory(directoryTarget);

        // Windows: File.Move(..., overwrite: true) onto an existing directory throws UnauthorizedAccessException (ERROR_ACCESS_DENIED), whereas Unix throws IOException.
        Exception? ex = await Record.ExceptionAsync(
            () => AtomicFile.WriteBytesAsync(directoryTarget, "abc"u8.ToArray(), ct));
        Assert.NotNull(ex);
        Assert.True(
            ex is IOException or UnauthorizedAccessException,
            $"Expected IOException or UnauthorizedAccessException, got {ex.GetType().FullName}.");
        Assert.False(File.Exists(directoryTarget + ".tmp"));
        Assert.True(Directory.Exists(directoryTarget));
    }

    /// <summary>Verifies UnauthorizedAccessException before move removes .tmp and leaves previously committed file intact.</summary>
    [Fact]
    public async Task AsyncWriteBytesUnauthorizedAccessBeforeMoveCleansTempFileAndPreservesOriginal()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await AtomicFile.WriteTextAsync(scope.Paths.StudioDraftFilePath, "committed-v1", ct);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => AtomicFile.WriteBytesAsync(
            scope.Paths.StudioDraftFilePath,
            Encoding.UTF8.GetBytes("staged-v2"),
            beforeMove: () => throw new UnauthorizedAccessException("simulated access denied"),
            ct));

        Assert.False(File.Exists(scope.Paths.StudioDraftFilePath + ".tmp"));
        Assert.Equal("committed-v1", await AtomicFile.ReadTextOrEmptyAsync(scope.Paths.StudioDraftFilePath, scope.Time, ct));
    }

    /// <summary>Verifies corrupt-file quarantine skips pre-existing directories matching the backup path without throwing.</summary>
    [Fact]
    public async Task PreserveCorruptFileSkipsDirectoryCollisionAtBackupPath()
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 16, 0, 0, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;

        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, "{ corrupt json", Encoding.UTF8, ct);
        string collidingDirectory = scope.Paths.HistoryFilePath + ".corrupt-20261130160000";
        Directory.CreateDirectory(collidingDirectory);

        (List<DictationRecord>? decoded, bool fileExisted, bool wasCorrupt) = await AtomicFile.ReadJsonAsync(
            scope.Paths.HistoryFilePath,
            SvaramJsonContext.Default.ListDictationRecord,
            scope.Time,
            ct);

        Assert.Null(decoded);
        Assert.True(fileExisted);
        Assert.True(wasCorrupt);
        Assert.False(File.Exists(scope.Paths.HistoryFilePath));
        Assert.True(Directory.Exists(collidingDirectory));
        Assert.True(File.Exists(collidingDirectory + "-1"));
    }

    /// <summary>Verifies IOException and UnauthorizedAccessException during .tmp cleanup never mask the primary write failure.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AsyncWriteBytesCleanupFailuresNeverMaskPrimaryFailure(bool throwUnauthorizedAccess)
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await AtomicFile.WriteTextAsync(scope.Paths.StudioDraftFilePath, "original-safe", ct);

        List<string> deleteTargets = [];
        InvalidOperationException primary = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            AtomicFile.WriteBytesAsync(
                scope.Paths.StudioDraftFilePath,
                Encoding.UTF8.GetBytes("staged-new"),
                beforeMove: () => throw new InvalidOperationException("primary write abort"),
                deleteTempFile: path =>
                {
                    deleteTargets.Add(path);
                    throw throwUnauthorizedAccess
                        ? new UnauthorizedAccessException("temp locked")
                        : new IOException("temp busy");
                },
                ct));

        Assert.Equal("primary write abort", primary.Message);
        Assert.Single(deleteTargets);
        Assert.Equal(scope.Paths.StudioDraftFilePath + ".tmp", deleteTargets[0]);
        Assert.Equal("original-safe", await AtomicFile.ReadTextOrEmptyAsync(scope.Paths.StudioDraftFilePath, scope.Time, ct));
    }

    /// <summary>Verifies DeleteIfExists still attempts .tmp deletion when deleting the target raises IOException or UnauthorizedAccessException.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeleteIfExistsAttemptsTempCleanupWhenTargetDeleteFails(bool throwUnauthorizedAccess)
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(scope.Paths.StudioDraftFilePath, "target", Encoding.UTF8, ct);
        await File.WriteAllTextAsync(scope.Paths.StudioDraftFilePath + ".tmp", "temp", Encoding.UTF8, ct);

        List<string> attempted = [];
        AtomicFile.DeleteIfExists(
            scope.Paths.StudioDraftFilePath,
            path =>
            {
                attempted.Add(path);
                if (string.Equals(path, scope.Paths.StudioDraftFilePath, StringComparison.Ordinal))
                {
                    throw throwUnauthorizedAccess
                        ? new UnauthorizedAccessException("target access denied")
                        : new IOException("target in use");
                }

                File.Delete(path);
            });

        Assert.Equal([scope.Paths.StudioDraftFilePath, scope.Paths.StudioDraftFilePath + ".tmp"], attempted);
        Assert.False(File.Exists(scope.Paths.StudioDraftFilePath + ".tmp"));
    }

    /// <summary>Verifies corrupt-file quarantine leaves original bytes intact when move hits IOException or UnauthorizedAccessException.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PreserveCorruptFileHandlesMoveFailuresWithoutDataLoss(bool throwUnauthorizedAccess)
    {
        using TempStorageScope scope = new(new DateTimeOffset(2026, 11, 30, 16, 0, 0, TimeSpan.Zero));
        CancellationToken ct = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(scope.Paths.HistoryFilePath, "{corrupt-bytes}", Encoding.UTF8, ct);

        AtomicFile.PreserveCorruptFile(
            scope.Paths.HistoryFilePath,
            scope.Time,
            (_, _) => throw (throwUnauthorizedAccess
                ? new UnauthorizedAccessException("quarantine denied")
                : new IOException("quarantine locked")));

        Assert.True(File.Exists(scope.Paths.HistoryFilePath));
        Assert.Equal("{corrupt-bytes}", await File.ReadAllTextAsync(scope.Paths.HistoryFilePath, Encoding.UTF8, ct));
    }

    /// <summary>Verifies WriteBytes onto a ReadOnly file cleans up .tmp and handles platform move rules without corrupting target data.</summary>
    [Fact]
    public async Task WriteBytesOntoReadOnlyTargetCleansTempFileAndPreservesConsistency()
    {
        using TempStorageScope scope = new();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await AtomicFile.WriteTextAsync(scope.Paths.StudioDraftFilePath, "keep-v1", ct);
        File.SetAttributes(scope.Paths.StudioDraftFilePath, FileAttributes.ReadOnly);

        try
        {
            if (OperatingSystem.IsWindows())
            {
                // Windows: File.Move(..., overwrite: true) refuses to overwrite a ReadOnly target and throws UnauthorizedAccessException.
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    AtomicFile.WriteTextAsync(scope.Paths.StudioDraftFilePath, "overwrite-v2", ct));
                Assert.False(File.Exists(scope.Paths.StudioDraftFilePath + ".tmp"));
                Assert.Equal("keep-v1", await File.ReadAllTextAsync(scope.Paths.StudioDraftFilePath, Encoding.UTF8, ct));
            }
            else
            {
                await AtomicFile.WriteTextAsync(scope.Paths.StudioDraftFilePath, "overwrite-v2", ct);
                Assert.False(File.Exists(scope.Paths.StudioDraftFilePath + ".tmp"));
                Assert.Equal("overwrite-v2", await File.ReadAllTextAsync(scope.Paths.StudioDraftFilePath, Encoding.UTF8, ct));
            }
        }
        finally
        {
            if (File.Exists(scope.Paths.StudioDraftFilePath))
            {
                File.SetAttributes(scope.Paths.StudioDraftFilePath, FileAttributes.Normal);
            }
        }
    }
}
