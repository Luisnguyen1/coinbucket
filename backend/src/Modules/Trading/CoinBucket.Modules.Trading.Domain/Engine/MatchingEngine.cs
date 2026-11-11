using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Domain.Engine;

/// <summary>
/// The deterministic matching state machine for ONE pair (ADR-0006): price-time-priority book, parked
/// stop-limit orders, last trade price, per-pair command and trade counters. It is a pure function of its
/// command sequence — no wall clock, no randomness, no IO, no locks — which is what makes command-log replay
/// and kill-9 recovery exact. The single-threaded host owns one instance per pair and is the only mutator.
///
/// Semantics implemented:
/// - Limit orders with GTC/IOC/FOK/PostOnly; market orders fill up to their quantity and cancel the
///   remainder (no margin); stop-limit orders park until the last trade price reaches the trigger.
/// - Self-trade prevention (STP) per order, default CancelNewest: when a taker would match a resting order
///   of the same user, the mode decides which side(s) get canceled. FOK is atomic: it is pre-checked against
///   the book (own orders excluded unless STP None) and executes exactly the checked plan.
/// - Matching runs inside a command; each trade moves the last trade price, and after trades the parked
///   stops are evaluated in arrival order (a triggered stop matches immediately and may trigger more stops).
/// </summary>
public sealed class MatchingEngine
{
    private readonly PairConfig _config;
    private readonly OrderBook _book = new();
    private readonly List<Order> _stops = [];
    private long _sequence;
    private long _tradeSequence;
    private long? _lastTradePrice;

    public MatchingEngine(PairConfig config)
    {
        _config = config;
        _sequence = 0;
        _tradeSequence = 0;
    }

    internal MatchingEngine(PairConfig config, long sequence, long tradeSequence, long? lastTradePrice)
    {
        _config = config;
        _sequence = sequence;
        _tradeSequence = tradeSequence;
        _lastTradePrice = lastTradePrice;
    }

    public PairConfig Config => _config;

    /// <summary>Sequence of the last applied command; also the arrival sequence assigned to placed orders.</summary>
    public long Sequence => _sequence;

    /// <summary>Number of trades executed since genesis — the counter behind deterministic trade ids.</summary>
    public long TradeSequence => _tradeSequence;

    public long? LastTradePrice => _lastTradePrice;

    public OrderBook Book => _book;

    /// <summary>Parked stop-limit orders in arrival order.</summary>
    public IReadOnlyList<Order> Stops => _stops;

    /// <summary>Applies one command, advances the sequence and returns the emitted events. Never throws for business failures.</summary>
    public EngineCommandResult Apply(EngineCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var sequence = ++_sequence;
        List<EngineEvent> events = [];
        switch (command)
        {
            case PlaceOrderCommand place:
                ApplyPlace(place, sequence, events);
                break;
            case CancelOrderCommand cancel:
                ApplyCancel(cancel, events);
                break;
            case AmendQuantityCommand amend:
                ApplyAmend(amend, events);
                break;
            case ExpireOrderCommand expire:
                ApplyExpire(expire, events);
                break;
            default:
                throw new InvalidOperationException($"Unknown command type '{command.GetType().Name}'.");
        }

        return new EngineCommandResult(sequence, events);
    }

    private void ApplyPlace(PlaceOrderCommand command, long sequence, List<EngineEvent> events)
    {
        var reject = ValidatePlacement(command);
        if (reject.HasValue)
        {
            events.Add(new OrderRejected(command.OrderId, reject.Value));
            return;
        }

        var price = command.Type == OrderType.Market ? 0 : command.Price!.Value;
        var stopPrice = command.Type == OrderType.StopLimit ? command.StopPrice!.Value : 0;
        var order = new Order(
            command.OrderId,
            command.UserId,
            command.ClientOrderId,
            command.Side,
            command.Type,
            command.TimeInForce,
            command.StpMode,
            price,
            stopPrice,
            command.Quantity,
            filledQuantity: 0,
            OrderStatus.New,
            sequence,
            command.Timestamp
        );

        // Post-only orders must not cross: check against the opposite best level before accepting.
        if (command.TimeInForce == TimeInForce.PostOnly && WouldCross(order))
        {
            events.Add(new OrderRejected(command.OrderId, OrderRejectReason.PostOnlyWouldCross));
            return;
        }

        events.Add(
            new OrderAccepted(
                order.OrderId,
                order.UserId,
                order.ClientOrderId,
                order.Side,
                order.Type,
                order.TimeInForce,
                order.StpMode,
                price == 0 ? null : price,
                stopPrice == 0 ? null : stopPrice,
                order.Quantity
            )
        );

        if (order.Type == OrderType.StopLimit)
        {
            // Parked until a trade moves the last trade price to the trigger.
            order.Status = OrderStatus.SuspendedPendingTrigger;
            _stops.Add(order);
            return;
        }

        ExecuteOrder(order, command.Timestamp, events);
        EvaluateStops(command.Timestamp, events);
    }

