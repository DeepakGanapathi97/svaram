using System.Globalization;

namespace Svaram.Models;

/// <summary>Provides raw values, symbols, display names, and region defaults for <see cref="UsageCurrency"/>.</summary>
public static class UsageCurrencyExtensions
{
    /// <summary>Gets all supported usage currencies in canonical Swift CaseIterable order.</summary>
    public static IReadOnlyList<UsageCurrency> AllCases { get; } =
    [
        UsageCurrency.Inr,
        UsageCurrency.Usd,
    ];

    /// <summary>Parses a persisted Swift raw value string into a <see cref="UsageCurrency"/>.</summary>
    public static bool TryParseRawValue(string? rawValue, out UsageCurrency currency)
    {
        switch (rawValue)
        {
            case "INR":
                currency = UsageCurrency.Inr;
                return true;
            case "USD":
                currency = UsageCurrency.Usd;
                return true;
            default:
                currency = default;
                return false;
        }
    }

    /// <summary>Returns the canonical Swift raw value string for the currency.</summary>
    public static string ToRawValue(this UsageCurrency currency) => currency switch
    {
        UsageCurrency.Inr => "INR",
        UsageCurrency.Usd => "USD",
        _ => throw new ArgumentOutOfRangeException(nameof(currency), currency, null),
    };

    /// <summary>Returns the stable identifier matching the Swift raw value.</summary>
    public static string GetId(this UsageCurrency currency) => currency.ToRawValue();

    /// <summary>Returns the ISO currency code.</summary>
    public static string GetCode(this UsageCurrency currency) => currency.ToRawValue();

    /// <summary>Returns the currency symbol.</summary>
    public static string GetSymbol(this UsageCurrency currency) => currency switch
    {
        UsageCurrency.Inr => "₹",
        UsageCurrency.Usd => "$",
        _ => throw new ArgumentOutOfRangeException(nameof(currency), currency, null),
    };

    /// <summary>Returns the formatted currency display label.</summary>
    public static string GetDisplayName(this UsageCurrency currency) => currency switch
    {
        UsageCurrency.Inr => "₹ INR",
        UsageCurrency.Usd => "$ USD",
        _ => throw new ArgumentOutOfRangeException(nameof(currency), currency, null),
    };

    /// <summary>Returns the default currency for the specified or current region.</summary>
    public static UsageCurrency DefaultCurrency(RegionInfo? region = null) =>
        IsDeviceInIndia(region) ? UsageCurrency.Inr : UsageCurrency.Usd;

    /// <summary>Returns whether the specified or current region resolves to India or INR.</summary>
    public static bool IsDeviceInIndia(RegionInfo? region = null)
    {
        RegionInfo effective = region ?? RegionInfo.CurrentRegion;
        return effective.TwoLetterISORegionName.Equals("IN", StringComparison.OrdinalIgnoreCase)
            || effective.ISOCurrencySymbol.Equals("INR", StringComparison.OrdinalIgnoreCase);
    }
}
