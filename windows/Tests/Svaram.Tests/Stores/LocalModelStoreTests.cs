using System.Net;
using System.Security.Cryptography;
using System.Text;
using Svaram.Models;
using Svaram.Stores;
using Svaram.Tests.AI;
using Xunit;

namespace Svaram.Tests.Stores;

/// <summary>Verifies open-source catalog entries, GGUF header validation, atomic SHA-256 downloads, custom imports, and deletions.</summary>
public sealed class LocalModelStoreTests : IDisposable
{
    private readonly string _rootDir;

    /// <summary>Initializes an isolated temporary directory for local model store tests.</summary>
    public LocalModelStoreTests()
    {
        _rootDir = Path.Combine(Path.GetTempPath(), $"svaram_local_model_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_rootDir);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_rootDir))
            {
                Directory.Delete(_rootDir, recursive: true);
            }
        }
        catch
        {
        }
    }

    /// <summary>Verifies GGUF magic/version validation and architecture string extraction.</summary>
    [Fact]
    public void GgufHeaderValidatorAcceptsValidHeadersAndRejectsInvalidOnes()
    {
        string missing = Path.Combine(_rootDir, "missing.gguf");
        Assert.Throws<LocalModelStoreException>(() => GgufHeaderValidator.InspectFile(missing));

        string badMagic = Path.Combine(_rootDir, "bad-magic.gguf");
        File.WriteAllBytes(badMagic, "NOT_GGUF_1234"u8.ToArray());
        Assert.Throws<LocalModelStoreException>(() => GgufHeaderValidator.InspectFile(badMagic));

        string badVersion = Path.Combine(_rootDir, "bad-version.gguf");
        File.WriteAllBytes(badVersion, BuildValidGgufBytes(version: 99, architecture: null));
        Assert.Throws<LocalModelStoreException>(() => GgufHeaderValidator.InspectFile(badVersion));

        string validWithArch = Path.Combine(_rootDir, "qwen3.gguf");
        File.WriteAllBytes(validWithArch, BuildValidGgufBytes(version: 3, architecture: "qwen3"));
        GgufInspection parsed = GgufHeaderValidator.InspectFile(validWithArch);
        Assert.Equal(3u, parsed.Version);
        Assert.Equal("qwen3", parsed.Architecture);
    }

    /// <summary>Verifies curated vs expanded catalog counts and primary Hugging Face download URIs.</summary>
    [Fact]
    public void OpenSourceCatalogSupportsCuratedAndAllModesWithValidUris()
    {
        IReadOnlyList<LocalModelEntry> curated = OpenSourceModelCatalog.DefaultCatalog(showAll: false);
        IReadOnlyList<LocalModelEntry> all = OpenSourceModelCatalog.DefaultCatalog(showAll: true);

        Assert.True(all.Count > curated.Count);
        Assert.Contains(curated, static e => e.Role == LocalModelRole.Asr);
        Assert.Contains(curated, static e => e.Role == LocalModelRole.Llm);
        Assert.All(all, static e => Assert.NotNull(e.HuggingFaceUri));
    }

    /// <summary>Verifies atomic download, progress reporting, SHA-256 verification, mismatch cleanup, custom import, and delete.</summary>
    [Fact(Timeout = 5000)]
    public async Task DownloadVerifyImportAndDeleteOperateCleanlyInIsolatedDirectory()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        byte[] validGguf = BuildValidGgufBytes(version: 3, architecture: "whisper");
        string expectedSha = Convert.ToHexStringLower(SHA256.HashData(validGguf));

        LocalModelEntry entry = new(
            Id: "test-whisper-asr",
            Name: "Test Whisper ASR",
            Description: "Test ASR GGUF",
            Repository: "example/test-repo",
            Revision: "main",
            Filename: "test-whisper.gguf",
            SizeBytes: validGguf.Length,
            Sha256: expectedSha,
            Role: LocalModelRole.Asr,
            Family: "Whisper",
            Parameters: "1M",
            Quantization: "Q4_K_M",
            Languages: ["en"],
            Curated: true);

