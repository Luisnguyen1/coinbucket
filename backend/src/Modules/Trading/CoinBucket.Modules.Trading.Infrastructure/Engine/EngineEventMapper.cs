using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// Maps engine events to the public contract DTOs at the boundary, converting scaled integers back to
/// decimals with the pair's scales (the only place the conversion is allowed to happen — see ADR-0006).
/// Contract and domain enums share names and values, so the mapping is a lossless cast.
/// </summary>
public static class EngineEventMapper
{
    public static EngineEventBatch ToBatch(
        PairConfig config,
        long sequence,
        DateTimeOffset commandTimestamp,
        IReadOnlyList<EngineEvent> events
    ) => new(config.Symbol, sequence, commandTimestamp, [.. events.Select(e => ToDto(config, e))]);

    private static EngineEventDto ToDto(PairConfig config, EngineEvent engineEvent) =>
        engineEvent switch
        {
            OrderAccepted accepted => new OrderAcceptedDto(
                accepted.OrderId,
                accepted.UserId,
                accepted.ClientOrderId,
                (Contracts.OrderSide)accepted.Side,
                (Contracts.OrderType)accepted.Type,
                (Contracts.TimeInForce)accepted.TimeInForce,
                (Contracts.SelfTradePreventionMode)accepted.StpMode,
                accepted.Price is { } price ? config.PriceToDecimal(price) : null,
                accepted.StopPrice is { } stop ? config.PriceToDecimal(stop) : null,
                config.QuantityToDecimal(accepted.Quantity)
            ),
            OrderRejected rejected => new OrderRejectedDto(
                rejected.OrderId,
                (Contracts.OrderRejectReason)rejected.Reason
            ),
            OrderUpdated updated => new OrderUpdatedDto(updated.OrderId, config.QuantityToDecimal(updated.NewQuantity)),
            OrderCanceled canceled => new OrderCanceledDto(
                canceled.OrderId,
                (Contracts.OrderCancelReason)canceled.Reason
            ),
            TradeExecuted trade => new TradeExecutedDto(
                trade.TradeId,
                config.PriceToDecimal(trade.Price),
                config.QuantityToDecimal(trade.Quantity),
                trade.MakerOrderId,
                trade.TakerOrderId,
                (Contracts.OrderSide)trade.AggressorSide,
                trade.MakerUserId,
                trade.TakerUserId
            ),
            OrderExpired expired => new OrderExpiredDto(expired.OrderId),
            StopTriggered triggered => new StopTriggeredDto(
                triggered.OrderId,
                config.PriceToDecimal(triggered.TriggerPrice)
            ),
            _ => throw new InvalidOperationException($"Unknown engine event type '{engineEvent.GetType().Name}'."),
        };
}
