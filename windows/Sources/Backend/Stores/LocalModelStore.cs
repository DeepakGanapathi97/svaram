using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Svaram.Models;

namespace Svaram.Stores;

/// <summary>Errors raised during local GGUF model download, verification, or import.</summary>
// macOS: LocalModelStoreError
public sealed class LocalModelStoreException : Exception
{
    /// <summary>Initializes a new local model store error.</summary>
    public LocalModelStoreException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    /// <summary>Missing Hugging Face/mirror URL error.</summary>
    public static LocalModelStoreException MissingDownloadUrl(string modelName) =>
        new($"No download URL is available for {modelName}.");

    /// <summary>Non-2xx HTTP status error.</summary>
    public static LocalModelStoreException HttpError(int statusCode) =>
        new($"Model download returned server status {statusCode}.");

    /// <summary>SHA-256 verification failure.</summary>
    public static LocalModelStoreException Sha256Mismatch(string expected, string actual) =>
        new($"Downloaded file checksum mismatch (expected {expected[..Math.Min(12, expected.Length)]}, got {actual[..Math.Min(12, actual.Length)]}).");

    /// <summary>Corrupt or non-GGUF file error.</summary>
    public static LocalModelStoreException InvalidGgufFile(string reason) =>
        new($"Invalid GGUF model file: {reason}");

    /// <summary>Unsupported file extension on custom import.</summary>
    public static LocalModelStoreException UnsupportedSourceFile() =>
        new("Please choose a local .gguf model file.");
}

/// <summary>Parsed GGUF header metadata returned by <see cref="GgufHeaderValidator"/>.</summary>
public readonly record struct GgufInspection(uint Version, string? Architecture);

/// <summary>Validates GGUF headers (magic bytes <c>GGUF</c> + version) before importing or loading weights.</summary>
// macOS: GgufHeaderValidator
public static class GgufHeaderValidator
{
    private static readonly byte[] ArchitectureMarkerBytes = "general.architecture"u8.ToArray();

    /// <summary>Inspects the first 64 KB of a local GGUF file.</summary>
    public static GgufInspection InspectFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            throw LocalModelStoreException.InvalidGgufFile("could not open file");
        }

        byte[] buffer = new byte[65_536];
        int read;
        try
        {
            using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            read = stream.Read(buffer, 0, buffer.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw LocalModelStoreException.InvalidGgufFile("could not open file");
        }

        return Inspect(buffer.AsSpan(0, read));
    }

    /// <summary>Inspects an in-memory GGUF header buffer.</summary>
    public static GgufInspection Inspect(ReadOnlySpan<byte> headerData)
    {
        if (headerData.Length < 8)
        {
            throw LocalModelStoreException.InvalidGgufFile("file is smaller than 8 bytes");
        }

        if (headerData[0] != (byte)'G'
            || headerData[1] != (byte)'G'
            || headerData[2] != (byte)'U'
            || headerData[3] != (byte)'F')
        {
            throw LocalModelStoreException.InvalidGgufFile("missing GGUF magic header");
        }

        uint version = ReadUInt32LittleEndian(headerData, 4);
        if (version is < 1 or > 10)
        {
            throw LocalModelStoreException.InvalidGgufFile($"unsupported GGUF version {version}");
        }

        string? arch = ExtractArchitectureHint(headerData);
        return new GgufInspection(version, arch);
    }

    private static string? ExtractArchitectureHint(ReadOnlySpan<byte> data)
    {
        int markerIndex = data.IndexOf(ArchitectureMarkerBytes);
        if (markerIndex < 0)
        {
            return null;
        }

        int valueStart = markerIndex + ArchitectureMarkerBytes.Length;
        if (valueStart + 12 > data.Length)
        {
            return null;
        }

        uint rawType = ReadUInt32LittleEndian(data, valueStart);
        if (rawType != 8)
        {
            return null;
        }

        ulong rawLen = ReadUInt64LittleEndian(data, valueStart + 4);
        if (rawLen == 0 || rawLen > 64 || valueStart + 12 + (long)rawLen > data.Length)
        {
            return null;
        }

        return Encoding.UTF8.GetString(data.Slice(valueStart + 12, (int)rawLen));
    }

    private static uint ReadUInt32LittleEndian(ReadOnlySpan<byte> data, int offset) =>
        data[offset]
        | ((uint)data[offset + 1] << 8)
        | ((uint)data[offset + 2] << 16)
        | ((uint)data[offset + 3] << 24);

    private static ulong ReadUInt64LittleEndian(ReadOnlySpan<byte> data, int offset)
    {
        ulong value = 0;
        for (int shift = 0; shift < 8; shift++)
        {
            value |= (ulong)data[offset + shift] << (shift * 8);
        }

        return value;
    }
}