    private OrderRejectReason? ValidatePlacement(PlaceOrderCommand command)
    {
        if (command.Quantity <= 0 || !ScaledAmount.IsMultipleOf(command.Quantity, _config.StepSize))
        {
            return OrderRejectReason.InvalidQuantity;
        }

        switch (command.Type)
        {
            case OrderType.Limit:
                if (command.Price is not > 0 || !ScaledAmount.IsMultipleOf(command.Price.Value, _config.TickSize))
                {
                    return OrderRejectReason.InvalidPrice;
                }

                // Notional guard uses the limit price (minNotional is scaled by price+quantity scale).
                if ((decimal)command.Price.Value * command.Quantity < _config.MinNotional)
                {
                    return OrderRejectReason.MinNotional;
                }

                break;
            case OrderType.StopLimit:
                if (command.Price is not > 0 || !ScaledAmount.IsMultipleOf(command.Price.Value, _config.TickSize))
                {
                    return OrderRejectReason.InvalidPrice;
                }

                if (
                    command.StopPrice is not > 0
                    || !ScaledAmount.IsMultipleOf(command.StopPrice.Value, _config.TickSize)
                )
                {
                    return OrderRejectReason.InvalidPrice;
                }

                if ((decimal)command.Price.Value * command.Quantity < _config.MinNotional)
                {
                    return OrderRejectReason.MinNotional;
                }

                break;
            case OrderType.Market:
                // A market order has no price to check the notional against; quantity rules above still apply.
                break;
            default:
                return OrderRejectReason.InvalidPrice;
        }

        return null;
    }

    private bool WouldCross(Order order) =>
        order.Side == OrderSide.Buy
            ? _book.BestAskPrice is { } bestAsk && bestAsk <= order.Price
            : _book.BestBidPrice is { } bestBid && bestBid >= order.Price;

    /// <summary>
    /// Matches an accepted order against the book as taker and handles its remainder per type/TIF.
    /// Returns nothing; the taker ends Filled, Canceled (STP/IOC/market remainder) or resting on the book.
    /// </summary>
    private void ExecuteOrder(Order taker, DateTimeOffset commandTimestamp, List<EngineEvent> events)
    {
        long? priceLimit = taker.Type == OrderType.Market ? null : taker.Price;
        var skipSelfOrders = false;

        if (taker.TimeInForce == TimeInForce.Fok)
        {
            // Atomic all-or-nothing: verify the full quantity is available before any fill happens.
            // Own resting orders do not count as liquidity unless self trades are allowed; the matching
            // pass below then skips them silently, so the executed plan equals the checked plan.
            skipSelfOrders = taker.StpMode != SelfTradePreventionMode.None;
            var available = _book.AvailableQuantity(
                taker.Side,
                priceLimit,
                taker.UserId,
                includeSelfOrders: !skipSelfOrders
            );
            if (available < taker.Quantity)
            {
                taker.Status = OrderStatus.Rejected;
                events.Add(new OrderRejected(taker.OrderId, OrderRejectReason.InsufficientLiquidity));
                return;
            }
        }

        var takerCanceledByStp = MatchTaker(taker, commandTimestamp, events, skipSelfOrders);
        if (takerCanceledByStp)
        {
            return;
        }

        if (taker.Remaining == 0)
        {
            taker.Status = OrderStatus.Filled;
            return;
        }

        var marketRemainder = taker.Type == OrderType.Market;
        if (marketRemainder || taker.TimeInForce is TimeInForce.Ioc or TimeInForce.Fok)
        {
            // Market orders never rest (no margin); IOC cancels its remainder; FOK reaching here is a
            // defensive fallback (the pre-check guarantees a full fill) and stays deterministic.
            taker.Status = OrderStatus.Canceled;
            events.Add(
                new OrderCanceled(
                    taker.OrderId,
                    marketRemainder ? OrderCancelReason.MarketRemainder : OrderCancelReason.IocRemainder
                )
            );
            return;
        }

        // GTC and uncrossed PostOnly remainder rest on the book; amended quantity keeps FIFO priority.
        _book.Add(taker);
        taker.Status = taker.FilledQuantity > 0 ? OrderStatus.PartiallyFilled : OrderStatus.New;
    }

