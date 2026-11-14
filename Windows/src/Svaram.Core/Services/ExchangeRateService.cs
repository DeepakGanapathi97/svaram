using System.Text.Json;

namespace Svaram.Core.Services;

public sealed record ExchangeRateState(
    double UsdToInrRate,
    DateTimeOffset? LastUpdatedAt,
    string SourceLabel);

public interface IExchangeRateStore
{
    double LoadCachedRate();
    DateTimeOffset? LoadLastUpdatedAt();
    void SaveCachedRate(double rate, DateTimeOffset updatedAt);
}

public sealed class ExchangeRateService
{
    public const double DefaultFallbackUsdToInrRate = 86.50;
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(24);

    private readonly HttpClient _httpClient;
    private readonly IExchangeRateStore _store;

    public ExchangeRateService(IExchangeRateStore store, HttpClient? httpClient = null)
    {
        _store = store;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public ExchangeRateState GetCurrentState()
    {
        double cached = _store.LoadCachedRate();
        DateTimeOffset? updated = _store.LoadLastUpdatedAt();
        if (cached <= 20.0 || cached >= 300.0)
        {
            cached = DefaultFallbackUsdToInrRate;
        }
        return new ExchangeRateState(
            cached,
            updated,
            updated.HasValue ? $"Live FX (1 USD = ₹{cached:0.00})" : $"Fallback FX (1 USD = ₹{cached:0.00})");
    }

    public async Task<ExchangeRateState> RefreshIfNeededAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        ExchangeRateState current = GetCurrentState();
        if (!force && current.LastUpdatedAt.HasValue && (DateTimeOffset.UtcNow - current.LastUpdatedAt.Value) < RefreshInterval)
        {
            return current;
        }

        double? fetched = await TryFetchOpenErApiAsync(cancellationToken).ConfigureAwait(false)
            ?? await TryFetchFrankfurterAsync(cancellationToken).ConfigureAwait(false);

        if (fetched.HasValue && fetched.Value > 20.0 && fetched.Value < 300.0)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            _store.SaveCachedRate(fetched.Value, now);
            return new ExchangeRateState(fetched.Value, now, $"Live FX (1 USD = ₹{fetched.Value:0.00})");
        }

        return current;
    }

    private async Task<double?> TryFetchOpenErApiAsync(CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage resp = await _httpClient.GetAsync("https://open.er-api.com/v6/latest/USD", cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }
            string json = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("rates", out JsonElement rates) &&
                rates.TryGetProperty("INR", out JsonElement inr) &&
                inr.ValueKind == JsonValueKind.Number)
            {
                return inr.GetDouble();
            }
        }
        catch
        {
            // Non-fatal fallback
        }
        return null;
    }

    private async Task<double?> TryFetchFrankfurterAsync(CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage resp = await _httpClient.GetAsync("https://api.frankfurter.dev/v1/latest?from=USD&to=INR", cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }
            string json = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("rates", out JsonElement rates) &&
                rates.TryGetProperty("INR", out JsonElement inr) &&
                inr.ValueKind == JsonValueKind.Number)
            {
                return inr.GetDouble();
            }
        }
        catch
        {
            // Non-fatal fallback
        }
        return null;
    }
}
