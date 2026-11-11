using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Projections;
using Microsoft.EntityFrameworkCore;
using OrderRejectReason = CoinBucket.Modules.Trading.Domain.Orders.OrderRejectReason;
using OrderSide = CoinBucket.Modules.Trading.Domain.Orders.OrderSide;
using OrderStatus = CoinBucket.Modules.Trading.Domain.Orders.OrderStatus;
using OrderType = CoinBucket.Modules.Trading.Domain.Orders.OrderType;
using SelfTradePreventionMode = CoinBucket.Modules.Trading.Domain.Orders.SelfTradePreventionMode;
using TimeInForce = CoinBucket.Modules.Trading.Domain.Orders.TimeInForce;

namespace CoinBucket.Modules.Trading.Application.Orders;

/// <summary>Cancels one open order by id (TRD-006): owner-checked, engine-submitted, locks released by the projection.</summary>
public sealed record CancelOrderCommand(Guid UserId, Guid OrderId) : ICommand<OrderActionDto>;

/// <summary>Acknowledgment for cancel/amend submissions (asynchronous engine outcomes arrive via the hub).</summary>
public sealed record OrderActionDto(Guid OrderId, string? ClientOrderId, string Pair, string Status);

internal sealed class CancelOrderHandler(ITradingDbContext db, ICommandGateway gateway)
    : ICommandHandler<CancelOrderCommand, OrderActionDto>
{
    public async Task<Result<OrderActionDto>> Handle(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        var order = await db
            .Orders.AsNoTracking()
            .SingleOrDefaultAsync(o => o.OrderId == command.OrderId, cancellationToken);
        if (order is null)
        {
            return TradingErrors.OrderNotFound(command.OrderId);
        }

        if (order.UserId != command.UserId)
        {
            return Error.Forbidden("Trading.NotOrderOwner", "Only the owner of the order may modify it.");
        }

        if (!order.IsOpen)
        {
            return TradingErrors.OrderNotOpen(command.OrderId);
        }

        var submit = await gateway.SubmitCancelAsync(
            new CancelOrderCommandDto(order.Pair, order.OrderId),
            cancellationToken
        );
        if (submit.IsFailure)
        {
            return submit.Error;
        }

        return Result.Success(
            new OrderActionDto(order.OrderId, order.ClientOrderId, order.Pair, TradingEnumNames.Write(order.Status))
        );
    }
}

/// <summary>Cancels every open order of the user, optionally narrowed to a pair and/or side (TRD-006).</summary>
public sealed record CancelAllOrdersCommand(Guid UserId, string? Pair, string? Side) : ICommand<CancelAllResultDto>;

public sealed record CancelAllResultDto(int Requested, IReadOnlyList<Guid> OrderIds);

internal sealed class CancelAllOrdersHandler(ITradingDbContext db, ICommandGateway gateway)
    : ICommandHandler<CancelAllOrdersCommand, CancelAllResultDto>
{
    private const int MaxPerCall = 200;

    public async Task<Result<CancelAllResultDto>> Handle(
        CancelAllOrdersCommand command,
        CancellationToken cancellationToken
    )
    {
        var pair = command.Pair?.Trim().ToUpperInvariant() is { Length: > 0 } symbol ? symbol : null;
        var side = TradingEnumNames.ReadSide(command.Side);

        var open = await db
            .Orders.AsNoTracking()
            .Where(o => o.UserId == command.UserId && (pair == null || o.Pair == pair))
            .Where(o =>
                o.Status == Domain.Orders.OrderStatus.New
                || o.Status == Domain.Orders.OrderStatus.PartiallyFilled
                || o.Status == Domain.Orders.OrderStatus.SuspendedPendingTrigger
            )
            .Where(o => side == null || o.Side == side)
            .OrderBy(o => o.CreatedAt)
            .Take(MaxPerCall)
            .ToListAsync(cancellationToken);

        var submitted = new List<Guid>();
        foreach (var order in open)
        {
            var submit = await gateway.SubmitCancelAsync(
                new CancelOrderCommandDto(order.Pair, order.OrderId),
                cancellationToken
            );
            if (submit.IsSuccess)
            {
                submitted.Add(order.OrderId);
            }
        }

        return Result.Success(new CancelAllResultDto(submitted.Count, submitted));
    }
}
