using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Errors raised when validating, querying, or running a local Ollama formatter.</summary>
public sealed class LocalEngineException : Exception
{
    /// <summary>Initializes a new local engine or formatter exception.</summary>
    public LocalEngineException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    /// <summary>Missing local helper executable (<c>svaram-engine.exe</c> or <c>llama-completion.exe</c>).</summary>
    public static LocalEngineException HelperBinaryMissing(string name) =>
        new($"Local engine binary '{name}' was not found. Rebuild Svaram with build_app.ps1.");

    /// <summary>Missing downloaded GGUF weight file.</summary>
    public static LocalEngineException ModelNotDownloaded(string modelName) =>
        new($"Download open-source model '{modelName}' in Preferences before using it.");

    /// <summary>Empty transcript emitted by local speech model.</summary>
    public static LocalEngineException EmptyTranscript() =>
        new("Local speech model returned an empty transcript.");

    /// <summary>Empty response emitted by local text formatter.</summary>
    public static LocalEngineException EmptyFormatterOutput() =>
        new("Local formatter returned an empty response.");
}

/// <summary>Contract for querying and invoking a loopback Ollama server on Windows.</summary>
public interface IOllamaFormatterService
{
    /// <summary>Queries <c>/api/tags</c> on a validated loopback Ollama endpoint and returns sorted model names.</summary>
    Task<IReadOnlyList<string>> ListModelsAsync(string baseUrl, CancellationToken cancellationToken = default);

    /// <summary>Formats dictated text via a validated loopback Ollama <c>/api/chat</c> endpoint.</summary>
    Task<(string FormattedText, string ActionTag)> FormatTextAsync(
        string sourceText,
        string baseUrl,
        string modelName,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        CancellationToken cancellationToken = default);
}

internal sealed record OllamaTagsResponse(
    [property: JsonPropertyName("models")] List<OllamaTagModel>? Models);

internal sealed record OllamaTagModel(
    [property: JsonPropertyName("name")] string? Name);

internal sealed record OllamaChatRequest(
    [property: JsonPropertyName("model")] string Model,
    [property: JsonPropertyName("stream")] bool Stream,
    [property: JsonPropertyName("think")] bool Think,
    [property: JsonPropertyName("messages")] OllamaChatMessage[] Messages);

internal sealed record OllamaChatMessage(
    [property: JsonPropertyName("role")] string Role,
    [property: JsonPropertyName("content")] string Content);

