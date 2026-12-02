using Svaram.AI;

namespace Svaram.State;

internal sealed class DefaultExchangeRateService : IExchangeRateService, IDisposable
{
    private readonly ExchangeRateService _inner;

    public DefaultExchangeRateService(TimeProvider timeProvider)
    {
        _inner = new ExchangeRateService(handler: null, timeProvider: timeProvider);
    }

    public Task<ExchangeRateResult?> FetchUsdToInrRateAsync(CancellationToken cancellationToken = default) =>
        _inner.FetchUsdToInrRateAsync(cancellationToken);

    public void Dispose() => _inner.Dispose();
}
