using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OrderRejectReason = CoinBucket.Modules.Trading.Domain.Orders.OrderRejectReason;
using OrderSide = CoinBucket.Modules.Trading.Domain.Orders.OrderSide;
using OrderStatus = CoinBucket.Modules.Trading.Domain.Orders.OrderStatus;
using OrderType = CoinBucket.Modules.Trading.Domain.Orders.OrderType;
using SelfTradePreventionMode = CoinBucket.Modules.Trading.Domain.Orders.SelfTradePreventionMode;
using TimeInForce = CoinBucket.Modules.Trading.Domain.Orders.TimeInForce;

namespace CoinBucket.Modules.Trading.Application.Admin;

public sealed record UpdatePairCommand(
    Guid ActorUserId,
    string? IpAddress,
    string? UserAgent,
    string Symbol,
    string? TickSize,
    string? StepSize,
    string? MinNotional,
    string? BandPercent,
    string? Status
) : ICommand<AdminPairDto>;

internal sealed class UpdatePairValidator : AbstractValidator<UpdatePairCommand>
{
    public UpdatePairValidator()
    {
        RuleFor(c => c.TickSize).Must(v => v is null || (AmountText.TryParse(v, out var parsed) && parsed > 0m));
        RuleFor(c => c.StepSize).Must(v => v is null || (AmountText.TryParse(v, out var parsed) && parsed > 0m));
        RuleFor(c => c.MinNotional).Must(v => v is null || (AmountText.TryParse(v, out var parsed) && parsed >= 0m));
        RuleFor(c => c.BandPercent)
            .Must(v => v is null || (AmountText.TryParse(v, out var parsed) && parsed > 0m && parsed <= 100m));
        RuleFor(c => c.Status)
            .Must(s =>
                s is null
                || s.Equals("trading", StringComparison.OrdinalIgnoreCase)
                || s.Equals("halted", StringComparison.OrdinalIgnoreCase)
            )
            .WithMessage("Status must be 'trading' or 'halted'.");
    }
}

/// <summary>
/// Updates a pair's filters and status (TRD-001). Halting cancels every open order on the pair by submitting
/// engine cancel commands (funds release through the normal cancel path); resuming only flips the status.
/// Filter changes apply to new orders — the engine's own scaled config changes on restart. Audited (ADX-001).
/// </summary>
internal sealed class UpdatePairHandler(
    ITradingDbContext db,
    ICommandGateway gateway,
    IAuditLog audit,
    TimeProvider time
) : ICommandHandler<UpdatePairCommand, AdminPairDto>
{
    public async Task<Result<AdminPairDto>> Handle(UpdatePairCommand command, CancellationToken cancellationToken)
    {
        var symbol = command.Symbol.Trim().ToUpperInvariant();
        var pair = await db.Pairs.SingleOrDefaultAsync(p => p.Symbol == symbol, cancellationToken);
        if (pair is null)
        {
            return TradingErrors.PairNotFound(symbol);
        }

        var beforeStatus = pair.Status;
        if (
            command.TickSize is not null
            || command.StepSize is not null
            || command.MinNotional is not null
            || command.BandPercent is not null
        )
        {
            pair.UpdateFilters(
                command.TickSize is null ? pair.TickSize : AmountText.Parse(command.TickSize, "tickSize"),
                command.StepSize is null ? pair.StepSize : AmountText.Parse(command.StepSize, "stepSize"),
                command.MinNotional is null ? pair.MinNotional : AmountText.Parse(command.MinNotional, "minNotional"),
                command.BandPercent is null ? null : AmountText.Parse(command.BandPercent, "bandPercent"),
                time.GetUtcNow()
            );
        }

        var haltRequested = command.Status?.Equals("halted", StringComparison.OrdinalIgnoreCase) == true;
        var resumeRequested = command.Status?.Equals("trading", StringComparison.OrdinalIgnoreCase) == true;
        if (haltRequested && pair.Status == PairStatus.Trading)
        {
            pair.Halt(time.GetUtcNow());
        }
        else if (resumeRequested && pair.Status == PairStatus.Halted)
        {
            pair.Resume(time.GetUtcNow());
        }

        await db.SaveChangesAsync(cancellationToken);

        if (haltRequested && beforeStatus == PairStatus.Trading)
        {
            await CancelOpenOrdersAsync(symbol, cancellationToken);
        }

        await audit.AppendAsync(
            new AuditEntryInput(
                "Trading.PairUpdated",
                AuditActorType.Admin,
                command.ActorUserId,
                "TradingPair",
                SubjectId: null,
                command.IpAddress,
                command.UserAgent,
                BeforeJson: $"{{ \"symbol\": \"{symbol}\", \"status\": \"{(beforeStatus == PairStatus.Trading ? "trading" : "halted")}\" }}",
                AfterJson: $"{{ \"symbol\": \"{symbol}\", \"status\": \"{(pair.Status == PairStatus.Trading ? "trading" : "halted")}\" }}"
            ),
            cancellationToken
        );

        return Result.Success(CreatePairHandler.ToDto(pair));
    }

    private async Task CancelOpenOrdersAsync(string symbol, CancellationToken cancellationToken)
    {
        var open = await db
            .Orders.AsNoTracking()
            .Where(o => o.Pair == symbol)
            .Where(o =>
                o.Status == OrderStatus.New
                || o.Status == OrderStatus.PartiallyFilled
                || o.Status == OrderStatus.SuspendedPendingTrigger
            )
            .Select(o => o.OrderId)
            .ToListAsync(cancellationToken);

        foreach (var orderId in open)
        {
            _ = await gateway.SubmitCancelAsync(new CancelOrderCommandDto(symbol, orderId), cancellationToken);
        }
    }
}
