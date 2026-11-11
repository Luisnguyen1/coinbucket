using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Trading.Contracts;

/// <summary>
/// Submits trading commands to the matching engine host (TRD-003-BE4). The returned task completes only
/// after the command is DURABLY appended to the per-pair command log and applied in order — an acknowledged
/// command survives kill -9 and is replayed on restart. Engine-level outcomes (accepts, rejections, fills)
/// are asynchronous and arrive via <see cref="IEngineEventSink"/>; the ack itself only fails for host-level
/// problems (unknown pair, amount not representable with the pair filters, halted pair, shutdown).
/// </summary>
public interface ICommandGateway
{
    /// <summary>Places a limit, market or stop-limit order. <paramref name="command.CommandId"/> is the idempotency key of the log entry.</summary>
    Task<Result<EngineCommandAck>> SubmitPlaceAsync(
        PlaceOrderCommandDto command,
        CancellationToken cancellationToken = default
    );

    /// <summary>Cancels an open order by engine order id (resting or parked stop).</summary>
    Task<Result<EngineCommandAck>> SubmitCancelAsync(
        CancelOrderCommandDto command,
        CancellationToken cancellationToken = default
    );

    /// <summary>Reduces an open order's quantity (amend-down only; time priority is kept).</summary>
    Task<Result<EngineCommandAck>> SubmitAmendAsync(
        AmendQuantityCommandDto command,
        CancellationToken cancellationToken = default
    );
}

/// <summary>Acknowledgment that a command is durable in the log and applied: its pair and per-pair sequence.</summary>
public sealed record EngineCommandAck(string Pair, long Sequence);

/// <summary>
/// Place-order command at the module boundary. Amounts are decimal and must be exact multiples of the
/// pair's tick/step filters; <see cref="Price"/> is required for Limit/StopLimit, <see cref="StopPrice"/>
/// for StopLimit. Timestamps and command/order ids are stamped by the gateway when not supplied.
/// </summary>
public sealed record PlaceOrderCommandDto(
    string Pair,
    Guid UserId,
    OrderSide Side,
    OrderType Type,
    TimeInForce TimeInForce,
    decimal Quantity,
    decimal? Price = null,
    decimal? StopPrice = null,
    SelfTradePreventionMode SelfTradePrevention = SelfTradePreventionMode.CancelNewest,
    Guid? OrderId = null,
    string? ClientOrderId = null,
    Guid? CommandId = null
);

public sealed record CancelOrderCommandDto(string Pair, Guid OrderId, Guid? CommandId = null);

public sealed record AmendQuantityCommandDto(string Pair, Guid OrderId, decimal NewQuantity, Guid? CommandId = null);
