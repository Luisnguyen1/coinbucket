using System.Globalization;
using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Domain;

/// <summary>
/// A trading pair's engine configuration. All engine amounts are scaled integers: prices use
/// <see cref="PriceScale"/> decimals, quantities use <see cref="QuantityScale"/> decimals, and notionals use
/// their sum (price × quantity of two scaled longs carries both scales). Conversion from user-facing decimals
/// happens once, at the module boundary, and must be exact.
/// </summary>
public sealed record PairConfig
{
    public PairConfig(string symbol, int priceScale, int quantityScale, long tickSize, long stepSize, long minNotional)
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            throw new ArgumentException("Pair symbol is required.", nameof(symbol));
        }

        if (priceScale is < 0 or > 18 || quantityScale is < 0 or > 18)
        {
            throw new ArgumentOutOfRangeException(nameof(priceScale), "Scales must be between 0 and 18.");
        }

        if (tickSize <= 0 || stepSize <= 0 || minNotional < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tickSize), "Tick/step sizes must be positive.");
        }

        Symbol = symbol;
        PriceScale = priceScale;
        QuantityScale = quantityScale;
        TickSize = tickSize;
        StepSize = stepSize;
        MinNotional = minNotional;
    }

    public string Symbol { get; }

    public int PriceScale { get; }

    public int QuantityScale { get; }

    /// <summary>Minimum price increment, in scaled price units.</summary>
    public long TickSize { get; }

    /// <summary>Minimum quantity increment, in scaled quantity units.</summary>
    public long StepSize { get; }

    /// <summary>Minimum price × quantity, scaled by <see cref="PriceScale"/> + <see cref="QuantityScale"/>.</summary>
    public long MinNotional { get; }

    /// <summary>Default scale for both price and quantity (8 decimals — enough for crypto precision, safe in long).</summary>
    public const int DefaultScale = 8;

    /// <summary>Default filters used by the engine host when no per-pair override is registered.</summary>
    public static PairConfig Default(string symbol) => Create(symbol, 0.01m, 0.000001m, 10m);

    public static PairConfig Create(
        string symbol,
        decimal tickSize,
        decimal stepSize,
        decimal minNotional,
        int? priceScale = null,
        int? quantityScale = null
    )
    {
        var ps = priceScale ?? DefaultScale;
        var qs = quantityScale ?? DefaultScale;

        if (!ScaledAmount.TryToScaled(tickSize, ps, out var tick) || tick <= 0)
        {
            throw new ArgumentException(
                $"Tick size {tickSize.ToString("G", CultureInfo.InvariantCulture)} is not representable at price scale {ps}.",
                nameof(tickSize)
            );
        }

        if (!ScaledAmount.TryToScaled(stepSize, qs, out var step) || step <= 0)
        {
            throw new ArgumentException(
                $"Step size {stepSize.ToString("G", CultureInfo.InvariantCulture)} is not representable at quantity scale {qs}.",
                nameof(stepSize)
            );
        }

        if (!ScaledAmount.TryToScaled(minNotional, ps + qs, out var notional) || notional < 0)
        {
            throw new ArgumentException(
                $"Min notional {minNotional.ToString("G", CultureInfo.InvariantCulture)} is not representable at scale {ps + qs}.",
                nameof(minNotional)
            );
        }

        return new PairConfig(symbol, ps, qs, tick, step, notional);
    }

    public decimal PriceToDecimal(long price) => ScaledAmount.ToDecimal(price, PriceScale);

    public decimal QuantityToDecimal(long quantity) => ScaledAmount.ToDecimal(quantity, QuantityScale);

    /// <summary>Filters DTO shape (decimals) for validation at the module boundary — mirrors Trading.Contracts.PairFilters.</summary>
    public (decimal TickSize, decimal StepSize, decimal MinNotional) ToFilters() =>
        (
            PriceToDecimal(TickSize),
            QuantityToDecimal(StepSize),
            ScaledAmount.ToDecimal(MinNotional, PriceScale + QuantityScale)
        );
}
