using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Classifies transient cloud failures and computes single-retry backoff delays.</summary>
public static class RetryPolicy
{
    /// <summary>Delay in seconds before retrying a non-429 transient failure.</summary>
    // macOS: GeminiService.transientRetryDelaySeconds
    public const double TransientRetryDelaySeconds = PipelineDefaults.TransientRetryDelaySeconds;

    /// <summary>Delay in seconds before retrying an HTTP 429 rate-limit response.</summary>
    // macOS: GeminiService.retryDelaySeconds(for:) for 429
    public const double RateLimitRetryDelaySeconds = 2.0;

    /// <summary>Returns whether an HTTP status code represents a transient failure worth one retry.</summary>
    // macOS: GeminiService.isTransient(statusCode:)
    public static bool IsTransient(int statusCode) =>
        statusCode == 408 || statusCode == 429 || (statusCode >= 500 && statusCode <= 599);

    /// <summary>Returns whether an exception represents a transient network, timeout, or server failure.</summary>
    // macOS: GeminiService.isTransient(error:)
    public static bool IsTransient(Exception? exception)
    {
        if (exception is null)
        {
            return false;
        }

        if (exception is ComposeServiceException serviceEx)
        {
            if (serviceEx.Kind is ComposeErrorKind.Timeout or ComposeErrorKind.NetworkError)
            {
                return true;
            }

            return serviceEx.HttpStatusCode is int status && IsTransient(status);
        }

        if (exception is TimeoutException)
        {
            return true;
        }

        if (exception is TaskCanceledException canceledEx && canceledEx.InnerException is TimeoutException)
        {
            return true;
        }

        if (exception is OperationCanceledException)
        {
            return false;
        }

        if (exception is HttpRequestException httpEx)
        {
            if (httpEx.StatusCode is HttpStatusCode statusCode)
            {
                return IsTransient((int)statusCode);
            }

            if (httpEx.HttpRequestError is
                HttpRequestError.ConnectionError or
                HttpRequestError.NameResolutionError or
                HttpRequestError.SecureConnectionError or
                HttpRequestError.ResponseEnded or
                HttpRequestError.ProxyTunnelError)
            {
                return !IsOfflineSocketError(httpEx.InnerException);
            }

            return IsTransientTransportException(httpEx.InnerException);
        }

        return IsTransientTransportException(exception);
    }

    /// <summary>Returns the backoff delay before the single retry attempt for the given failure.</summary>
    // macOS: GeminiService.retryDelaySeconds(for:)
    public static TimeSpan GetRetryDelay(Exception? exception)
    {
        if (exception is ComposeServiceException { HttpStatusCode: 429 }
            || exception is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests })
        {
            return TimeSpan.FromSeconds(RateLimitRetryDelaySeconds);
        }

        return TimeSpan.FromSeconds(TransientRetryDelaySeconds);
    }

    private static bool IsTransientTransportException(Exception? exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case TimeoutException:
                case AuthenticationException:
                    return true;
                case SocketException socketEx:
                    return IsTransientSocketError(socketEx.SocketErrorCode);
                case IOException:
                    return !IsOfflineSocketError(current.InnerException);
            }
        }

        return false;
    }

    private static bool IsOfflineSocketError(Exception? exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SocketException socketEx
                && socketEx.SocketErrorCode is SocketError.NetworkDown or SocketError.NetworkUnreachable)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTransientSocketError(SocketError error) => error is
        SocketError.ConnectionReset or
        SocketError.ConnectionAborted or
        SocketError.ConnectionRefused or
        SocketError.Shutdown or
        SocketError.NetworkReset or
        SocketError.TimedOut or
        SocketError.HostNotFound or
        SocketError.TryAgain or
        SocketError.NoData;
}
