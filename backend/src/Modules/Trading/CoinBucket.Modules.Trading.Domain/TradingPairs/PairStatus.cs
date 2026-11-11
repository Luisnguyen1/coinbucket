namespace CoinBucket.Modules.Trading.Domain.TradingPairs;

/// <summary>Lifecycle of a trading pair (TRD-001). A halted pair rejects placements and cancels open orders.</summary>
public enum PairStatus
{
    /// <summary>Orders may be placed, canceled and amended.</summary>
    Trading = 1,

    /// <summary>No new orders; open orders are canceled (admin halt or circuit breaker, TRD-009).</summary>
    Halted = 2,
}
