using Svaram.AI;

namespace Svaram.State;

/// <summary>Fetches live USD-to-INR exchange rates for usage cost display.</summary>
public interface IExchangeRateService
{
    /// <summary>Fetches the current USD-to-INR exchange rate, or null when offline.</summary>
    Task<ExchangeRateResult?> FetchUsdToInrRateAsync(CancellationToken cancellationToken = default);
}
