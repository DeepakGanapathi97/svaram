// Windows/tests/Svaram.Core.Tests/AuthAndSingleFlightTests.cs
// Unit tests for PKCE generation, callback URL parsing, and single-flight token refresh

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Auth;
using Xunit;

namespace Svaram.Core.Tests;

public class AuthAndSingleFlightTests
{
    private sealed class CountingMockHttpMessageHandler : HttpMessageHandler
    {
        private int _requestCount;
        public int RequestCount => _requestCount;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requestCount);
            // Simulate 50ms network delay to allow concurrent callers to contend for single-flight lock
            await Task.Delay(50, cancellationToken);

            var responseJson = """
            {
                "access_token": "mock_new_access_token",
                "token_type": "bearer",
                "expires_in": 3600,
                "refresh_token": "mock_new_refresh_token"
            }
            """;

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
            };
        }
    }

    [Fact]
    public void TestPkceGeneration()
    {
        var verifier = AuthClient.GenerateCodeVerifier();
        Assert.NotNull(verifier);
        Assert.True(verifier.Length >= 43, "PKCE verifier must be at least 43 characters");

        var challenge = AuthClient.GenerateCodeChallenge(verifier);
        Assert.NotNull(challenge);
        Assert.False(challenge.Contains('+'));
        Assert.False(challenge.Contains('/'));
        Assert.False(challenge.Contains('='));
    }

    [Fact]
    public void TestCallbackUriParsing()
    {
        var validUri = new Uri("svaram://auth/callback?code=abc12345");
        var (code, error) = AuthClient.ParseCallbackUri(validUri);
        Assert.Equal("abc12345", code);
        Assert.Null(error);

        var errorUri = new Uri("svaram://auth/callback?error=access_denied&error_description=User+cancelled");
        var (errCode, errDesc) = AuthClient.ParseCallbackUri(errorUri);
        Assert.Null(errCode);
        Assert.Equal("User cancelled", errDesc);
    }

    [Fact]
    public async Task TestSingleFlightTokenRefreshDeduplication()
    {
        var handler = new CountingMockHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var tokenStore = new InMemoryTokenStore();
        await tokenStore.SaveRefreshTokenAsync("valid_initial_refresh_token");

        var authClient = new AuthClient(httpClient, tokenStore);

        // Launch 10 concurrent requests to EnsureValidAccessTokenAsync
        var tasks = new Task<string>[10];
        for (int i = 0; i < 10; i++)
        {
            tasks[i] = authClient.EnsureValidAccessTokenAsync();
        }

        var results = await Task.WhenAll(tasks);

        // Every caller received the new token
        foreach (var token in results)
        {
            Assert.Equal("mock_new_access_token", token);
        }

        // The HTTP refresh endpoint must have been called EXACTLY ONCE (single-flight lock verification)
        Assert.Equal(1, handler.RequestCount);
    }
}
