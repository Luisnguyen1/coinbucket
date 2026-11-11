using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Domain.Engine;

/// <summary>
/// Full serializable state of one pair's engine at a sequence boundary. Snapshots are checkpoints, not
/// events: they capture every field the matcher needs (including arrival sequences for time priority and the
/// trade counter for deterministic trade ids), so replaying commands with sequence &gt;
/// <see cref="Sequence"/> onto a restored engine reproduces the live engine bit-for-bit.
/// </summary>
public sealed record EngineSnapshotState(
    long Sequence,
    long TradeSequence,
    long? LastTradePrice,
    IReadOnlyList<OrderSnapshot> Orders
);

public sealed record OrderSnapshot(
    Guid OrderId,
    Guid UserId,
    string? ClientOrderId,
    OrderSide Side,
    OrderType Type,
    TimeInForce TimeInForce,
    SelfTradePreventionMode StpMode,
    OrderStatus Status,
    long Price,
    long StopPrice,
    long Quantity,
    long FilledQuantity,
    long ArrivalSequence,
    DateTimeOffset CreatedAt
);

public static class OrderSnapshotExtensions
{
    public static Order ToOrder(this OrderSnapshot snapshot) =>
        new(
            snapshot.OrderId,
            snapshot.UserId,
            snapshot.ClientOrderId,
            snapshot.Side,
            snapshot.Type,
            snapshot.TimeInForce,
            snapshot.StpMode,
            snapshot.Price,
            snapshot.StopPrice,
            snapshot.Quantity,
            snapshot.FilledQuantity,
            snapshot.Status,
            snapshot.ArrivalSequence,
            snapshot.CreatedAt
        );

    public static OrderSnapshot ToSnapshot(this Order order) =>
        new(
            order.OrderId,
            order.UserId,
            order.ClientOrderId,
            order.Side,
            order.Type,
            order.TimeInForce,
            order.StpMode,
            order.Status,
            order.Price,
            order.StopPrice,
            order.Quantity,
            order.FilledQuantity,
            order.ArrivalSequence,
            order.CreatedAt
        );
}