    /// <summary>
    /// Walks the opposite book levels in price-time priority, emitting trades, until the taker is filled or
    /// no level crosses. STP: when the next maker belongs to the taker's user, the taker's mode is applied
    /// (CancelNewest cancels the taker, CancelOldest cancels the maker and continues, CancelBoth cancels
    /// both, None trades). With <paramref name="skipSelfOrders"/> (FOK), own makers are skipped silently.
    /// Returns true when the taker was canceled by STP mid-match.
    /// </summary>
    private bool MatchTaker(Order taker, DateTimeOffset commandTimestamp, List<EngineEvent> events, bool skipSelfOrders)
    {
        var opposite = _book.SideFor(taker.Side);

        while (taker.Remaining > 0 && opposite.Count > 0)
        {
            var levelPair = opposite.First();
            var levelPrice = levelPair.Key;
            if (taker.Type != OrderType.Market)
            {
                if (taker.Side == OrderSide.Buy && levelPrice > taker.Price)
                {
                    break;
                }

                if (taker.Side == OrderSide.Sell && levelPrice < taker.Price)
                {
                    break;
                }
            }

            var level = levelPair.Value;
            var node = level.First;
            while (taker.Remaining > 0 && node != null)
            {
                var maker = node.Value;

                if (maker.UserId == taker.UserId && taker.StpMode != SelfTradePreventionMode.None)
                {
                    if (skipSelfOrders)
                    {
                        // FOK pre-checked plan excluded own orders; keep matching other makers.
                        node = node.Next;
                        continue;
                    }

                    switch (taker.StpMode)
                    {
                        case SelfTradePreventionMode.CancelNewest:
                            taker.Status = OrderStatus.Canceled;
                            events.Add(new OrderCanceled(taker.OrderId, OrderCancelReason.SelfTrade));
                            return true;

                        case SelfTradePreventionMode.CancelOldest:
                        {
                            var afterMaker = node.Next;
                            CancelResting(maker, events);
                            node = afterMaker;
                            continue;
                        }

                        case SelfTradePreventionMode.CancelBoth:
                            CancelResting(maker, events);
                            taker.Status = OrderStatus.Canceled;
                            events.Add(new OrderCanceled(taker.OrderId, OrderCancelReason.SelfTrade));
                            return true;

                        default:
                            throw new InvalidOperationException($"Unhandled STP mode {taker.StpMode}.");
                    }
                }

                var fill = Math.Min(taker.Remaining, maker.Remaining);
                var tradeId = DeterministicIds.NewTradeId(_config.Symbol, commandTimestamp, _tradeSequence++);
                maker.FilledQuantity += fill;
                taker.FilledQuantity += fill;
                _lastTradePrice = levelPrice;
                events.Add(
                    new TradeExecuted(
                        tradeId,
                        levelPrice,
                        fill,
                        maker.OrderId,
                        taker.OrderId,
                        taker.Side,
                        maker.UserId,
                        taker.UserId,
                        maker.ArrivalSequence,
                        taker.ArrivalSequence
                    )
                );

                node = maker.Remaining == 0 ? RemoveMaker(level, node, maker) : node.Next;
                if (maker.Remaining > 0)
                {
                    maker.Status = OrderStatus.PartiallyFilled; // partially filled makers keep resting
                }
            }

            if (level.Count == 0)
            {
                opposite.Remove(levelPrice);
            }
        }

        return false;
    }

    private LinkedListNode<Order>? RemoveMaker(LinkedList<Order> level, LinkedListNode<Order> node, Order maker)
    {
        var next = node.Next;
        level.Remove(node);
        maker.Status = OrderStatus.Filled;
        _book.RemoveEntry(maker.OrderId);
        return next;
    }

    private void CancelResting(Order maker, List<EngineEvent> events)
    {
        _book.TryRemove(maker.OrderId, out _);
        maker.Status = OrderStatus.Canceled;
        events.Add(new OrderCanceled(maker.OrderId, OrderCancelReason.SelfTrade));
    }

