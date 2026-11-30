using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace Svaram.Tests.Fixtures;

/// <summary>Loads gzipped JSON golden fixtures copied into the test output directory.</summary>
public static class FixtureLoader
{
    private static readonly JsonSerializerOptions DefaultOptions = new()
    {
        PropertyNameCaseInsensitive = false,
    };

    /// <summary>Opens and decompresses the named fixture file as UTF-8 JSON text.</summary>
    public static string ReadJsonText(string fileName)
    {
        string path = ResolveFixturePath(fileName);
        using FileStream fileStream = File.OpenRead(path);
        using GZipStream gzipStream = new(fileStream, CompressionMode.Decompress);
        using StreamReader reader = new(gzipStream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>Parses the named gzipped JSON fixture into a <see cref="JsonDocument"/>.</summary>
    public static JsonDocument LoadDocument(string fileName)
    {
        string path = ResolveFixturePath(fileName);
        using FileStream fileStream = File.OpenRead(path);
        using GZipStream gzipStream = new(fileStream, CompressionMode.Decompress);
        return JsonDocument.Parse(gzipStream);
    }

    /// <summary>Deserializes the named gzipped JSON fixture to <typeparamref name="T"/>.</summary>
    public static T Load<T>(string fileName, JsonSerializerOptions? options = null)
    {
        string path = ResolveFixturePath(fileName);
        using FileStream fileStream = File.OpenRead(path);
        using GZipStream gzipStream = new(fileStream, CompressionMode.Decompress);
        T? result = JsonSerializer.Deserialize<T>(gzipStream, options ?? DefaultOptions);
        return result ?? throw new InvalidOperationException($"Fixture '{fileName}' deserialized to null.");
    }

    /// <summary>Resolves the full path to a fixture file in the test output directory.</summary>
    public static string ResolveFixturePath(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Expected test fixture '{fileName}' at '{path}'.", path);
        }

        return path;
    }
}
