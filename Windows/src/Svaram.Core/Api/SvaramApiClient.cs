// Windows/src/Svaram.Core/Api/SvaramApiClient.cs
// High-performance API client for Svaram v1 with HTTP/2 pooling and typed error envelopes

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Auth;
using Svaram.Core.Errors;

namespace Svaram.Core.Api;

public sealed class SvaramApiClient : IDisposable
{
    private static readonly Uri DefaultBaseUri = new("https://svaram.app/api/v1/");

    private readonly HttpClient _httpClient;
    private readonly AuthClient? _authClient;
    private readonly bool _ownsHttpClient;

    public SvaramApiClient(AuthClient? authClient = null, Uri? baseUri = null, HttpClient? httpClient = null)
    {
        _authClient = authClient;
        if (httpClient != null)
        {
            _httpClient = httpClient;
            _ownsHttpClient = false;
        }
        else
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(5),
                EnableMultipleHttp2Connections = true
            };

            _httpClient = new HttpClient(handler)
            {
                BaseAddress = baseUri ?? DefaultBaseUri,
                Timeout = TimeSpan.FromSeconds(20),
                DefaultRequestVersion = HttpVersion.Version20
            };
            _ownsHttpClient = true;
        }
    }

    public async Task<ConfigResponse> GetConfigAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "config");
        return await SendAndDeserializeAsync(request, SvaramJsonContext.Default.ConfigResponse, ct);
    }

    public async Task<WalletResponse> GetWalletAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "wallet");
        await AttachAuthHeaderAsync(request, ct);
        return await SendAndDeserializeAsync(request, SvaramJsonContext.Default.WalletResponse, ct);
    }

    public async Task<UserResponse> GetMeAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "me");
        await AttachAuthHeaderAsync(request, ct);
        return await SendAndDeserializeAsync(request, SvaramJsonContext.Default.UserResponse, ct);
    }

    public async Task<DictationResponse> SubmitDictationAsync(
        byte[] audioData,
        DictationMeta meta,
        Guid idempotencyKey,
        string audioContentType = "audio/ogg; codecs=opus",
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "dictations");
        request.Headers.Add("Idempotency-Key", idempotencyKey.ToString());
        await AttachAuthHeaderAsync(request, ct);

        using var multipart = new MultipartFormDataContent();

        // 1. Meta part as application/json
        var metaJson = JsonSerializer.Serialize(meta, SvaramJsonContext.Default.DictationMeta);
        var metaContent = new StringContent(metaJson, Encoding.UTF8, "application/json");
        multipart.Add(metaContent, "meta");

        // 2. Audio part as binary
        var audioContent = new ByteArrayContent(audioData);
        audioContent.Headers.ContentType = MediaTypeHeaderValue.Parse(audioContentType);
        multipart.Add(audioContent, "audio", "recording.ogg");

        request.Content = multipart;
        return await SendAndDeserializeAsync(request, SvaramJsonContext.Default.DictationResponse, ct);
    }

    private async Task AttachAuthHeaderAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (_authClient != null)
        {
            var token = await _authClient.EnsureValidAccessTokenAsync(ct);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
    }

    private async Task<T> SendAndDeserializeAsync<T>(
        HttpRequestMessage request,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo,
        CancellationToken ct)
    {
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, ct);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new SvaramApiException(ErrorCatalog.Map("REQUEST_TIMEOUT", "Request timed out after 20 seconds."));
        }
        catch (HttpRequestException ex)
        {
            throw new SvaramApiException(ErrorCatalog.Map("NETWORK_ERROR", ex.Message), inner: ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                ErrorEnvelope? envelope = null;
                try
                {
                    envelope = JsonSerializer.Deserialize(body, SvaramJsonContext.Default.ErrorEnvelope);
                }
                catch
                {
                    // Fall back to HTTP status code mapping if body is not ErrorEnvelope JSON
                }

                var code = envelope?.Error?.Code ?? response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "UNAUTHENTICATED",
                    HttpStatusCode.Forbidden => "ACCOUNT_PENDING",
                    HttpStatusCode.PaymentRequired => "INSUFFICIENT_BALANCE",
                    HttpStatusCode.TooManyRequests => "RATE_LIMITED",
                    HttpStatusCode.ServiceUnavailable => "SERVICE_PAUSED",
                    _ => "INTERNAL"
                };

                var userError = ErrorCatalog.Map(code, envelope?.Error?.Message ?? response.ReasonPhrase);
                throw new SvaramApiException(userError, envelope?.Error?.RequestId);
            }

            var result = JsonSerializer.Deserialize(body, typeInfo);
            if (result == null)
            {
                throw new SvaramApiException(ErrorCatalog.Map("INTERNAL", "Failed to deserialize server response."));
            }

            return result;
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }
}