/// <summary>Contract for local GGUF model catalog loading, downloads, imports, and deletion.</summary>
public interface ILocalModelStore
{
    /// <summary>Gets the directory where local GGUF model weights are stored.</summary>
    string ModelsDirectory { get; }

    /// <summary>Loads catalog plus custom entries annotated with current disk download state.</summary>
    IReadOnlyList<LocalModelEntry> LoadEntries(bool showAll);

    /// <summary>Resolves the expected local path for a catalog or custom entry.</summary>
    string GetLocalFilePath(LocalModelEntry entry);

    /// <summary>Returns the downloaded local path for a model identifier, or <see langword="null"/> if unavailable.</summary>
    string? GetDownloadedPath(string modelId);

    /// <summary>Imports a user-supplied <c>.gguf</c> file into Svaram's local model store.</summary>
    LocalModelEntry ImportCustomModel(string sourceFilePath, LocalModelRole role);

    /// <summary>Deletes a downloaded or custom model file (and any custom manifest entry).</summary>
    void DeleteModel(LocalModelEntry entry);

    /// <summary>Downloads and verifies a catalog GGUF model with progress reporting and cancellation support.</summary>
    Task<string> DownloadModelAsync(
        LocalModelEntry entry,
        Action<LocalModelDownloadProgress> onProgress,
        CancellationToken cancellationToken = default);
}

/// <summary>Manages local GGUF model downloads, Hugging Face cache discovery, SHA-256 verification, and custom <c>.gguf</c> imports.</summary>
// macOS: LocalModelStore
public sealed partial class LocalModelStore : ILocalModelStore, IDisposable
{
    private readonly string _customManifestPath;
    private readonly bool _discoverHuggingFaceCache;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private readonly Lock _manifestLock = new();

    [GeneratedRegex(@"[^a-z0-9._-]+", RegexOptions.CultureInvariant)]
    private static partial Regex SlugSanitizeRegex();

    /// <summary>Initializes a model store backed by <paramref name="paths"/>.</summary>
    public LocalModelStore(
        IStoragePaths paths,
        bool discoverHuggingFaceCache = true,
        HttpClient? httpClient = null)
        : this(
            (paths ?? throw new ArgumentNullException(nameof(paths))).RootDirectory,
            discoverHuggingFaceCache,
            httpClient)
    {
    }

    /// <summary>Initializes a model store rooted at <paramref name="storageDirectory"/>.</summary>
    public LocalModelStore(
        string storageDirectory,
        bool discoverHuggingFaceCache = true,
        HttpClient? httpClient = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageDirectory);
        ModelsDirectory = Path.Combine(storageDirectory, "Models");
        _customManifestPath = Path.Combine(storageDirectory, "custom-models.json");
        _discoverHuggingFaceCache = discoverHuggingFaceCache;
        if (httpClient is not null)
        {
            _httpClient = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            _httpClient = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            _ownsHttpClient = true;
        }

