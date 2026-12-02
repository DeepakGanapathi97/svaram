using System.Net;
using System.Text.Json;
using Svaram.Models;

namespace Svaram.AI;

/// <summary>Fetches daily USD-to-INR foreign exchange rates with primary and ECB fallback sources.</summary>
// macOS: ExchangeRateService
public sealed class ExchangeRateService : IDisposable
{
    private static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(15);

    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _timeout;
    private bool _disposed;

    /// <summary>Initializes an exchange rate service with default network transport.</summary>
    public ExchangeRateService()
        : this(handler: null, timeProvider: null, timeout: null)
    {
    }

    /// <summary>Initializes an exchange rate service with an injectable <see cref="HttpMessageHandler"/> and clock.</summary>
    public ExchangeRateService(
        HttpMessageHandler? handler,
        TimeProvider? timeProvider = null,
        TimeSpan? timeout = null)
    {
        bool ownsHandler = handler is null;
        HttpMessageHandler effectiveHandler = handler ?? HttpClientFactory.CreateDefaultSocketsHandler();
        _httpClient = HttpClientFactory.CreateClient(effectiveHandler, disposeHandler: ownsHandler);
        _timeProvider = timeProvider ?? TimeProvider.System;
        _timeout = timeout is TimeSpan t && t > TimeSpan.Zero ? t : DefaultRequestTimeout;
    }

    /// <summary>Fetches the current USD-to-INR exchange rate, falling back to ECB if the primary source fails.</summary>
    // macOS: ExchangeRateService.fetchUSDToINRRate
    public async Task<ExchangeRateResult?> FetchUsdToInrRateAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        double? primary = await TryFetchRateAsync(PipelineDefaults.ExchangeRateUrls[0], cancellationToken).ConfigureAwait(false);
        if (primary.HasValue)
        {
            return new ExchangeRateResult(primary.Value, "ExchangeRate-API");
        }

        double? fallback = await TryFetchRateAsync(PipelineDefaults.ExchangeRateUrls[1], cancellationToken).ConfigureAwait(false);
        if (fallback.HasValue)
        {
            return new ExchangeRateResult(fallback.Value, "European Central Bank (ECB)");
        }

        return null;
    }

    /// <summary>Releases the underlying <see cref="HttpClient"/>.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _httpClient.Dispose();
    }

    private async Task<double?> TryFetchRateAsync(Uri endpoint, CancellationToken callerToken)
    {
        callerToken.ThrowIfCancellationRequested();

        using CancellationTokenSource timeoutCts = new(_timeout, _timeProvider);
        using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(callerToken, timeoutCts.Token);

        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, endpoint);
            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseContentRead, linkedCts.Token)
                .ConfigureAwait(false);

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return null;
            }

            byte[] payloadBytes = await response.Content.ReadAsByteArrayAsync(linkedCts.Token).ConfigureAwait(false);
            return ParseUsdToInrRate(payloadBytes);
        }
        catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static double? ParseUsdToInrRate(ReadOnlySpan<byte> utf8Json)
    {
        if (utf8Json.IsEmpty)
        {
            return null;
        }

        ExchangeRatePayload? payload = JsonSerializer.Deserialize(utf8Json, ComposeJsonContext.Default.ExchangeRatePayload);
        if (payload?.Rates is null
            || !payload.Rates.TryGetValue("INR", out JsonElement inrElement)
            || inrElement.ValueKind != JsonValueKind.Number
            || !inrElement.TryGetDouble(out double inr)
            || !double.IsFinite(inr)
            || inr <= 0.0)
        {
            return null;
        }

        return inr;
    }
}
