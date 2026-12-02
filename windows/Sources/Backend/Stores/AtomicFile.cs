using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Svaram.Stores;

/// <summary>Provides atomic temp-then-move file persistence and once-only corrupt-file preservation.</summary>
public static class AtomicFile
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly UTF8Encoding Utf8Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>Atomically writes bytes to the target path via a sibling ".tmp" file.</summary>
    public static Task WriteBytesAsync(
        string filePath,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken = default) =>
        WriteBytesAsync(filePath, bytes, beforeMove: null, cancellationToken);

    internal static Task WriteBytesAsync(
        string filePath,
        ReadOnlyMemory<byte> bytes,
        Action? beforeMove,
        CancellationToken cancellationToken) =>
        WriteBytesAsync(filePath, bytes, beforeMove, deleteTempFile: null, cancellationToken);

    internal static async Task WriteBytesAsync(
        string filePath,
        ReadOnlyMemory<byte> bytes,
        Action? beforeMove,
        Action<string>? deleteTempFile,
        CancellationToken cancellationToken)
    {
        string tempPath = PrepareTempPath(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            FileStream stream = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
            await using (stream.ConfigureAwait(false))
            {
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            beforeMove?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tempPath, filePath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath, deleteTempFile);
            throw;
        }
    }

    /// <summary>Synchronously and atomically writes bytes to the target path via a sibling ".tmp" file.</summary>
    public static void WriteBytes(string filePath, ReadOnlySpan<byte> bytes)
    {
        string tempPath = PrepareTempPath(filePath);
        try
        {
            using (FileStream stream = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: false))
            {
                stream.Write(bytes);
                stream.Flush();
            }

            File.Move(tempPath, filePath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    /// <summary>Atomically writes UTF-8 text (without BOM) to the target path.</summary>
    public static Task WriteTextAsync(
        string filePath,
        string content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        return WriteBytesAsync(filePath, Utf8NoBom.GetBytes(content), beforeMove: null, cancellationToken);
    }

    /// <summary>Reads UTF-8 text from disk, preserving any corrupt byte sequence once and returning empty on missing or corrupt input.</summary>
    public static async Task<string> ReadTextOrEmptyAsync(
        string filePath,
        TimeProvider timeProvider,
        CancellationToken cancellationToken = default)
    {
        byte[]? bytes = await ReadBytesIfExistsAsync(filePath, timeProvider, cancellationToken).ConfigureAwait(false);
        if (bytes is null)
        {
            return string.Empty;
        }

        try
        {
            return Utf8Strict.GetString(StripBom(bytes));
        }
        catch (DecoderFallbackException)
        {
            // Windows: Keep a timestamped backup copy once when a text file cannot decode cleanly.
            PreserveCorruptFile(filePath, timeProvider);
            return string.Empty;
        }
    }

    /// <summary>Deserializes a JSON file with source-generated metadata, preserving corrupt files once and returning default.</summary>
    public static async Task<(T? Value, bool FileExisted, bool WasCorrupt)> ReadJsonAsync<T>(
        string filePath,
        JsonTypeInfo<T> jsonTypeInfo,
        TimeProvider timeProvider,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(jsonTypeInfo);
        byte[]? bytes = await ReadBytesIfExistsAsync(filePath, timeProvider, cancellationToken).ConfigureAwait(false);
        if (bytes is null)
        {
            return (default, false, false);
        }

        try
        {
            T? decoded = JsonSerializer.Deserialize(StripBom(bytes), jsonTypeInfo);
            if (decoded is null)
            {
                // Windows: Treat top-level null as corrupt and quarantine once so user data is never silently lost.
                PreserveCorruptFile(filePath, timeProvider);
                return (default, true, true);
            }

            return (decoded, true, false);
        }
        catch (JsonException)
        {
            // Windows: Keep a timestamped copy once when JSON fails to decode so user data is never silently destroyed.
            PreserveCorruptFile(filePath, timeProvider);
            return (default, true, true);
        }
    }

    /// <summary>Deletes the target file and any leftover ".tmp" file if present.</summary>
    public static void DeleteIfExists(string filePath) =>
        DeleteIfExists(filePath, deleteFile: null);

    internal static void DeleteIfExists(string filePath, Action<string>? deleteFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        TryDeleteFile(filePath, deleteFile);
        TryDeleteFile(filePath + ".tmp", deleteFile);
    }

    internal static void PreserveCorruptFile(string filePath, TimeProvider timeProvider) =>
        PreserveCorruptFile(filePath, timeProvider, moveFile: null);

    internal static void PreserveCorruptFile(
        string filePath,
        TimeProvider timeProvider,
        Action<string, string>? moveFile)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        string stamp = timeProvider.GetUtcNow().UtcDateTime.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        string baseBackupPath = $"{filePath}.corrupt-{stamp}";
        string backupPath = baseBackupPath;
        int suffix = 1;
        while (File.Exists(backupPath) || Directory.Exists(backupPath))
        {
            backupPath = $"{baseBackupPath}-{suffix}";
            suffix++;
        }

        try
        {
            if (moveFile is not null)
            {
                moveFile(filePath, backupPath);
            }
            else
            {
                File.Move(filePath, backupPath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Windows: Treat locked or access-denied backup moves like IOException and leave the corrupt file intact so data is never lost.
        }
    }

    private static async Task<byte[]?> ReadBytesIfExistsAsync(
        string filePath,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(timeProvider);
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(filePath))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);
    }

    private static ReadOnlySpan<byte> StripBom(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes.AsSpan();
        return span.StartsWith(Utf8Bom) ? span[Utf8Bom.Length..] : span;
    }

    private static string PrepareTempPath(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        return filePath + ".tmp";
    }

    private static void TryDeleteFile(string path, Action<string>? deleteFile = null)
    {
        try
        {
            if (File.Exists(path))
            {
                if (deleteFile is not null)
                {
                    deleteFile(path);
                }
                else
                {
                    File.Delete(path);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Windows: Cleanup of locked or read-only temp/target files can throw UnauthorizedAccessException or IOException;
            // swallow both so primary failures propagate cleanly without masking.
        }
    }
}
