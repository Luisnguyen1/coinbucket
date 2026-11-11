namespace CoinBucket.Modules.Trading.Domain.Orders;

/// <summary>
/// In-memory price-time-priority book for one pair: bids descending, asks ascending, FIFO by
/// <see cref="Order.ArrivalSequence"/> within each level. Single-threaded by design (one matcher loop per
/// pair, ADR-0006) — no locks. Order removal is O(1) via a node map.
/// </summary>
public sealed class OrderBook
{
    private readonly SortedDictionary<long, LinkedList<Order>> _bids = new(DescendingLongComparer.Instance);
    private readonly SortedDictionary<long, LinkedList<Order>> _asks = new();
    private readonly Dictionary<Guid, Entry> _entries = new();

    private sealed record Entry(bool IsBid, long Price, LinkedListNode<Order> Node);

    private sealed class DescendingLongComparer : IComparer<long>
    {
        public static readonly DescendingLongComparer Instance = new();

        public int Compare(long x, long y) => y.CompareTo(x);
    }

    public int RestingCount => _entries.Count;

    public long? BestBidPrice => _bids.Count > 0 ? _bids.First().Key : null;

    public long? BestAskPrice => _asks.Count > 0 ? _asks.First().Key : null;

    /// <summary>Bid levels, best (highest) first.</summary>
    public IEnumerable<KeyValuePair<long, LinkedList<Order>>> BidLevels => _bids;

    /// <summary>Ask levels, best (lowest) first.</summary>
    public IEnumerable<KeyValuePair<long, LinkedList<Order>>> AskLevels => _asks;

    /// <summary>All resting orders in arrival order (for snapshots and invariant checks).</summary>
    public IEnumerable<Order> AllOrders =>
        _entries.Values.OrderBy(e => e.Node.Value.ArrivalSequence).Select(e => e.Node.Value);

    /// <summary>Rests an order with remaining quantity; keeps FIFO within the price level by arrival sequence.</summary>
    internal void Add(Order order)
    {
        if (order.Remaining <= 0)
        {
            throw new InvalidOperationException(
                $"Order {order.OrderId} cannot rest with remaining quantity {order.Remaining}."
            );
        }

        var side = order.Side == OrderSide.Buy ? _bids : _asks;
        if (!side.TryGetValue(order.Price, out var level))
        {
            level = new LinkedList<Order>();
            side[order.Price] = level;
        }

        // Snapshots restore orders in arrival order, so plain append reproduces time priority.
        var node = level.AddLast(order);
        _entries[order.OrderId] = new Entry(order.Side == OrderSide.Buy, order.Price, node);
    }

    internal bool TryFind(Guid orderId, out Order? order)
    {
        if (_entries.TryGetValue(orderId, out var entry))
        {
            order = entry.Node.Value;
            return true;
        }

        order = null;
        return false;
    }

    internal bool TryRemove(Guid orderId, out Order? order)
    {
        if (!_entries.Remove(orderId, out var entry))
        {
            order = null;
            return false;
        }

        order = entry.Node.Value;
        var side = entry.IsBid ? _bids : _asks;
        var level = side[entry.Price];
        level.Remove(entry.Node);
        if (level.Count == 0)
        {
            side.Remove(entry.Price);
        }

        return true;
    }

    /// <summary>The book side a taker of <paramref name="takerSide"/> matches against.</summary>
    internal SortedDictionary<long, LinkedList<Order>> SideFor(OrderSide takerSide) =>
        takerSide == OrderSide.Buy ? _asks : _bids;

    /// <summary>Drops the node-map entry of a maker the engine removed from its level directly (filled during matching).</summary>
    internal void RemoveEntry(Guid orderId) => _entries.Remove(orderId);

    /// <summary>
    /// Sums the quantity a taker could fill without mutating anything, for FOK atomicity checks. Own
    /// (same-user) orders are skipped unless self trades are allowed — matching the FOK execution rule.
    /// </summary>
    internal long AvailableQuantity(OrderSide takerSide, long? priceLimit, Guid takerUserId, bool includeSelfOrders)
    {
        var side = SideFor(takerSide);
        long total = 0;
        foreach (var (price, level) in side)
        {
            if (priceLimit.HasValue)
            {
                if (takerSide == OrderSide.Buy && price > priceLimit.Value)
                {
                    break;
                }

                if (takerSide == OrderSide.Sell && price < priceLimit.Value)
                {
                    break;
                }
            }

            foreach (var maker in level)
            {
                if (!includeSelfOrders && maker.UserId == takerUserId)
                {
                    continue;
                }

                total += maker.Remaining;
            }
        }

        return total;
    }
}
