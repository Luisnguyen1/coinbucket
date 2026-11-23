using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Domain.Projections;

/// <summary>
/// The query-side projection of one engine fill (TRD-005): persisted idempotently by trade id (which the
/// engine derives deterministically — replay reproduces it bit-for-bit), then settled into the ledger with
/// idempotency key <c>trade:{tradeId}</c>. <see cref="SettledAt"/> null means settlement is pending or
/// failed; the settlement retry worker sweeps those.
/// </summary>
public sealed class TradeExecutionRecord
{
    public const int PairMaxLength = 20;

    // Required by EF Core.
    private TradeExecutionRecord() { }

    public Guid TradeId { get; private set; }

    public string Pair { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    public decimal Quantity { get; private set; }

    public Guid MakerOrderId { get; private set; }

    public Guid TakerOrderId { get; private set; }

    public Guid MakerUserId { get; private set; }

    public Guid TakerUserId { get; private set; }

    /// <summary>Side of the aggressing (taker) order; the maker is the other side.</summary>
    public OrderSide AggressorSide { get; private set; }

    public decimal MakerFee { get; private set; }

    public string MakerFeeAsset { get; private set; } = string.Empty;

    public decimal TakerFee { get; private set; }

    public string TakerFeeAsset { get; private set; } = string.Empty;

    /// <summary>Timestamp of the command that produced the fill (engine-deterministic).</summary>
    public DateTimeOffset ExecutedAt { get; private set; }

    public DateTimeOffset? SettledAt { get; private set; }

    public static TradeExecutionRecord Create(
        Guid tradeId,
        string pair,
        decimal price,
        decimal quantity,
        Guid makerOrderId,
        Guid takerOrderId,
        Guid makerUserId,
        Guid takerUserId,
        OrderSide aggressorSide,
        DateTimeOffset executedAt
    ) =>
        new()
        {
            TradeId = tradeId,
            Pair = pair,
            Price = price,
            Quantity = quantity,
            MakerOrderId = makerOrderId,
            TakerOrderId = takerOrderId,
            MakerUserId = makerUserId,
            TakerUserId = takerUserId,
            AggressorSide = aggressorSide,
            ExecutedAt = executedAt,
        };

    public void Settle(
        decimal makerFee,
        string makerFeeAsset,
        decimal takerFee,
        string takerFeeAsset,
        DateTimeOffset at
    )
    {
        MakerFee = makerFee;
        MakerFeeAsset = makerFeeAsset;
        TakerFee = takerFee;
        TakerFeeAsset = takerFeeAsset;
        SettledAt = at;
    }
}
