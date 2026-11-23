namespace CoinBucket.Modules.Trading.Application.Abstractions;

/// <summary>One aggregated order book level (price and the total quantity resting at it).</summary>
public sealed record DepthLevel(decimal Price, decimal Quantity);

/// <summary>A public trade as served by the market data endpoints and the TradesUpdated hub push.</summary>
public sealed record PublicTrade(
    string Pair,
    Guid TradeId,
    decimal Price,
    decimal Quantity,
    string Side,
    DateTimeOffset Timestamp
);

/// <summary>24h rolling ticker stats (MDX-003): all amount fields serialized as strings at the boundary.</summary>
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

/// <summary>
/// Read side of the in-memory exchange market state (MDX-001/002/003): depth, recent trades, ticker and
/// the engine's last trade price, maintained from engine events + periodic book captures by the Trading
/// module's Infrastructure. Amounts stay decimal in-process; endpoints serialize them as strings.
/// </summary>
public interface IExchangeMarketData
{
    /// <summary>Engine last trade price for the pair, or null before the first trade.</summary>
    decimal? GetLastTradePrice(string pair);

    /// <summary>Last applied engine sequence for the pair (depth gap detection); 0 when unknown.</summary>
    long GetLastSequence(string pair);

    /// <summary>Top <paramref name="levels"/> aggregated levels; bids descend, asks ascend.</summary>
    (IReadOnlyList<DepthLevel> Bids, IReadOnlyList<DepthLevel> Asks) GetDepth(string pair, int levels);

    /// <summary>Most recent public trades, newest first.</summary>
    IReadOnlyList<PublicTrade> GetRecentTrades(string pair, int limit);

    /// <summary>Rolling 24h stats, or null before the first trade.</summary>
    TickerStats? GetTicker(string pair);

    /// <summary>
    /// Worst-case quote cost of buying <paramref name="quantity"/> base at market (TRD-002): walks the
    /// current asks; any uncovered remainder is priced at the deepest ask (or last trade price) plus the
    /// configured slippage buffer. Null when there is no reference price at all.
    /// </summary>
    decimal? EstimateMarketBuyCost(string pair, decimal quantity);
}

/// <summary>
/// Lets the placement handler await the engine's first outcome for an order (accept/reject/fill) so the
/// synchronous 202 response can report "rejected" with a reason (pinned FE contract). Implemented by the
/// projection infrastructure: waiters register before submit; the projection completes them on the first
/// event carrying the order id.
/// </summary>
public interface IEngineOutcomeAwaiter
{
    /// <summary>Registers interest in the order's first engine outcome; call BEFORE submitting the command.</summary>
    void Register(Guid orderId);

    /// <summary>
    /// Waits up to <paramref name="timeout"/> for the first outcome. Null on timeout (the command was
    /// durably acknowledged — the outcome still arrives on the hub/stream).
    /// </summary>
    Task<(string Status, string? Reason)?> WaitForFirstOutcomeAsync(
        Guid orderId,
        TimeSpan timeout,
        CancellationToken cancellationToken
    );

    /// <summary>Drops a waiter whose submission failed host-side (no engine outcome will ever arrive).</summary>
    void Abandon(Guid orderId);
}

/// <summary>
/// Registers a pair with a RUNNING engine (TRD-001 admin pair creation): boots the pair's command loop
/// with the pair's filters. Pairs registered at process start go through the host's own startup path.
/// </summary>
public interface IPairEngineRegistrar
{
    /// <summary>True when the pair is live in the engine (already running counts as success).</summary>
    Task<bool> TryStartPairAsync(
        string symbol,
        decimal tickSize,
        decimal stepSize,
        decimal minNotional,
        CancellationToken cancellationToken = default
    );
}