internal sealed record OllamaChatResponse(
    [property: JsonPropertyName("message")] OllamaChatMessage? Message);

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(OllamaTagsResponse))]
[JsonSerializable(typeof(OllamaChatRequest))]
[JsonSerializable(typeof(OllamaChatResponse))]
internal sealed partial class OllamaJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Loopback-restricted HTTP client for local Ollama text formatting, bypassing system HTTP proxies.
/// </summary>
// macOS: OllamaFormatterService
public sealed class OllamaFormatterService : IOllamaFormatterService, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    /// <summary>Initializes an Ollama formatter using a proxy-free loopback HTTP handler or injected handler/client.</summary>
    public OllamaFormatterService(HttpMessageHandler? handler = null)
    {
        if (handler is not null)
        {
            _httpClient = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(30) };
            _ownsHttpClient = true;
        }
        else
        {
            SocketsHttpHandler loopbackHandler = new()
            {
                UseProxy = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };
            _httpClient = new HttpClient(loopbackHandler, disposeHandler: true) { Timeout = TimeSpan.FromSeconds(30) };
            _ownsHttpClient = true;
        }
    }

    /// <summary>Validates that <paramref name="rawUrl"/> targets local loopback (<c>localhost</c>, <c>127.0.0.1</c>, or <c>[::1]</c>).</summary>
    public static Uri? ValidatedLocalhostUri(string? rawUrl)
    {
        string trimmed = (rawUrl ?? string.Empty).Trim();
        if (trimmed.Length == 0
            || !Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri))
        {
            return null;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        string host = uri.DnsSafeHost;
        if (!string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(host, "127.0.0.1", StringComparison.Ordinal)
            && !string.Equals(host, "::1", StringComparison.Ordinal))
        {
            return null;
        }

        return uri;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListModelsAsync(string baseUrl, CancellationToken cancellationToken = default)
    {
        Uri root = ValidatedLocalhostUri(baseUrl)
            ?? throw new LocalEngineException("Ollama URL must target localhost or 127.0.0.1.");

        Uri tagsUri = new(AppendTrailingSlash(root), "api/tags");
        using HttpRequestMessage request = new(HttpMethod.Get, tagsUri);
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

        using HttpResponseMessage response = await _httpClient.SendAsync(request, timeoutCts.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new LocalEngineException($"Ollama server did not respond on {baseUrl}.");
        }

        Stream stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            OllamaTagsResponse? parsed = await JsonSerializer.DeserializeAsync(
                stream,
                OllamaJsonContext.Default.OllamaTagsResponse,
                timeoutCts.Token).ConfigureAwait(false);

            if (parsed?.Models is null)
            {
                return [];
            }

            return parsed.Models
                .Where(static m => !string.IsNullOrWhiteSpace(m.Name))
                .Select(static m => m.Name!)
                .OrderBy(static n => n, StringComparer.Ordinal)
                .ToArray();
        }
    }

    /// <inheritdoc />
    public async Task<(string FormattedText, string ActionTag)> FormatTextAsync(
        string sourceText,
        string baseUrl,
        string modelName,
        OutputMode targetMode,
        string customSystemInstruction = "",
        ActiveAppContext? appContext = null,
        IReadOnlyList<string>? dictionaryTerms = null,
        CancellationToken cancellationToken = default)
    {
        string trimmedSource = (sourceText ?? string.Empty).Trim();
        if (trimmedSource.Length == 0)
        {
            return (string.Empty, targetMode.GetTitle());
        }

        if (targetMode == OutputMode.Direct)
        {
            return (trimmedSource, OutputMode.Direct.GetTitle());
        }

        Uri root = ValidatedLocalhostUri(baseUrl)
            ?? throw new LocalEngineException("Ollama URL must target localhost or 127.0.0.1.");

        string trimmedModel = (modelName ?? string.Empty).Trim();
        if (trimmedModel.Length == 0)
        {
            throw new LocalEngineException("Choose an Ollama model in Preferences first.");
        }

        (string systemPrompt, string userPrompt) = LocalTextPromptHelper.BuildSystemAndUserPrompts(
            sourceText: trimmedSource,
            targetMode: targetMode,
            customSystemInstruction: customSystemInstruction,
            appContext: appContext,
            dictionaryTerms: dictionaryTerms);

        OllamaChatRequest payload = new(
            Model: trimmedModel,
            Stream: false,
            Think: false,
            Messages:
            [
                new OllamaChatMessage("system", systemPrompt),
                new OllamaChatMessage("user", userPrompt),
            ]);

        byte[] bodyBytes = JsonSerializer.SerializeToUtf8Bytes(payload, OllamaJsonContext.Default.OllamaChatRequest);
        Uri chatUri = new(AppendTrailingSlash(root), "api/chat");
        using HttpRequestMessage request = new(HttpMethod.Post, chatUri)
        {
            Content = new ByteArrayContent(bodyBytes),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };

        using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new LocalEngineException($"Ollama request failed for model {trimmedModel}.");
        }

        Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        OllamaChatResponse? parsedResponse;
        await using (stream.ConfigureAwait(false))
        {
            parsedResponse = await JsonSerializer.DeserializeAsync(
                stream,
                OllamaJsonContext.Default.OllamaChatResponse,
                cancellationToken).ConfigureAwait(false);
        }

        string content = parsedResponse?.Message?.Content ?? string.Empty;
        (string formattedText, string actionTag) = LocalTextPromptHelper.ParseFormattedOutput(
            rawResponse: content,
            sourceText: trimmedSource,
            targetMode: targetMode,
            appContext: appContext,
            customInstruction: customSystemInstruction,
            dictionaryTerms: dictionaryTerms);

        if (formattedText.Length == 0)
        {
            throw LocalEngineException.EmptyFormatterOutput();
        }

        return (formattedText, actionTag);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private static Uri AppendTrailingSlash(Uri uri) =>
        uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
}
