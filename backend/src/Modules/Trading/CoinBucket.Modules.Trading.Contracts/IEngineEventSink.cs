namespace CoinBucket.Modules.Trading.Contracts;

/// <summary>
/// Receives the engine's output events, in per-pair order, on a background pump (never inside the matcher
/// loop). The Trading module pushes; consumers pull the consequences: projections to Postgres, settlement
/// into the ledger (idempotent by trade id), SignalR fan-out to order books and user streams (MDX-001).
/// Implementations must be fast or buffer internally — a slow sink delays all pairs, since batches are
/// delivered sequentially to preserve ordering. Exceptions are caught and logged by the pump; they never
/// kill the engine.
/// </summary>
public interface IEngineEventSink
{
    ValueTask HandleAsync(EngineEventBatch batch, CancellationToken cancellationToken = default);
}

/// <summary>All events produced by applying one command, with the command's sequence and timestamp.</summary>
public sealed record EngineEventBatch(
    string Pair,
    long Sequence,
    DateTimeOffset CommandTimestamp,
    IReadOnlyList<EngineEventDto> Events
);

public abstract record EngineEventDto;

public sealed record OrderAcceptedDto(
    Guid OrderId,
    Guid UserId,
    string? ClientOrderId,
    OrderSide Side,
    OrderType Type,
    TimeInForce TimeInForce,
    SelfTradePreventionMode SelfTradePrevention,
    decimal? Price,
    decimal? StopPrice,
    decimal Quantity
) : EngineEventDto;

public sealed record OrderRejectedDto(Guid OrderId, OrderRejectReason Reason) : EngineEventDto;

public sealed record OrderUpdatedDto(Guid OrderId, decimal NewQuantity) : EngineEventDto;

public sealed record OrderCanceledDto(Guid OrderId, OrderCancelReason Reason) : EngineEventDto;

/// <summary>
/// One fill. <see cref="TradeId"/> is deterministic (derived from the command timestamp, pair and trade
/// counter) — settlement keys on it for exactly-once, and replay after a crash reproduces it bit-for-bit.
/// A single command may emit several trades; each carries its maker and taker ids and the aggressor side.
/// </summary>
public sealed record TradeExecutedDto(
    Guid TradeId,
    decimal Price,
    decimal Quantity,
    Guid MakerOrderId,
    Guid TakerOrderId,
    OrderSide AggressorSide,
    Guid MakerUserId,
    Guid TakerUserId
) : EngineEventDto;

public sealed record OrderExpiredDto(Guid OrderId) : EngineEventDto;

/// <summary>A parked stop-limit became active because the last trade price reached its trigger.</summary>
public sealed record StopTriggeredDto(Guid OrderId, decimal TriggerPrice) : EngineEventDto;
