using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Domain.Engine;

/// <summary>
/// Output of the matching engine, in emission order within one applied command. Consumers (settlement,
/// projections, user streams) key trade handling on <see cref="TradeExecuted.TradeId"/> for exactly-once.
/// </summary>
public abstract record EngineEvent;

public sealed record OrderAccepted(
    Guid OrderId,
    Guid UserId,
    string? ClientOrderId,
    OrderSide Side,
    OrderType Type,
    TimeInForce TimeInForce,
    SelfTradePreventionMode StpMode,
    long? Price,
    long? StopPrice,
    long Quantity
) : EngineEvent;

/// <summary>Business rejection at or during placement (validation, post-only cross, FOK liquidity, unknown order).</summary>
public sealed record OrderRejected(Guid OrderId, OrderRejectReason Reason) : EngineEvent;

/// <summary>Quantity of an open order was reduced (amend-down); fills against it keep their time priority.</summary>
public sealed record OrderUpdated(Guid OrderId, long NewQuantity) : EngineEvent;

public sealed record OrderCanceled(Guid OrderId, OrderCancelReason Reason) : EngineEvent;

public sealed record TradeExecuted(
    Guid TradeId,
    long Price,
    long Quantity,
    Guid MakerOrderId,
    Guid TakerOrderId,
    OrderSide AggressorSide, // side of the aggressor (taker) order
    Guid MakerUserId,
    Guid TakerUserId,
    long MakerArrivalSequence,
    long TakerArrivalSequence
) : EngineEvent;

public sealed record OrderExpired(Guid OrderId) : EngineEvent;

/// <summary>A parked stop-limit became active because the last trade price reached its trigger.</summary>
public sealed record StopTriggered(Guid OrderId, long TriggerPrice) : EngineEvent;
