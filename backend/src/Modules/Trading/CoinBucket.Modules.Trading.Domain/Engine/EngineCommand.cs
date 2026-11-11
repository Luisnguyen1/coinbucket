using System.Text.Json.Serialization;
using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Domain.Engine;

/// <summary>
/// An input to the matching engine. Commands are pure data: every timestamp comes from the command itself
/// (stamped once at the module boundary), never from wall clock inside the engine, so applying the same
/// sequence of commands always produces the same state and the same events. Amounts are scaled integers per
/// the pair config. The polymorphic JSON contract is stable: it is what <c>trading.command_log</c> persists.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(PlaceOrderCommand), "place")]
[JsonDerivedType(typeof(CancelOrderCommand), "cancel")]
[JsonDerivedType(typeof(AmendQuantityCommand), "amend")]
[JsonDerivedType(typeof(ExpireOrderCommand), "expire")]
public abstract record EngineCommand(Guid CommandId, DateTimeOffset Timestamp);

public sealed record PlaceOrderCommand(
    Guid CommandId,
    DateTimeOffset Timestamp,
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
) : EngineCommand(CommandId, Timestamp);

public sealed record CancelOrderCommand(Guid CommandId, DateTimeOffset Timestamp, Guid OrderId)
    : EngineCommand(CommandId, Timestamp);

/// <summary>Reduces an open order's quantity (amend-down only). Time priority within the level is preserved.</summary>
public sealed record AmendQuantityCommand(Guid CommandId, DateTimeOffset Timestamp, Guid OrderId, long NewQuantity)
    : EngineCommand(CommandId, Timestamp);

/// <summary>Expires an open order (e.g. GTD support later). Emits OrderExpired instead of OrderCanceled.</summary>
public sealed record ExpireOrderCommand(Guid CommandId, DateTimeOffset Timestamp, Guid OrderId)
    : EngineCommand(CommandId, Timestamp);
