namespace Svaram.AI;

/// <summary>Represents a fetched USD-to-INR exchange rate and the provider display name.</summary>
public sealed record ExchangeRateResult(double Rate, string Source);
