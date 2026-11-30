using System.Text.Json.Serialization;
using Svaram.Models.Serialization;

namespace Svaram.Models;

/// <summary>Defines supported display currencies for cost estimation.</summary>
[JsonConverter(typeof(UsageCurrencyJsonConverter))]
public enum UsageCurrency
{
    /// <summary>Indian Rupee (INR).</summary>
    Inr,

    /// <summary>United States Dollar (USD).</summary>
    Usd,
}