    /// <summary>
    /// Evaluates parked stops against the last trade price, in arrival order. A triggered stop emits
    /// StopTriggered, becomes an active limit order and matches immediately; its trades can trigger further
    /// stops, so the loop repeats until stable. Always terminates: each stop triggers at most once.
    /// Sell stops trigger when the price trades at or below the trigger; buy stops at or above.
    /// </summary>
    private void EvaluateStops(DateTimeOffset commandTimestamp, List<EngineEvent> events)
    {
        while (_lastTradePrice is { } lastPrice)
        {
            Order? triggered = null;
            foreach (var stop in _stops)
            {
                var hit = stop.Side == OrderSide.Buy ? lastPrice >= stop.StopPrice : lastPrice <= stop.StopPrice;
                if (hit)
                {
                    triggered = stop;
                    break;
                }
            }

            if (triggered is null)
            {
                return;
            }

            _stops.Remove(triggered);
            events.Add(new StopTriggered(triggered.OrderId, lastPrice));
            triggered.Status = OrderStatus.New;
            ExecuteOrder(triggered, commandTimestamp, events);
        }
    }

    private void ApplyCancel(CancelOrderCommand command, List<EngineEvent> events)
    {
        if (_book.TryFind(command.OrderId, out var resting) && resting is { IsOpen: true })
        {
            _book.TryRemove(command.OrderId, out _);
            resting.Status = OrderStatus.Canceled;
            events.Add(new OrderCanceled(command.OrderId, OrderCancelReason.Requested));
            return;
        }

        var stop = _stops.FirstOrDefault(s => s.OrderId == command.OrderId);
        if (stop is not null)
        {
            _stops.Remove(stop);
            stop.Status = OrderStatus.Canceled;
            events.Add(new OrderCanceled(command.OrderId, OrderCancelReason.Requested));
            return;
        }

        events.Add(new OrderRejected(command.OrderId, OrderRejectReason.UnknownOrder));
    }

    private void ApplyAmend(AmendQuantityCommand command, List<EngineEvent> events)
    {
        Order? order = null;
        if (_book.TryFind(command.OrderId, out var resting))
        {
            order = resting;
        }
        else
        {
            order = _stops.FirstOrDefault(s => s.OrderId == command.OrderId);
        }

        if (order is null || !order.IsOpen)
        {
            events.Add(new OrderRejected(command.OrderId, OrderRejectReason.UnknownOrder));
            return;
        }

        // Amend-down only: reduce (or keep) the quantity, never below what is already filled, keeping lot rules.
        if (
            command.NewQuantity <= 0
            || command.NewQuantity > order.Quantity
            || command.NewQuantity <= order.FilledQuantity
            || !ScaledAmount.IsMultipleOf(command.NewQuantity, _config.StepSize)
        )
        {
            events.Add(new OrderRejected(command.OrderId, OrderRejectReason.InvalidAmend));
            return;
        }

        order.Quantity = command.NewQuantity;
        events.Add(new OrderUpdated(command.OrderId, command.NewQuantity));
    }

    private void ApplyExpire(ExpireOrderCommand command, List<EngineEvent> events)
    {
        if (_book.TryRemove(command.OrderId, out var resting))
        {
            resting!.Status = OrderStatus.Expired;
            events.Add(new OrderExpired(command.OrderId));
            return;
        }

        var stop = _stops.FirstOrDefault(s => s.OrderId == command.OrderId);
        if (stop is not null)
        {
            _stops.Remove(stop);
            stop.Status = OrderStatus.Expired;
            events.Add(new OrderExpired(command.OrderId));
            return;
        }

        events.Add(new OrderRejected(command.OrderId, OrderRejectReason.UnknownOrder));
    }

    /// <summary>Serializes the full engine state (resting orders + stops + counters) for a snapshot.</summary>
    public EngineSnapshotState CaptureState() =>
        new(
            _sequence,
            _tradeSequence,
            _lastTradePrice,
            [.. _book.AllOrders.Select(o => o.ToSnapshot()), .. _stops.Select(o => o.ToSnapshot())]
        );

    /// <summary>Rebuilds an engine from a snapshot; replaying later commands onto it reproduces the live engine.</summary>
    public static MatchingEngine Restore(PairConfig config, EngineSnapshotState snapshot)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(snapshot);

        var engine = new MatchingEngine(config, snapshot.Sequence, snapshot.TradeSequence, snapshot.LastTradePrice);
        foreach (var orderSnapshot in snapshot.Orders.OrderBy(o => o.ArrivalSequence))
        {
            var order = orderSnapshot.ToOrder();
            switch (order.Status)
            {
                case OrderStatus.New or OrderStatus.PartiallyFilled:
                    engine._book.Add(order);
                    break;
                case OrderStatus.SuspendedPendingTrigger:
                    engine._stops.Add(order);
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Order {order.OrderId} has terminal status {order.Status} and cannot be restored."
                    );
            }
        }

        return engine;
    }
}
