using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Domain.Projections;

/// <summary>
/// The query-side projection of one order (TRD-002/005): created at placement with the funds-lock facts,
/// then advanced idempotently from engine events by the projection service. Filled quantities and notionals
/// are cumulative so history can show average fill price without re-reading trades.
/// </summary>
public sealed class OrderRecord
{
    public const int ClientOrderIdMaxLength = 36;

    public const int PairMaxLength = 20;

    // Required by EF Core.
    private OrderRecord() { }

    public Guid OrderId { get; private set; }

    public Guid UserId { get; private set; }

    public string Pair { get; private set; } = string.Empty;

    /// <summary>Caller-supplied idempotency id; unique per user (TRD-002).</summary>
    public string? ClientOrderId { get; private set; }

    public OrderSide Side { get; private set; }

    public OrderType Type { get; private set; }

    public TimeInForce TimeInForce { get; private set; }

    public SelfTradePreventionMode StpMode { get; private set; }

    public decimal? Price { get; private set; }

    public decimal? StopPrice { get; private set; }

    /// <summary>Current (post-amend) quantity.</summary>
    public decimal Quantity { get; private set; }

    public decimal FilledQuantity { get; private set; }

    /// <summary>Cumulative quote value of fills (Σ qtyᵢ·priceᵢ); average fill price = this / FilledQuantity.</summary>
    public decimal FilledNotional { get; private set; }

    /// <summary>Amount of quote asset locked at placement minus what settlement consumed; remainder released at terminal.</summary>
    public decimal LockedQuote { get; private set; }

    /// <summary>Amount of base asset locked at placement minus what settlement consumed; remainder released at terminal.</summary>
    public decimal LockedBase { get; private set; }

    public OrderStatus Status { get; private set; }

    public OrderRejectReason? RejectReason { get; private set; }

    public OrderCancelReason? CancelReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? TriggeredAt { get; private set; }

    public static OrderRecord Create(
        Guid orderId,
        Guid userId,
        string pair,
        string? clientOrderId,
        OrderSide side,
        OrderType type,
        TimeInForce timeInForce,
        SelfTradePreventionMode stpMode,
        decimal? price,
        decimal? stopPrice,
        decimal quantity,
        decimal lockedQuote,
        decimal lockedBase,
        DateTimeOffset createdAt
    ) =>
        new()
        {
            OrderId = orderId,
            UserId = userId,
            Pair = pair,
            ClientOrderId = clientOrderId,
            Side = side,
            Type = type,
            TimeInForce = timeInForce,
            StpMode = stpMode,
            Price = price,
            StopPrice = stopPrice,
            Quantity = quantity,
            FilledQuantity = 0m,
            FilledNotional = 0m,
            LockedQuote = lockedQuote,
            LockedBase = lockedBase,
            Status = OrderStatus.New,
            CreatedAt = createdAt,
            UpdatedAt = createdAt,
        };

    public bool IsOpen =>
        Status is OrderStatus.New or OrderStatus.PartiallyFilled or OrderStatus.SuspendedPendingTrigger;

    public bool IsTerminal => !IsOpen;

    /// <summary>Applies a fill and consumes the corresponding lock. Returns false when the trade was already applied.</summary>
    public bool ApplyFill(decimal quantity, decimal notional)
    {
        if (quantity <= 0m || FilledQuantity + quantity > Quantity)
        {
            return false;
        }

        FilledQuantity += quantity;
        FilledNotional += notional;
        ConsumeLock(notional, quantity);
        Status = FilledQuantity == Quantity ? OrderStatus.Filled : OrderStatus.PartiallyFilled;
        return true;
    }

    /// <summary>Amend-down: reduces quantity; the caller releases the freed lock separately.</summary>
    public void AmendQuantity(decimal newQuantity)
    {
        Quantity = newQuantity;
        Status =
            FilledQuantity == newQuantity ? OrderStatus.Filled
            : FilledQuantity == 0m ? OrderStatus.New
            : OrderStatus.PartiallyFilled;
    }

    public void Cancel(OrderCancelReason reason, DateTimeOffset at)
    {
        Status = OrderStatus.Canceled;
        CancelReason = reason;
        UpdatedAt = at;
    }

    public void Reject(OrderRejectReason reason, DateTimeOffset at)
    {
        Status = OrderStatus.Rejected;
        RejectReason = reason;
        UpdatedAt = at;
    }

    public void Expire(DateTimeOffset at)
    {
        Status = OrderStatus.Expired;
        UpdatedAt = at;
    }

    public void MarkTriggered(DateTimeOffset at)
    {
        TriggeredAt = at;
        UpdatedAt = at;
    }

    public void Touch(DateTimeOffset at) => UpdatedAt = at;

    /// <summary>Amend-down release: shrinks the tracked lock by the freed amount (buy: quote, sell: base).</summary>
    public void ReduceLock(decimal quote, decimal @base)
    {
        LockedQuote = Math.Max(0m, LockedQuote - quote);
        LockedBase = Math.Max(0m, LockedBase - @base);
    }

    /// <summary>Marks the whole lock as released (terminal sweep bookkeeping).</summary>
    public void MarkLocksReleased()
    {
        LockedQuote = 0m;
        LockedBase = 0m;
    }

    private void ConsumeLock(decimal quoteCost, decimal baseQty)
    {
        // Market buys lock an estimate above the eventual cost; never let consumption go negative —
        // the surplus is released in full at the order's terminal event.
        LockedQuote = Math.Max(0m, LockedQuote - quoteCost);
        LockedBase = Math.Max(0m, LockedBase - baseQty);
    }
}
