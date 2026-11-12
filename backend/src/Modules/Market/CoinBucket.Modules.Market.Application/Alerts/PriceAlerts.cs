using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain;
using CoinBucket.Modules.Market.Domain.Alerts;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Alerts;

/// <summary>One price alert as served by GET/POST /api/market/alerts (GRW-001).</summary>
public sealed record PriceAlertDto(
    Guid Id,
    string Slug,
    string Symbol,
    string Kind,
    decimal Value,
    decimal? Percent,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? TriggeredAt,
    decimal? TriggerPrice
);

public sealed record GetPriceAlertsQuery(Guid UserId, string? Status) : IQuery<IReadOnlyList<PriceAlertDto>>;

internal sealed class GetPriceAlertsHandler(IMarketDbContext db)
    : IQueryHandler<GetPriceAlertsQuery, IReadOnlyList<PriceAlertDto>>
{
    public async Task<Result<IReadOnlyList<PriceAlertDto>>> Handle(
        GetPriceAlertsQuery query,
        CancellationToken cancellationToken
    )
    {
        var alerts = db
            .PriceAlerts.AsNoTracking()
            .Where(a => a.UserId == query.UserId)
            .Join(db.Coins, a => a.CoinId, c => c.Id, (a, c) => new { Alert = a, Coin = c });

        if (PriceAlertStatusNames.Read(query.Status) is { } status)
        {
            alerts = alerts.Where(row => row.Alert.Status == status);
        }

        // Alerts are bounded per user, so wire-name mapping happens in memory after the fetch.
        var rows = await alerts.OrderByDescending(row => row.Alert.CreatedAt).ToListAsync(cancellationToken);

        return rows.Select(row => new PriceAlertDto(
                row.Alert.Id,
                row.Coin.Slug,
                row.Coin.Symbol,
                PriceAlertKindNames.Write(row.Alert.Kind),
                row.Alert.ThresholdValue,
                row.Alert.ThresholdPct,
                PriceAlertStatusNames.Write(row.Alert.Status),
                row.Alert.CreatedAt,
                row.Alert.TriggeredAt,
                row.Alert.TriggerPrice
            ))
            .ToList();
    }
}

public sealed record CreatePriceAlertCommand(Guid UserId, string Slug, string Kind, decimal? Value, decimal? Percent)
    : ICommand<PriceAlertDto>;

internal sealed class CreatePriceAlertValidator : AbstractValidator<CreatePriceAlertCommand>
{
    public CreatePriceAlertValidator()
    {
        RuleFor(c => c.Slug).NotEmpty().MaximumLength(128);
        RuleFor(c => c.Kind)
            .Must(k => PriceAlertKindNames.Read(k) is not null)
            .WithMessage("Kind must be 'above', 'below', 'percentUp' or 'percentDown'.");
        RuleFor(c => c.Value).GreaterThan(0m).When(c => c.Value is not null);
        RuleFor(c => c.Percent).GreaterThan(0m).When(c => c.Percent is not null);
        RuleFor(c => c)
            .Must(c =>
                PriceAlertKindNames.Read(c.Kind) switch
                {
                    PriceAlertKind.Above or PriceAlertKind.Below => c.Value is not null && c.Percent is null,
                    PriceAlertKind.PercentUp or PriceAlertKind.PercentDown => c.Percent is not null && c.Value is null,
                    _ => false,
                }
            )
            .WithMessage(
                "Kind 'above'/'below' needs a positive value; 'percentUp'/'percentDown' needs a positive percent."
            )
            .WithName("Kind");
    }
}

internal sealed class CreatePriceAlertHandler(IMarketDbContext db, TimeProvider timeProvider)
    : ICommandHandler<CreatePriceAlertCommand, PriceAlertDto>
{
    public async Task<Result<PriceAlertDto>> Handle(
        CreatePriceAlertCommand command,
        CancellationToken cancellationToken
    )
    {
        var kind =
            PriceAlertKindNames.Read(command.Kind)
            ?? throw new ArgumentException("Invalid kind; the validator should have caught this.");

        var coin = await db
            .Coins.AsNoTracking()
            .Where(c => c.Slug == command.Slug.Trim().ToLowerInvariant())
            .Select(c => new
            {
                c.Id,
                c.Slug,
                c.Symbol,
                c.PriceUsd,
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (coin is null)
        {
            return MarketErrors.CoinNotFound(command.Slug);
        }

        var activeCount = await db
            .PriceAlerts.AsNoTracking()
            .CountAsync(a => a.UserId == command.UserId && a.Status == PriceAlertStatus.Active, cancellationToken);
        if (activeCount >= PriceAlert.MaxActivePerUser)
        {
            return MarketErrors.AlertLimitReached;
        }

        // For percent alerts the threshold column stores the reference price at creation.
        var reference = kind is PriceAlertKind.Above or PriceAlertKind.Below ? command.Value!.Value : coin.PriceUsd;
        var alert = PriceAlert.Create(
            command.UserId,
            coin.Id,
            kind,
            reference,
            kind is PriceAlertKind.PercentUp or PriceAlertKind.PercentDown ? command.Percent : null,
            timeProvider.GetUtcNow()
        );

        db.PriceAlerts.Add(alert);
        await db.SaveChangesAsync(cancellationToken);

        return new PriceAlertDto(
            alert.Id,
            coin.Slug,
            coin.Symbol,
            PriceAlertKindNames.Write(alert.Kind),
            alert.ThresholdValue,
            alert.ThresholdPct,
            PriceAlertStatusNames.Write(alert.Status),
            alert.CreatedAt,
            alert.TriggeredAt,
            alert.TriggerPrice
        );
    }
}

public sealed record DeletePriceAlertCommand(Guid UserId, Guid AlertId) : ICommand;

/// <summary>Idempotent: deleting a missing alert (or one already terminal) still succeeds.</summary>
internal sealed class DeletePriceAlertHandler(IMarketDbContext db, TimeProvider timeProvider)
    : ICommandHandler<DeletePriceAlertCommand>
{
    public async Task<Result> Handle(DeletePriceAlertCommand command, CancellationToken cancellationToken)
    {
        var alert = await db.PriceAlerts.SingleOrDefaultAsync(
            a => a.Id == command.AlertId && a.UserId == command.UserId,
            cancellationToken
        );
        if (alert is null)
        {
            return MarketErrors.AlertNotFound(command.AlertId);
        }

        alert.Cancel(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

internal static class PriceAlertStatusNames
{
    public static string Write(PriceAlertStatus status) =>
        status switch
        {
            PriceAlertStatus.Active => "active",
            PriceAlertStatus.Triggered => "triggered",
            PriceAlertStatus.Canceled => "canceled",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

    public static PriceAlertStatus? Read(string? text) =>
        text?.Trim().ToLowerInvariant() switch
        {
            null or "" => null,
            "active" => PriceAlertStatus.Active,
            "triggered" => PriceAlertStatus.Triggered,
            "canceled" => PriceAlertStatus.Canceled,
            _ => null,
        };
}
