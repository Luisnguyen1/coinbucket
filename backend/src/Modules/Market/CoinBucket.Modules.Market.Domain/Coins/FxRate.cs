namespace CoinBucket.Modules.Market.Domain.Coins;

/// <summary>
/// Fiat exchange rate against USD (how many units of <see cref="Currency"/> equal 1 USD),
/// synced hourly by the FX worker. USD itself is stored with rate 1.
/// </summary>
public sealed class FxRate
{
    // Required by EF Core.
    private FxRate() { }

    public FxRate(string currency, decimal ratePerUsd, DateTimeOffset updatedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        Currency = currency.Trim().ToUpperInvariant();
        Update(ratePerUsd, updatedAt);
    }

    /// <summary>ISO 4217 code, uppercase ("USD", "EUR", "VND").</summary>
    public string Currency { get; private set; } = string.Empty;

    public decimal RatePerUsd { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(decimal ratePerUsd, DateTimeOffset updatedAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ratePerUsd);

        RatePerUsd = ratePerUsd;
        UpdatedAt = updatedAt;
    }
}
