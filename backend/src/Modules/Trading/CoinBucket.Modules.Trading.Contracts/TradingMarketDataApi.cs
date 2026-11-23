using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Trading.Contracts;

// ---------------------------------------------------------------------------------------------
// Exchange market-data reads for other modules (e.g. the public API's /api/v1 endpoints): the live pair
// list, the engine's in-memory book/trades/ticker snapshots, and OHLCV candles. The engine snapshots are
// synchronous reads of in-memory state (no Result — they cannot fail); pair/candle queries hit the
// Trading projections and report expected failures as Results.
// ---------------------------------------------------------------------------------------------

/// <summary>A tradable pair with its pre-trade filters as strings (ADR-0005); status is "trading"/"halted".</summary>
public sealed record PublicPairDto(
    string Symbol,
    string BaseAsset,
    string QuoteAsset,
    string Status,
    string TickSize,
    string StepSize,
    string MinNotional
);

/// <summary>One OHLCV candle bucket; prices and volume as strings, openTime in epoch milliseconds.</summary>
public sealed record CandleDto(long OpenTime, string Open, string High, string Low, string Close, string VolumeBase);

/// <summary>One aggregated order book level (price and the total quantity resting at it).</summary>
public sealed record DepthLevel(decimal Price, decimal Quantity);

/// <summary>Snapshot of the aggregated book: bids descend, asks ascend; sequence is the engine's last applied.</summary>
public sealed record DepthSnapshot(long LastSequence, IReadOnlyList<DepthLevel> Bids, IReadOnlyList<DepthLevel> Asks);

/// <summary>A public trade as served by the market data endpoints; side is the aggressor side.</summary>
public sealed record PublicTrade(
    string Pair,
    Guid TradeId,
    decimal Price,
    decimal Quantity,
    string Side,
    DateTimeOffset Timestamp
);

/// <summary>Rolling 24h ticker stats; nullable fields are null before the pair's first trade.</summary>
public sealed record TickerStats(
    string Pair,
    decimal? LastPrice,
    decimal? ChangePercent,
    decimal? HighPrice,
    decimal? LowPrice,
    decimal VolumeBase,
    decimal VolumeQuote,
    decimal? BestBid,
    decimal? BestAsk
);

/// <summary>Read side of the exchange's own market: pair catalog, live engine snapshots and candles.</summary>
public interface ITradingMarketDataApi
{
    /// <summary>Every tradable pair with its filters, ordered by symbol.</summary>
    Task<Result<IReadOnlyList<PublicPairDto>>> GetPairsAsync(CancellationToken cancellationToken = default);

    /// <summary>OHLCV candles aggregated from exchange trades; interval is one of 1m, 5m, 15m, 1h, 4h, 1d.</summary>
    Task<Result<IReadOnlyList<CandleDto>>> GetCandlesAsync(
        string pair,
        string interval,
        int limit,
        CancellationToken cancellationToken = default
    );

    /// <summary>Top aggregated book levels straight from the engine's in-memory state.</summary>
    DepthSnapshot GetDepth(string pair, int levels);

    /// <summary>Last applied engine sequence for the pair (depth gap detection); 0 when unknown.</summary>
    long GetLastSequence(string pair);

    /// <summary>Most recent public trades, newest first, straight from the engine's in-memory state.</summary>
    IReadOnlyList<PublicTrade> GetRecentTrades(string pair, int limit);

    /// <summary>Rolling 24h stats, or null before the pair's first trade.</summary>
    TickerStats? GetTicker(string pair);
}
