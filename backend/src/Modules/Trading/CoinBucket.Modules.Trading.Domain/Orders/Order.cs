namespace CoinBucket.Modules.Trading.Domain.Orders;

/// <summary>
/// An order inside the engine. All amounts are scaled integers per the pair config; the engine mutates
/// <see cref="FilledQuantity"/>, <see cref="Quantity"/> (amend-down only) and <see cref="Status"/> in place.
/// <see cref="ArrivalSequence"/> is the per-pair command sequence that placed the order — it fixes the
/// time priority (FIFO within a price level) and survives snapshots, so replay reproduces priority exactly.
/// </summary>
public sealed class Order
{
    internal Order(
        Guid orderId,
        Guid userId,
        string? clientOrderId,
        OrderSide side,
        OrderType type,
        TimeInForce timeInForce,
        SelfTradePreventionMode stpMode,
        long price,
        long stopPrice,
        long quantity,
        long filledQuantity,
        OrderStatus status,
        long arrivalSequence,
        DateTimeOffset createdAt
    )
    {
        OrderId = orderId;
        UserId = userId;
        ClientOrderId = clientOrderId;
        Side = side;
        Type = type;
        TimeInForce = timeInForce;
        StpMode = stpMode;
        Price = price;
        StopPrice = stopPrice;
        Quantity = quantity;
        FilledQuantity = filledQuantity;
        Status = status;
        ArrivalSequence = arrivalSequence;
        CreatedAt = createdAt;
    }

    public Guid OrderId { get; }

    public Guid UserId { get; }

    public string? ClientOrderId { get; }

    public OrderSide Side { get; }

    public OrderType Type { get; }

    public TimeInForce TimeInForce { get; }

    public SelfTradePreventionMode StpMode { get; }

    /// <summary>Scaled limit price; 0 for market orders.</summary>
    public long Price { get; }

    /// <summary>Scaled stop trigger price; 0 when the order is not a stop order.</summary>
    public long StopPrice { get; }

    /// <summary>Scaled original quantity.</summary>
    public long Quantity { get; internal set; }

    /// <summary>Scaled executed quantity.</summary>
    public long FilledQuantity { get; internal set; }

    public OrderStatus Status { get; internal set; }

    public long ArrivalSequence { get; }

    public DateTimeOffset CreatedAt { get; }

    public long Remaining => Quantity - FilledQuantity;

    public bool IsOpen =>
        Status is OrderStatus.New or OrderStatus.PartiallyFilled or OrderStatus.SuspendedPendingTrigger;

    public override string ToString() =>
        $"{OrderId:n} {Side} {Type}/{TimeInForce} qty={Quantity} filled={FilledQuantity} status={Status} seq={ArrivalSequence}";
}
