using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;
using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// Contracts implementation of the command gateway: validates that the decimal amounts are exactly
/// representable with the pair's filters, converts them to scaled engine units, stamps command/order ids
/// (v7) and the timestamp, and submits to the host. The ack means durable; engine outcomes arrive on the
/// <see cref="IEngineEventSink"/>.
/// </summary>
public sealed class CommandGateway(TradingEngineHost host, TimeProvider time) : ICommandGateway
{
    public Task<Result<EngineCommandAck>> SubmitPlaceAsync(
        PlaceOrderCommandDto command,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!host.TryGetPairConfig(command.Pair, out var config))
        {
            return Task.FromResult(Result.Failure<EngineCommandAck>(TradingErrors.PairNotRegistered(command.Pair)));
        }

        long? price = null;
        long? stopPrice = null;
        if (command.Price is { } rawPrice)
        {
            if (!ScaledAmount.TryToScaled(rawPrice, config.PriceScale, out var scaled))
            {
                return Task.FromResult(
                    Result.Failure<EngineCommandAck>(TradingErrors.InvalidAmountScaling("price", command.Pair))
                );
            }

            price = scaled;
        }

        if (command.StopPrice is { } rawStop)
        {
            if (!ScaledAmount.TryToScaled(rawStop, config.PriceScale, out var scaled))
            {
                return Task.FromResult(
                    Result.Failure<EngineCommandAck>(TradingErrors.InvalidAmountScaling("stopPrice", command.Pair))
                );
            }

            stopPrice = scaled;
        }

        if (!ScaledAmount.TryToScaled(command.Quantity, config.QuantityScale, out var quantity))
        {
            return Task.FromResult(
                Result.Failure<EngineCommandAck>(TradingErrors.InvalidAmountScaling("quantity", command.Pair))
            );
        }

        var domain = new PlaceOrderCommand(
            command.CommandId ?? Guid.CreateVersion7(),
            time.GetUtcNow(),
            command.OrderId ?? Guid.CreateVersion7(),
            command.UserId,
            command.ClientOrderId,
            (Domain.Orders.OrderSide)command.Side,
            (Domain.Orders.OrderType)command.Type,
            (Domain.Orders.TimeInForce)command.TimeInForce,
            (Domain.Orders.SelfTradePreventionMode)command.SelfTradePrevention,
            price,
            stopPrice,
            quantity
        );
        return host.SubmitAsync(command.Pair, domain);
    }

    public Task<Result<EngineCommandAck>> SubmitCancelAsync(
        CancelOrderCommandDto command,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!host.TryGetPairConfig(command.Pair, out _))
        {
            return Task.FromResult(Result.Failure<EngineCommandAck>(TradingErrors.PairNotRegistered(command.Pair)));
        }

        return host.SubmitAsync(
            command.Pair,
            new CancelOrderCommand(command.CommandId ?? Guid.CreateVersion7(), time.GetUtcNow(), command.OrderId)
        );
    }

    public Task<Result<EngineCommandAck>> SubmitAmendAsync(
        AmendQuantityCommandDto command,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!host.TryGetPairConfig(command.Pair, out var config))
        {
            return Task.FromResult(Result.Failure<EngineCommandAck>(TradingErrors.PairNotRegistered(command.Pair)));
        }

        if (!ScaledAmount.TryToScaled(command.NewQuantity, config.QuantityScale, out var newQuantity))
        {
            return Task.FromResult(
                Result.Failure<EngineCommandAck>(TradingErrors.InvalidAmountScaling("newQuantity", command.Pair))
            );
        }

        return host.SubmitAsync(
            command.Pair,
            new AmendQuantityCommand(
                command.CommandId ?? Guid.CreateVersion7(),
                time.GetUtcNow(),
                command.OrderId,
                newQuantity
            )
        );
    }
}
