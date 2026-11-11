using System.Collections.Concurrent;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Trading.Infrastructure.MarketData;

/// <summary>
/// The in-memory exchange market state (MDX-001/002/003, TRD-009): per pair — last trade price, last engine
/// sequence, aggregated depth (rebuilt from engine captures by the publisher), the recent-trades deque, the
/// rolling 24h ticker window and the 60s price window behind the circuit breaker. The projection service is
/// the only writer for trade-driven facts; the depth publisher refreshes depth. Locking is per pair.
/// </summary>
public sealed class ExchangeMarketState(IOptions<TradingEngineOptions> options) : IExchangeMarketData
{
    private readonly ConcurrentDictionary<string, PairMarketState> _pairs = new(StringComparer.Ordinal);

    public static string GroupName(string pair) => $"pair:{pair.Trim().ToUpperInvariant()}";

    internal PairMarketState EnsurePair(string pair)
    {
        var symbol = pair.Trim().ToUpperInvariant();
        return _pairs.GetOrAdd(symbol, _ => new PairMarketState(symbol, options.Value));
    }

    internal bool TryGetPair(string pair, out PairMarketState state) =>
        _pairs.TryGetValue(pair.Trim().ToUpperInvariant(), out state!);

    internal IEnumerable<PairMarketState> AllPairs => _pairs.Values;

    // --- IExchangeMarketData read side ---

    public decimal? GetLastTradePrice(string pair) => TryGetPair(pair, out var state) ? state.LastTradePrice : null;

    public long GetLastSequence(string pair) => TryGetPair(pair, out var state) ? state.LastSequence : 0;

    public (IReadOnlyList<DepthLevel> Bids, IReadOnlyList<DepthLevel> Asks) GetDepth(string pair, int levels)
    {
        if (!TryGetPair(pair, out var state))
        {
            return ([], []);
        }

        return (state.GetBids(levels), state.GetAsks(levels));
    }

    public IReadOnlyList<PublicTrade> GetRecentTrades(string pair, int limit) =>
        TryGetPair(pair, out var state) ? state.GetRecentTrades(limit) : [];

    public TickerStats? GetTicker(string pair)
    {
        if (!TryGetPair(pair, out var state))
        {
            return null;
        }

        return state.BuildTicker();
    }

    public decimal? EstimateMarketBuyCost(string pair, decimal quantity)
    {
        if (!TryGetPair(pair, out var state))
        {
            return null;
        }

        return state.EstimateMarketBuyCost(quantity);
    }
}

/// <summary>Per-pair mutable market state; all mutation happens under <c>lock (this)</c>.</summary>
public sealed class PairMarketState(string symbol, TradingEngineOptions settings)
{
    private readonly object _gate = new();

    private readonly Queue<PublicTrade> _recentTrades = new();

    /// <summary>(timestamp, price, quantity) of the last 24h; evicted lazily on read/write.</summary>
    private readonly Queue<(DateTimeOffset Time, decimal Price, decimal Quantity)> _tickerWindow = new();

    /// <summary>Circuit-breaker price samples (TRD-009): last 60s of (time, price).</summary>
    private readonly Queue<(DateTimeOffset Time, decimal Price)> _breakerWindow = new();

    private IReadOnlyList<DepthLevel> _bids = [];

    private IReadOnlyList<DepthLevel> _asks = [];

    private bool _depthDirty = true;

    public string Symbol { get; } = symbol;

    public long LastSequence { get; private set; }

    public decimal? LastTradePrice { get; private set; }

    /// <summary>Record one executed trade: price windows, recent trades, dirty depth. Returns true when the
    /// circuit breaker trips (price moved more than the configured percent within the window).</summary>
    public bool OnTrade(PublicTrade trade)
    {
        lock (_gate)
        {
            LastTradePrice = trade.Price;
            _recentTrades.Enqueue(trade);
            while (_recentTrades.Count > 1000)
            {
                _recentTrades.Dequeue();
            }

            var now = trade.Timestamp;
            _tickerWindow.Enqueue((now, trade.Price, trade.Quantity));
            EvictTicker(now - TimeSpan.FromHours(24));

            _breakerWindow.Enqueue((now, trade.Price));
            while (_breakerWindow.Count > 0 && _breakerWindow.Peek().Time < now - TimeSpan.FromSeconds(60))
            {
                _breakerWindow.Dequeue();
            }

            _depthDirty = true;
            return CircuitBreakerTripped();
        }
    }

    public void OnSequence(long sequence)
    {
        lock (_gate)
        {
            if (sequence > LastSequence)
            {
                LastSequence = sequence;
            }
        }
    }