        try
        {
            Directory.CreateDirectory(ModelsDirectory);
        }
        catch
        {
        }
    }

    /// <inheritdoc />
    public string ModelsDirectory { get; }

    /// <inheritdoc />
    public IReadOnlyList<LocalModelEntry> LoadEntries(bool showAll)
    {
        List<LocalModelEntry> items = [.. OpenSourceModelCatalog.DefaultCatalog(showAll)];
        foreach (LocalModelEntry custom in LoadCustomManifest())
        {
            if (!items.Any(existing => string.Equals(existing.Id, custom.Id, StringComparison.Ordinal)))
            {
                items.Add(custom);
            }
        }

        if (_discoverHuggingFaceCache)
        {
            ImportMatchingFilesFromHuggingFaceCache(items);
        }

        List<LocalModelEntry> result = new(items.Count);
        foreach (LocalModelEntry entry in items)
        {
            string destPath = GetLocalFilePath(entry);
            if (File.Exists(destPath))
            {
                result.Add(entry with { IsDownloaded = true, LocalPath = destPath });
            }
            else
            {
                result.Add(entry with { IsDownloaded = false, LocalPath = null });
            }
        }

        return result;
    }

    /// <inheritdoc />
    public string GetLocalFilePath(LocalModelEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.IsCustom && !string.IsNullOrWhiteSpace(entry.LocalPath))
        {
            return entry.LocalPath;
        }

        return Path.Combine(ModelsDirectory, entry.Filename);
    }

    /// <inheritdoc />
    public string? GetDownloadedPath(string modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return null;
        }

        return LoadEntries(showAll: true)
            .FirstOrDefault(e => string.Equals(e.Id, modelId, StringComparison.Ordinal) && e.IsDownloaded)
            ?.LocalPath;
    }

    /// <inheritdoc />
    public LocalModelEntry ImportCustomModel(string sourceFilePath, LocalModelRole role)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath)
            || !string.Equals(Path.GetExtension(sourceFilePath), ".gguf", StringComparison.OrdinalIgnoreCase))
        {
            throw LocalModelStoreException.UnsupportedSourceFile();
        }

        GgufInspection inspection = GgufHeaderValidator.InspectFile(sourceFilePath);
        Directory.CreateDirectory(ModelsDirectory);

        string rawName = Path.GetFileNameWithoutExtension(sourceFilePath);
        string sanitizedSlug = SlugSanitizeRegex().Replace(rawName.ToLowerInvariant(), "-").Trim('-');
        string filename = Path.GetFileName(sourceFilePath);
        string destination = Path.Combine(ModelsDirectory, filename);

        string normalizedSource = Path.GetFullPath(sourceFilePath);
        string normalizedDest = Path.GetFullPath(destination);
        if (!string.Equals(normalizedSource, normalizedDest, StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(sourceFilePath, destination, overwrite: true);
        }

        long fileSize = File.Exists(destination) ? new FileInfo(destination).Length : 0L;
        string sha = ComputeSha256Hex(destination);
        string arch = inspection.Architecture ?? role.ToRawValue();
        string suffix = sanitizedSlug.Length == 0 ? Guid.NewGuid().ToString("N")[..8] : sanitizedSlug;
        string id = $"custom-{role.ToRawValue()}-{suffix}";

        List<LocalModelEntry> custom = LoadCustomManifest();
        custom.RemoveAll(e =>
            string.Equals(e.Id, id, StringComparison.Ordinal)
            || string.Equals(e.LocalPath, destination, StringComparison.OrdinalIgnoreCase));

        LocalModelEntry entry = new(
            Id: id,
            Name: rawName,
            Description: $"Imported local GGUF model ({arch}).",
            Repository: string.Empty,
            Revision: string.Empty,
            Filename: filename,
            SizeBytes: fileSize,
            Sha256: sha,
            Role: role,
            Family: arch,
            Parameters: "Custom",
            Quantization: "GGUF",
            Languages: ["multilingual"],
            Curated: true,
            SupportsStreaming: false,
            IsDownloaded: true,
            IsCustom: true,
            LocalPath: destination);
        custom.Add(entry);
        SaveCustomManifest(custom);
        return entry;
    }

    /// <inheritdoc />
    public void DeleteModel(LocalModelEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        string targetPath = GetLocalFilePath(entry);
        if (File.Exists(targetPath))
        {
            File.Delete(targetPath);
        }

        string partPath = Path.Combine(ModelsDirectory, $"{entry.Filename}.part");
        if (File.Exists(partPath))
        {
            try
            {
                File.Delete(partPath);
            }
            catch
            {
            }
        }

        if (entry.IsCustom)
        {
            List<LocalModelEntry> custom = LoadCustomManifest();
            if (custom.RemoveAll(e => string.Equals(e.Id, entry.Id, StringComparison.Ordinal)) > 0)
            {
                SaveCustomManifest(custom);
            }
        }
    }

    /// <inheritdoc />
    public async Task<string> DownloadModelAsync(
        LocalModelEntry entry,
        Action<LocalModelDownloadProgress> onProgress,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(onProgress);

        Directory.CreateDirectory(ModelsDirectory);
        string finalPath = Path.Combine(ModelsDirectory, entry.Filename);
        if (File.Exists(finalPath))
        {
            if (string.IsNullOrEmpty(entry.Sha256)
                || string.Equals(ComputeSha256Hex(finalPath), entry.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                return finalPath;
            }

            try
            {
                File.Delete(finalPath);
            }
            catch
            {
            }
        }

        List<Uri> urls = [];
        if (entry.HuggingFaceUri is { } hf)
        {
            urls.Add(hf);
        }

        if (entry.MirrorFallbackUri is { } mirror)
        {
            urls.Add(mirror);
        }

        if (urls.Count == 0)
        {
            throw LocalModelStoreException.MissingDownloadUrl(entry.Name);
        }

        Exception lastError = LocalModelStoreException.MissingDownloadUrl(entry.Name);
        foreach (Uri url in urls)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await StreamDownloadAsync(
                    url,
                    finalPath,
                    entry.SizeBytes,
                    entry.Sha256,
                    onProgress,
                    cancellationToken).ConfigureAwait(false);
                return finalPath;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex;
            }
        }

        throw lastError;
    }

    /// <summary>Computes lowercase SHA-256 hex digest of a file using 1 MB buffered reads.</summary>
    public static string ComputeSha256Hex(string filePath)
    {
        using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1_048_576);
        byte[] hash = SHA256.HashData(stream);
        return Convert.ToHexStringLower(hash);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private async Task StreamDownloadAsync(
        Uri remoteUrl,
        string destinationPath,
        long expectedBytes,
        string expectedSha256,
        Action<LocalModelDownloadProgress> onProgress,
        CancellationToken cancellationToken)
    {
        string partPath = Path.Combine(ModelsDirectory, $"{Path.GetFileName(destinationPath)}.part");
        TryDeleteFile(partPath);

        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, remoteUrl);
            using CancellationTokenSource connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(TimeSpan.FromSeconds(60));

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, connectCts.Token)
                .ConfigureAwait(false);

            int status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                throw LocalModelStoreException.HttpError(status);
            }

            long contentLength = response.Content.Headers.ContentLength ?? -1;
            long totalBytes = Math.Max(expectedBytes, contentLength);
            long downloaded = 0;
            byte[] buffer = new byte[65_536];
            long lastReportedMs = Environment.TickCount64 - 1_000;

            onProgress(LocalModelDownloadProgress.Downloading(0.0, 0L, totalBytes));

            FileStream output = new(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65_536, useAsync: true);
            await using (output.ConfigureAwait(false))
            {
                Stream remoteStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using (remoteStream.ConfigureAwait(false))
                {
                    while (true)
                    {
                        int read = await remoteStream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                        if (read <= 0)
                        {
                            break;
                        }

                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                        downloaded += read;

                        long nowMs = Environment.TickCount64;
                        if (nowMs - lastReportedMs >= 150)
                        {
                            lastReportedMs = nowMs;
                            double fraction = totalBytes > 0 ? Math.Min(1.0, (double)downloaded / totalBytes) : 0.0;
                            onProgress(LocalModelDownloadProgress.Downloading(fraction, downloaded, totalBytes));
                        }
                    }

                    await output.FlushAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            onProgress(LocalModelDownloadProgress.Verifying);
            _ = GgufHeaderValidator.InspectFile(partPath);

            if (!string.IsNullOrEmpty(expectedSha256))
            {
                string actualSha = ComputeSha256Hex(partPath);
                if (!string.Equals(actualSha, expectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    TryDeleteFile(partPath);
                    throw LocalModelStoreException.Sha256Mismatch(expectedSha256, actualSha);
                }
            }

            File.Move(partPath, destinationPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(partPath);
            throw;
        }
    }

    private void ImportMatchingFilesFromHuggingFaceCache(List<LocalModelEntry> entries)
    {
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(userHome))
        {
            return;
        }

        string hfHub = Path.Combine(userHome, ".cache", "huggingface", "hub");
        if (!Directory.Exists(hfHub))
        {
            return;
        }

        foreach (LocalModelEntry entry in entries)
        {
            if (string.IsNullOrEmpty(entry.Repository) || string.IsNullOrEmpty(entry.Filename))
            {
                continue;
            }

            string dest = Path.Combine(ModelsDirectory, entry.Filename);
            if (File.Exists(dest))
            {
                continue;
            }

            string hfFolder = "models--" + entry.Repository.Replace("/", "--", StringComparison.Ordinal);
            string snapshotsDir = Path.Combine(hfHub, hfFolder, "snapshots");
            if (!Directory.Exists(snapshotsDir))
            {
                continue;
            }

            try
            {
                foreach (string revDir in Directory.EnumerateDirectories(snapshotsDir))
                {
                    string candidate = Path.Combine(revDir, entry.Filename);
                    if (!File.Exists(candidate))
                    {
                        continue;
                    }

                    FileInfo info = new(candidate);
                    string resolvedPath = info.LinkTarget is { Length: > 0 }
                        ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(candidate)!, info.LinkTarget))
                        : candidate;
                    if (!File.Exists(resolvedPath))
                    {
                        continue;
                    }

                    long size = new FileInfo(resolvedPath).Length;
                    if (entry.SizeBytes > 0 && size != entry.SizeBytes)
                    {
                        continue;
                    }

                    try
                    {
                        _ = GgufHeaderValidator.InspectFile(resolvedPath);
                        File.Copy(resolvedPath, dest, overwrite: false);
                        break;
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }
    }

    private List<LocalModelEntry> LoadCustomManifest()
    {
        lock (_manifestLock)
        {
            if (!File.Exists(_customManifestPath))
            {
                return [];
            }

            try
            {
                byte[] jsonBytes = File.ReadAllBytes(_customManifestPath);
                return JsonSerializer.Deserialize(jsonBytes, SvaramJsonContext.Default.ListLocalModelEntry) ?? [];
            }
            catch
            {
                return [];
            }
        }
    }

    private void SaveCustomManifest(List<LocalModelEntry> entries)
    {
        lock (_manifestLock)
        {
            try
            {
                string? dir = Path.GetDirectoryName(_customManifestPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                byte[] json = JsonSerializer.SerializeToUtf8Bytes(entries, SvaramJsonContext.Default.ListLocalModelEntry);
                string tempPath = $"{_customManifestPath}.{Guid.NewGuid():N}.tmp";
                File.WriteAllBytes(tempPath, json);
                File.Move(tempPath, _customManifestPath, overwrite: true);
            }
            catch
            {
            }
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}
