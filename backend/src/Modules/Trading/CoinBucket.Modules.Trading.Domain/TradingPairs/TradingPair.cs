namespace CoinBucket.Modules.Trading.Domain.TradingPairs;

/// <summary>
/// A trading pair's configuration (TRD-001): base/quote ledger asset codes, price/quantity filters, price
/// band and status. The row is the source of truth for the API's pre-trade validation and for the pair set
/// registered with the engine at startup; the engine additionally asserts the same filters internally in
/// scaled units (ADR-0006). Amounts are <c>decimal</c> per ADR-0005 and serialized as strings at the API.
/// </summary>
public sealed class TradingPair
{
    public const int SymbolMaxLength = 20;

    public const int AssetCodeMaxLength = 8;

    /// <summary>Default band around the last trade price placements must stay within (TRD-009).</summary>
    public const decimal DefaultBandPercent = 10m;

    // Required by EF Core.
    private TradingPair() { }

    public string Symbol { get; private set; } = string.Empty;

    public string BaseAsset { get; private set; } = string.Empty;

    public string QuoteAsset { get; private set; } = string.Empty;

    /// <summary>Minimum price increment (tick size), a positive decimal.</summary>
    public decimal TickSize { get; private set; }

    /// <summary>Minimum quantity increment (lot/step size), a positive decimal.</summary>
    public decimal StepSize { get; private set; }

    /// <summary>Minimum order value (price × quantity).</summary>
    public decimal MinNotional { get; private set; }

    /// <summary>Band in percent around the engine's last trade price; placements outside are rejected.</summary>
    public decimal BandPercent { get; private set; }

    /// <summary>Decimal places of the base asset per the ledger's asset registry (fees round up to it).</summary>
    public int BasePrecision { get; private set; }

    /// <summary>Decimal places of the quote asset (fees round up to it).</summary>
    public int QuotePrecision { get; private set; }

    public PairStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public const int DefaultBasePrecision = 8;

    public const int DefaultQuotePrecision = 6;

    public static TradingPair Create(
        string symbol,
        string baseAsset,
        string quoteAsset,
        decimal tickSize,
        decimal stepSize,
        decimal minNotional,
        decimal? bandPercent = null,
        PairStatus status = PairStatus.Trading,
        DateTimeOffset? createdAt = null,
        int? basePrecision = null,
        int? quotePrecision = null
    )
    {
        var pair = new TradingPair
        {
            Symbol = NormalizeSymbol(symbol),
            BaseAsset = NormalizeAsset(baseAsset),
            QuoteAsset = NormalizeAsset(quoteAsset),
            TickSize = tickSize,
            StepSize = stepSize,
            MinNotional = minNotional,
            BandPercent = bandPercent ?? DefaultBandPercent,
            BasePrecision = basePrecision ?? DefaultBasePrecision,
            QuotePrecision = quotePrecision ?? DefaultQuotePrecision,
            Status = status,
            CreatedAt = createdAt ?? DateTimeOffset.UnixEpoch,
            UpdatedAt = createdAt ?? DateTimeOffset.UnixEpoch,
        };
        pair.Validate();
        return pair;
    }

    public void UpdateFilters(
        decimal tickSize,
        decimal stepSize,
        decimal minNotional,
        decimal? bandPercent,
        DateTimeOffset updatedAt
    )
    {
        TickSize = tickSize;
        StepSize = stepSize;
        MinNotional = minNotional;
        if (bandPercent is { } band)
        {
            BandPercent = band;
        }

        UpdatedAt = updatedAt;
        Validate();
    }

    /// <summary>Note: filter changes apply to NEW orders; the engine's per-pair config changes on restart.</summary>
    public void Halt(DateTimeOffset at)
    {
        Status = PairStatus.Halted;
        UpdatedAt = at;
    }

    public void Resume(DateTimeOffset at)
    {
        Status = PairStatus.Trading;
        UpdatedAt = at;
    }

    private void Validate()
    {
        if (TickSize <= 0m || StepSize <= 0m)
        {
            throw new ArgumentException("Tick size and step size must be positive.");
        }

        if (MinNotional < 0m)
        {
            throw new ArgumentException("Min notional must not be negative.");
        }

        if (BandPercent <= 0m || BandPercent > 100m)
        {
            throw new ArgumentException("Band percent must be in (0, 100].");
        }

        if (BasePrecision is < 0 or > 18 || QuotePrecision is < 0 or > 18)
        {
            throw new ArgumentException("Asset precisions must be between 0 and 18.");
        }

        if (BaseAsset == QuoteAsset)
        {
            throw new ArgumentException("Base and quote assets must differ.");
        }
    }

    public static string NormalizeSymbol(string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        var normalized = symbol.Trim().ToUpperInvariant();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(normalized.Length, SymbolMaxLength);
        if (normalized.Any(c => c is (< 'A' or > 'Z') and (< '0' or > '9')))
        {
            throw new ArgumentException("Pair symbols are uppercase A–Z and digits (e.g. BTCUSDT).");
        }

        return normalized;
    }

    private static string NormalizeAsset(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        var normalized = code.Trim().ToUpperInvariant();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(normalized.Length, AssetCodeMaxLength);
        if (normalized.Any(c => c is (< 'A' or > 'Z') and (< '0' or > '9')))
        {
            throw new ArgumentException("Asset codes are uppercase A–Z and digits.");
        }

        return normalized;
    }
}
