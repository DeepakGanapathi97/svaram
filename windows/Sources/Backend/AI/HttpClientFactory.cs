using System.Net;

namespace Svaram.AI;

/// <summary>Creates configured <see cref="SocketsHttpHandler"/> and single-owner <see cref="HttpClient"/> instances for <see cref="Svaram.AI"/>.</summary>
internal static class HttpClientFactory
{
    private static readonly TimeSpan DefaultPooledConnectionLifetime = TimeSpan.FromMinutes(2);

    public static SocketsHttpHandler CreateDefaultSocketsHandler() => new()
    {
        PooledConnectionLifetime = DefaultPooledConnectionLifetime,
        EnableMultipleHttp2Connections = true,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
    };

    public static HttpClient CreateClient(HttpMessageHandler handler, bool disposeHandler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return new HttpClient(handler, disposeHandler)
        {
            // Per-request (90s) and total resource (120s) timeouts are driven via TimeProvider.
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }
}
