// Windows/src/Svaram.Core/Auth/ITokenStore.cs
// Interface for secure persistent storage of refresh tokens and in-memory access token management

using System.Threading;
using System.Threading.Tasks;

namespace Svaram.Core.Auth;

public interface ITokenStore
{
    string? AccessToken { get; }
    bool HasValidAccessToken { get; }
    void SetAccessToken(string token, int expiresInSeconds);
    void ClearAccessToken();

    Task<string?> LoadRefreshTokenAsync(CancellationToken ct = default);
    Task SaveRefreshTokenAsync(string refreshToken, CancellationToken ct = default);
    Task DeleteRefreshTokenAsync(CancellationToken ct = default);
}

public sealed class InMemoryTokenStore : ITokenStore
{
    private string? _accessToken;
    private long _accessTokenExpiresAtUnixSec;
    private string? _refreshToken;

    public string? AccessToken => _accessToken;

    public bool HasValidAccessToken
    {
        get
        {
            if (string.IsNullOrEmpty(_accessToken)) return false;
            // 30-second skew guard
            var nowSec = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return _accessTokenExpiresAtUnixSec > (nowSec + 30);
        }
    }

    public void SetAccessToken(string token, int expiresInSeconds)
    {
        _accessToken = token;
        _accessTokenExpiresAtUnixSec = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() + expiresInSeconds;
    }

    public void ClearAccessToken()
    {
        _accessToken = null;
        _accessTokenExpiresAtUnixSec = 0;
    }

    public Task<string?> LoadRefreshTokenAsync(CancellationToken ct = default)
    {
        return Task.FromResult(_refreshToken);
    }

    public Task SaveRefreshTokenAsync(string refreshToken, CancellationToken ct = default)
    {
        _refreshToken = refreshToken;
        return Task.CompletedTask;
    }

    public Task DeleteRefreshTokenAsync(CancellationToken ct = default)
    {
        _refreshToken = null;
        return Task.CompletedTask;
    }
}