        TestTimeProvider time = new();
        bool serveCorrupt = false;
        using FakeHttpMessageHandler handler = new(time, (_, _) => new ScriptedHttpResponse
        {
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/octet-stream",
            Chunks = [new ScriptedStreamChunk(serveCorrupt ? BuildValidGgufBytes(3, "corrupt") : validGguf)],
        });
        using HttpClient httpClient = new(handler, disposeHandler: false);
        using LocalModelStore store = new(_rootDir, discoverHuggingFaceCache: false, httpClient: httpClient);

        // SHA-256 mismatch deletes .part and fails safely.
        serveCorrupt = true;
        LocalModelStoreException mismatch = await Assert.ThrowsAsync<LocalModelStoreException>(
            () => store.DownloadModelAsync(entry, _ => { }, ct));
        Assert.Contains("checksum mismatch", mismatch.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(store.ModelsDirectory, $"{entry.Filename}.part")));
        Assert.Null(store.GetDownloadedPath(entry.Id));

        // Matching payload completes atomically and verifies cleanly.
        serveCorrupt = false;
        List<LocalModelDownloadProgress> progressEvents = [];
        string savedPath = await store.DownloadModelAsync(entry, progressEvents.Add, ct);
        Assert.True(File.Exists(savedPath));
        Assert.Equal(expectedSha, LocalModelStore.ComputeSha256Hex(savedPath));
        Assert.Contains(progressEvents, static p => p.IsDownloading);
        Assert.Contains(progressEvents, static p => p.IsVerifying);

        store.DeleteModel(entry with { IsDownloaded = true, LocalPath = savedPath });
        Assert.False(File.Exists(savedPath));

        // Custom GGUF import persists to custom-models.json and reloads cleanly; DeleteModel removes it.
        string externalGguf = Path.Combine(_rootDir, "Custom Qwen.gguf");
        await File.WriteAllBytesAsync(externalGguf, BuildValidGgufBytes(3, "llama"), ct);
        LocalModelEntry imported = store.ImportCustomModel(externalGguf, LocalModelRole.Llm);
        Assert.True(imported.IsCustom);
        Assert.True(imported.IsDownloaded);
        Assert.NotNull(store.GetDownloadedPath(imported.Id));

        using LocalModelStore reloaded = new(_rootDir, discoverHuggingFaceCache: false, httpClient: httpClient);
        Assert.Contains(reloaded.LoadEntries(showAll: false), e => e.Id == imported.Id && e.IsDownloaded);

        reloaded.DeleteModel(imported);
        Assert.Null(reloaded.GetDownloadedPath(imported.Id));
        Assert.DoesNotContain(reloaded.LoadEntries(showAll: false), e => e.Id == imported.Id);

        // Non-.gguf files are rejected before header inspection.
        string txtFile = Path.Combine(_rootDir, "not-a-model.txt");
        await File.WriteAllTextAsync(txtFile, "plain text", Encoding.UTF8, ct);
        Assert.Throws<LocalModelStoreException>(() => reloaded.ImportCustomModel(txtFile, LocalModelRole.Llm));
    }

    private static byte[] BuildValidGgufBytes(uint version, string? architecture)
    {
        List<byte> bytes = [];
        bytes.AddRange("GGUF"u8.ToArray());
        bytes.AddRange(BitConverter.GetBytes(version));
        bytes.AddRange(new byte[16]); // tensor_count + kv_count placeholder
        if (!string.IsNullOrEmpty(architecture))
        {
            bytes.AddRange(Encoding.UTF8.GetBytes("general.architecture"));
            bytes.AddRange(BitConverter.GetBytes(8u)); // GGUF string type = 8
            byte[] archBytes = Encoding.UTF8.GetBytes(architecture);
            bytes.AddRange(BitConverter.GetBytes((ulong)archBytes.Length));
            bytes.AddRange(archBytes);
        }

        bytes.AddRange(new byte[64]);
        return bytes.ToArray();
    }
}