    /// <summary>True once per book change; the depth publisher clears it after pushing.</summary>
    public bool IsDepthDirty
    {
        get
        {
            lock (_gate)
            {
                return _depthDirty;
            }
        }
    }

    public void MarkDepthDirty()
    {
        lock (_gate)
        {
            _depthDirty = true;
        }
    }

    public void UpdateDepth(long sequence, IReadOnlyList<DepthLevel> bids, IReadOnlyList<DepthLevel> asks)
    {
        lock (_gate)
        {
            _bids = bids;
            _asks = asks;
            _depthDirty = false;
            if (sequence > LastSequence)
            {
                LastSequence = sequence;
            }
        }
    }

    public IReadOnlyList<DepthLevel> GetBids(int levels)
    {
        lock (_gate)
        {
            return [.. _bids.Take(levels)];
        }
    }

    public IReadOnlyList<DepthLevel> GetAsks(int levels)
    {
        lock (_gate)
        {
            return [.. _asks.Take(levels)];
        }
    }

    public IReadOnlyList<PublicTrade> GetRecentTrades(int limit)
    {
        lock (_gate)
        {
            return _recentTrades.Reverse().Take(limit).ToArray();
        }
    }

    public TickerStats BuildTicker()
    {
        lock (_gate)
        {
            EvictTicker(DateTimeOffset.UtcNow - TimeSpan.FromHours(24));
            var inWindow = _tickerWindow.ToArray();
            if (inWindow.Length == 0)
            {
                return new TickerStats(
                    Symbol,
                    LastTradePrice,
                    null,
                    null,
                    null,
                    0m,
                    0m,
                    BestBidLocked(),
                    BestAskLocked()
                );
            }

            decimal high = inWindow[0].Price;
            decimal low = inWindow[0].Price;
            decimal volumeBase = 0m;
            decimal volumeQuote = 0m;
            foreach (var (_, price, quantity) in inWindow)
            {
                high = Math.Max(high, price);
                low = Math.Min(low, price);
                volumeBase += quantity;
                volumeQuote += quantity * price;
            }

            var open = inWindow[0].Price;
            var last = LastTradePrice ?? inWindow[^1].Price;
            decimal? changePercent = open != 0m ? Math.Round((last - open) / open * 100m, 4) : null;
            return new TickerStats(
                Symbol,
                last,
                changePercent,
                high,
                low,
                volumeBase,
                volumeQuote,
                BestBidLocked(),
                BestAskLocked()
            );
        }

        decimal? BestBidLocked() => _bids.Count > 0 ? _bids[0].Price : (decimal?)null;

        decimal? BestAskLocked() => _asks.Count > 0 ? _asks[0].Price : (decimal?)null;
    }

    /// <summary>Worst-case quote cost of a market buy (TRD-002): walk the asks; uncovered remainder is priced
    /// at the deepest ask (or last trade) plus the configured slippage buffer. Null without any reference.</summary>
    public decimal? EstimateMarketBuyCost(decimal quantity)
    {
        lock (_gate)
        {
            if (_asks.Count == 0)
            {
                return LastTradePrice is { } reference ? quantity * reference * (1m + BufferFactor) : null;
            }

            var cost = 0m;
            var remaining = quantity;
            decimal worstAsk = _asks[^1].Price;
            foreach (var ask in _asks)
            {
                worstAsk = ask.Price;
                if (remaining <= ask.Quantity)
                {
                    cost += remaining * ask.Price;
                    remaining = 0m;
                    break;
                }

                cost += ask.Quantity * ask.Price;
                remaining -= ask.Quantity;
            }

            if (remaining > 0m)
            {
                cost += remaining * Math.Max(worstAsk, LastTradePrice ?? worstAsk);
            }

            return cost * (1m + BufferFactor);
        }
    }

    private decimal BufferFactor => settings.MarketOrderSlippageBufferPercent / 100m;

    private bool CircuitBreakerTripped()
    {
        if (_breakerWindow.Count < 2)
        {
            return false;
        }

        decimal max = decimal.MinValue;
        decimal min = decimal.MaxValue;
        foreach (var (_, price) in _breakerWindow)
        {
            max = Math.Max(max, price);
            min = Math.Min(min, price);
        }

        return min != 0m && (max - min) / min * 100m > settings.CircuitBreakerPercent;
    }

    private void EvictTicker(DateTimeOffset cutoff)
    {
        while (_tickerWindow.Count > 0 && _tickerWindow.Peek().Time < cutoff)
        {
            _tickerWindow.Dequeue();
        }
    }
}
