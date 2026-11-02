// Windows/tests/Svaram.Core.Tests/ApiClientTests.cs
// Unit tests for SvaramApiClient, DTO source-generated JSON serialization, and error handling

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Api;
using Svaram.Core.Auth;
using Svaram.Core.Errors;
using Xunit;

namespace Svaram.Core.Tests;

public class ApiClientTests
{
    private sealed class MockApiHttpMessageHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }

        public HttpStatusCode NextStatusCode { get; set; } = HttpStatusCode.OK;
        public string NextResponseBody { get; set; } = "{}";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            if (request.Content != null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return new HttpResponseMessage(NextStatusCode)
            {
                Content = new StringContent(NextResponseBody, Encoding.UTF8, "application/json")
            };
        }
    }

    [Fact]
    public void TestDtoSerializationSourceGenContext()
    {
        var meta = new DictationMeta(
            Mode: "smart_contextual",
            Platform: "windows",
            ClientVersion: "1.0.0",
            EstimatedSeconds: 15,
            AppContext: new AppContextDto("Chrome", "browser", "com.google.Chrome", "Google Docs")
        );

        var json = JsonSerializer.Serialize(meta, SvaramJsonContext.Default.DictationMeta);
        Assert.Contains("\"mode\":\"smart_contextual\"", json);
        Assert.Contains("\"platform\":\"windows\"", json);

        var deserialized = JsonSerializer.Deserialize(json, SvaramJsonContext.Default.DictationMeta);
        Assert.NotNull(deserialized);
        Assert.Equal("smart_contextual", deserialized.Mode);
        Assert.Equal("windows", deserialized.Platform);
        Assert.Equal(15, deserialized.EstimatedSeconds);
    }

    [Fact]
    public async Task TestSubmitDictationSendsMultipartAndIdempotencyKey()
    {
        var handler = new MockApiHttpMessageHandler
        {
            NextStatusCode = HttpStatusCode.OK,
            NextResponseBody = """
            {
                "dictation_id": "00000000-0000-0000-0000-000000000001",
                "text": "Transcribed voice note",
                "transcript": "transcribed voice note",
                "action_tag": "FINAL",
                "display_status": "Pasted",
                "billed_seconds": 12,
                "new_balance_seconds": 3588,
                "low_balance": false
            }
            """
        };

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://svaram.app/api/v1/") };
        var tokenStore = new InMemoryTokenStore();
        tokenStore.SetAccessToken("mock_access_token_123", 3600);

        var authClient = new AuthClient(httpClient, tokenStore);
        using var client = new SvaramApiClient(authClient, httpClient: httpClient);

        var idempotencyKey = Guid.NewGuid();
        var audioBytes = new byte[] { 0x4F, 0x67, 0x67, 0x53, 0x00, 0x02 }; // OggS header
        var meta = new DictationMeta("smart", "windows", "1.0.0", 12, new AppContextDto("Slack", "chat"));

        var response = await client.SubmitDictationAsync(audioBytes, meta, idempotencyKey);

        Assert.NotNull(response);
        Assert.Equal("Transcribed voice note", response.Text);
        Assert.Equal(12, response.BilledSeconds);

        // Verify HTTP headers and idempotency key
        Assert.NotNull(handler.LastRequest);
        Assert.True(handler.LastRequest.Headers.TryGetValues("Idempotency-Key", out var headerVals));
        Assert.Equal(idempotencyKey.ToString(), System.Linq.Enumerable.First(headerVals));
        Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization?.Scheme);
        Assert.Equal("mock_access_token_123", handler.LastRequest.Headers.Authorization?.Parameter);

        // Verify multipart content contains meta and audio parts
        Assert.NotNull(handler.LastRequestBody);
        Assert.Contains("meta", handler.LastRequestBody);
        Assert.Contains("audio", handler.LastRequestBody);
    }

    [Fact]
    public async Task TestApiErrorEnvelopeHandling()
    {
        var handler = new MockApiHttpMessageHandler
        {
            NextStatusCode = HttpStatusCode.PaymentRequired,
            NextResponseBody = """
            {
                "error": {
                    "code": "INSUFFICIENT_BALANCE",
                    "message": "Wallet balance is zero. Top up to continue.",
                    "retryable": false,
                    "request_id": "req_12345"
                }
            }
            """
        };

        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://svaram.app/api/v1/") };
        var tokenStore = new InMemoryTokenStore();
        tokenStore.SetAccessToken("mock_token", 3600);
        var authClient = new AuthClient(httpClient, tokenStore);
        using var client = new SvaramApiClient(authClient, httpClient: httpClient);

        var ex = await Assert.ThrowsAsync<SvaramApiException>(() => client.GetWalletAsync());
        Assert.Equal("INSUFFICIENT_BALANCE", ex.UserError.Code);
        Assert.Equal("Out of minutes", ex.UserError.Title);
        Assert.False(ex.UserError.IsRetryable);
        Assert.Equal("req_12345", ex.RequestId);
    }
}
