// Windows/src/Svaram.Core/Auth/AuthClient.cs
// PKCE authentication via browser, token exchange, and single-flight token refresh

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Svaram.Core.Api;
using Svaram.Core.Errors;

namespace Svaram.Core.Auth;

public sealed class AuthClient
{
    private static readonly Uri DefaultSupabaseUrl = new("https://bphgqkpyuebnqaoosszg.supabase.co");
    private const string DefaultSupabaseAnonKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6ImJwaGdxa3B5dWVibnFhb29zc3pnIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTI1ODQ4NzEsImV4cCI6MjEwODE2MDg3MX0.m1PD9FNq12XXOyFbHOrnyGWaAcWkszRoDHQG3Y3luDQ";
    private static readonly Uri DefaultWebConnectUrl = new("https://svaram.app/connect");

    private readonly HttpClient _httpClient;
    private readonly ITokenStore _tokenStore;
    private readonly Uri _supabaseUrl;
    private readonly string _supabaseAnonKey;
    private readonly Uri _webConnectUrl;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    private string? _pendingCodeVerifier;

    public AuthClient(
        HttpClient httpClient,
        ITokenStore tokenStore,
        Uri? supabaseUrl = null,
        string? supabaseAnonKey = null,
        Uri? webConnectUrl = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _tokenStore = tokenStore ?? throw new ArgumentNullException(nameof(tokenStore));
        _supabaseUrl = supabaseUrl ?? DefaultSupabaseUrl;
        _supabaseAnonKey = supabaseAnonKey ?? DefaultSupabaseAnonKey;
        _webConnectUrl = webConnectUrl ?? DefaultWebConnectUrl;
    }

    public string? PendingCodeVerifier => _pendingCodeVerifier;

    public static string GenerateCodeVerifier()
    {
        var bytes = new byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Base64UrlEncode(bytes);
    }

    public static string GenerateCodeChallenge(string codeVerifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        return Base64UrlEncode(hash);
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public Uri BuildAuthorizeUrl(out string codeVerifier)
    {
        codeVerifier = GenerateCodeVerifier();
        _pendingCodeVerifier = codeVerifier;
        var challenge = GenerateCodeChallenge(codeVerifier);

        var builder = new UriBuilder(_webConnectUrl)
        {
            Query = $"code_challenge={Uri.EscapeDataString(challenge)}&code_challenge_method=S256&platform=windows"
        };
        return builder.Uri;
    }

    public static (string? Code, string? Error) ParseCallbackUri(Uri uri)
    {
        if (uri == null) return (null, "Invalid callback URI");
        if (!string.Equals(uri.Scheme, "svaram", StringComparison.OrdinalIgnoreCase))
        {
            return (null, "Invalid URI scheme. Expected svaram://");
        }

        var query = uri.Query.TrimStart('?');
        var pairs = query.Split('&', StringSplitOptions.RemoveEmptyEntries);
        string? code = null;
        string? error = null;

        foreach (var pair in pairs)
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0].Replace('+', ' '));
            var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : string.Empty;

            if (string.Equals(key, "code", StringComparison.OrdinalIgnoreCase))
            {
                code = value;
            }
            else if (string.Equals(key, "error_description", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(key, "error", StringComparison.OrdinalIgnoreCase))
            {
                error = value;
            }
        }

        return (code, error);
    }

    public async Task<string> ExchangeCodeAsync(string authCode, string? codeVerifier = null, CancellationToken ct = default)
    {
        var verifier = codeVerifier ?? _pendingCodeVerifier;
        if (string.IsNullOrEmpty(verifier))
        {
            throw new SvaramApiException(ErrorCatalog.Map("INVALID_REQUEST", "Missing PKCE code verifier."));
        }

        var endpoint = new Uri(_supabaseUrl, "auth/v1/token?grant_type=pkce");
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("apikey", _supabaseAnonKey);

        var payload = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["auth_code"] = authCode,
            ["code_verifier"] = verifier
        });
        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(request, ct);
        var json = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new SvaramApiException(ErrorCatalog.Map("UNAUTHENTICATED", "Sign-in exchange failed. Please try again."));
        }

        var tokenResp = JsonSerializer.Deserialize(json, SvaramJsonContext.Default.SupabaseTokenResponse);
        if (tokenResp == null || string.IsNullOrEmpty(tokenResp.AccessToken))
        {
            throw new SvaramApiException(ErrorCatalog.Map("UNAUTHENTICATED", "Invalid token response from authorization server."));
        }

        _pendingCodeVerifier = null;
        _tokenStore.SetAccessToken(tokenResp.AccessToken, tokenResp.ExpiresIn);
        await _tokenStore.SaveRefreshTokenAsync(tokenResp.RefreshToken, ct);

        return tokenResp.AccessToken;
    }

    public async Task<string> EnsureValidAccessTokenAsync(CancellationToken ct = default)
    {
        if (_tokenStore.HasValidAccessToken && !string.IsNullOrEmpty(_tokenStore.AccessToken))
        {
            return _tokenStore.AccessToken;
        }

        // Single-flight lock: concurrent callers wait for the active refresh to finish
        await _refreshLock.WaitAsync(ct);
        try
        {
            // Re-check inside the lock
            if (_tokenStore.HasValidAccessToken && !string.IsNullOrEmpty(_tokenStore.AccessToken))
            {
                return _tokenStore.AccessToken;
            }

            var refreshToken = await _tokenStore.LoadRefreshTokenAsync(ct);
            if (string.IsNullOrEmpty(refreshToken))
            {
                throw new SvaramApiException(ErrorCatalog.Map("UNAUTHENTICATED", "Sign in required to continue."));
            }

            var endpoint = new Uri(_supabaseUrl, "auth/v1/token?grant_type=refresh_token");
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Headers.Add("apikey", _supabaseAnonKey);

            var payload = JsonSerializer.Serialize(new Dictionary<string, string>
            {
                ["refresh_token"] = refreshToken
            });
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

            using var response = await _httpClient.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _tokenStore.ClearAccessToken();
                await _tokenStore.DeleteRefreshTokenAsync(ct);
                throw new SvaramApiException(ErrorCatalog.Map("UNAUTHENTICATED", "Session expired. Please sign in again."));
            }

            var tokenResp = JsonSerializer.Deserialize(json, SvaramJsonContext.Default.SupabaseTokenResponse);
            if (tokenResp == null || string.IsNullOrEmpty(tokenResp.AccessToken))
            {
                throw new SvaramApiException(ErrorCatalog.Map("UNAUTHENTICATED", "Failed to deserialize refresh token response."));
            }

            _tokenStore.SetAccessToken(tokenResp.AccessToken, tokenResp.ExpiresIn);
            await _tokenStore.SaveRefreshTokenAsync(tokenResp.RefreshToken, ct);

            return tokenResp.AccessToken;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task SignOutAsync(CancellationToken ct = default)
    {
        _tokenStore.ClearAccessToken();
        await _tokenStore.DeleteRefreshTokenAsync(ct);
        _pendingCodeVerifier = null;
    }
}
