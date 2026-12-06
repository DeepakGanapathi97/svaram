using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Svaram.Core.Services;

/// <summary>
/// Live USD to INR exchange-rate fetcher with primary and European Central Bank fallback endpoints.
/// </summary>
public sealed class ExchangeRateService
{
    private readonly HttpClient _http;

    public ExchangeRateService(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<(double? Rate, string SourceName)> FetchUsdToInrAsync(CancellationToken ct = default)
    {
        try
        {
            using HttpResponseMessage resp = await _http.GetAsync("https://open.er-api.com/v6/latest/USD", ct);
            if (resp.IsSuccessStatusCode)
            {
                string json = await resp.Content.ReadAsStringAsync(ct);
                if (TryExtractInr(json, out double rate))
                {
                    return (Math.Round(rate, 2), "ExchangeRate-API");
                }
            }
        }
        catch { }

        try
        {
            using HttpResponseMessage resp = await _http.GetAsync("https://api.frankfurter.dev/v1/latest?base=USD&symbols=INR", ct);
            if (resp.IsSuccessStatusCode)
            {
                string json = await resp.Content.ReadAsStringAsync(ct);
                if (TryExtractInr(json, out double rate))
                {
                    return (Math.Round(rate, 2), "European Central Bank (ECB)");
                }
            }
        }
        catch { }

        return (null, "offline");
    }

    private static bool TryExtractInr(string json, out double rate)
    {
        rate = 0;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("rates", out JsonElement rates)
                && rates.TryGetProperty("INR", out JsonElement inrProp)
                && inrProp.TryGetDouble(out double val) && val > 0)
            {
                rate = val;
                return true;
            }
        }
        catch { }
        return false;
    }
}
