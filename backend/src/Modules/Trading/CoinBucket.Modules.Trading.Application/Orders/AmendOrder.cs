using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrderRejectReason = CoinBucket.Modules.Trading.Domain.Orders.OrderRejectReason;
using OrderSide = CoinBucket.Modules.Trading.Domain.Orders.OrderSide;
using OrderStatus = CoinBucket.Modules.Trading.Domain.Orders.OrderStatus;
using OrderType = CoinBucket.Modules.Trading.Domain.Orders.OrderType;
using SelfTradePreventionMode = CoinBucket.Modules.Trading.Domain.Orders.SelfTradePreventionMode;
using TimeInForce = CoinBucket.Modules.Trading.Domain.Orders.TimeInForce;

namespace CoinBucket.Modules.Trading.Application.Orders;

/// <summary>Amends an open order's quantity down (TRD-006); the projection releases the freed lock.</summary>
public sealed record AmendOrderCommand(Guid UserId, Guid OrderId, string Quantity) : ICommand<OrderActionDto>;

internal sealed class AmendOrderValidator : AbstractValidator<AmendOrderCommand>
{
    public AmendOrderValidator()
    {
        RuleFor(c => c.Quantity)
            .Must(q => AmountText.TryParse(q, out var v) && v > 0m)
            .WithMessage("Quantity must be a positive decimal string.");
    }
}

internal sealed class AmendOrderHandler(ITradingDbContext db, ICommandGateway gateway)
    : ICommandHandler<AmendOrderCommand, OrderActionDto>
{
    public async Task<Result<OrderActionDto>> Handle(AmendOrderCommand command, CancellationToken cancellationToken)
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

        if (order.Type == OrderType.Market)
        {
            return TradingErrors.OrderNotAmendable(command.OrderId);
        }

        var newQuantity = AmountText.Parse(command.Quantity, "quantity");
        if (newQuantity >= order.Quantity || newQuantity < order.FilledQuantity)
        {
            return TradingErrors.InvalidAmendQuantity(newQuantity, order.FilledQuantity);
        }

        var submit = await gateway.SubmitAmendAsync(
            new AmendQuantityCommandDto(order.Pair, order.OrderId, newQuantity),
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
