using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.Admin;

/// <summary>Pair admin view (TRD-001): everything the public DTO has, plus the band and timestamps.</summary>
public sealed record AdminPairDto(
    string Symbol,
    string BaseAsset,
    string QuoteAsset,
    string Status,
    string TickSize,
    string StepSize,
    string MinNotional,
    string BandPercent,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

public sealed record GetAdminPairsQuery : IQuery<IReadOnlyList<AdminPairDto>>;

internal sealed class GetAdminPairsHandler(ITradingDbContext db)
    : IQueryHandler<GetAdminPairsQuery, IReadOnlyList<AdminPairDto>>
{
    public async Task<Result<IReadOnlyList<AdminPairDto>>> Handle(
        GetAdminPairsQuery query,
        CancellationToken cancellationToken
    )
    {
        var pairs = await db.Pairs.AsNoTracking().OrderBy(p => p.Symbol).ToListAsync(cancellationToken);
        return Result.Success(
            (IReadOnlyList<AdminPairDto>)
                [
                    .. pairs.Select(p => new AdminPairDto(
                        p.Symbol,
                        p.BaseAsset,
                        p.QuoteAsset,
                        p.Status == PairStatus.Trading ? "trading" : "halted",
                        AmountText.Format(p.TickSize),
                        AmountText.Format(p.StepSize),
                        AmountText.Format(p.MinNotional),
                        AmountText.Format(p.BandPercent),
                        p.CreatedAt,
                        p.UpdatedAt
                    )),
                ]
        );
    }
}

public sealed record CreatePairCommand(
    Guid ActorUserId,
    string? IpAddress,
    string? UserAgent,
    string Symbol,
    string BaseAsset,
    string QuoteAsset,
    string TickSize,
    string StepSize,
    string MinNotional,
    string? BandPercent
) : ICommand<AdminPairDto>;

internal sealed class CreatePairValidator : AbstractValidator<CreatePairCommand>
{
    public CreatePairValidator()
    {
        RuleFor(c => c.TickSize).Must(v => AmountText.TryParse(v, out var parsed) && parsed > 0m);
        RuleFor(c => c.StepSize).Must(v => AmountText.TryParse(v, out var parsed) && parsed > 0m);
        RuleFor(c => c.MinNotional).Must(v => AmountText.TryParse(v, out var parsed) && parsed >= 0m);
        RuleFor(c => c.BandPercent)
            .Must(v => v is null || (AmountText.TryParse(v, out var parsed) && parsed > 0m && parsed <= 100m));
    }
}

/// <summary>
/// Creates a pair (TRD-001): persists the row and boots the pair's engine loop at runtime. New pairs start
/// in Trading status only when the engine accepted them; otherwise they land Halted (tradeable after restart).
/// Audited (ADX-001).
/// </summary>
internal sealed class CreatePairHandler(
    ITradingDbContext db,
    IPairEngineRegistrar registrar,
    IAuditLog audit,
    TimeProvider time
) : ICommandHandler<CreatePairCommand, AdminPairDto>
{
    public async Task<Result<AdminPairDto>> Handle(CreatePairCommand command, CancellationToken cancellationToken)
    {
        TradingPair pair;
        try
        {
            pair = TradingPair.Create(
                command.Symbol,
                command.BaseAsset,
                command.QuoteAsset,
                AmountText.Parse(command.TickSize, "tickSize"),
                AmountText.Parse(command.StepSize, "stepSize"),
                AmountText.Parse(command.MinNotional, "minNotional"),
                command.BandPercent is null ? null : AmountText.Parse(command.BandPercent, "bandPercent"),
                PairStatus.Trading,
                time.GetUtcNow()
            );
        }
        catch (ArgumentException ex)
        {
            return Error.Failure("Trading.InvalidPairConfig", ex.Message);
        }

        if (pair.BaseAsset == pair.QuoteAsset)
        {
            return Error.Failure("Trading.InvalidPairConfig", "Base and quote assets must differ.");
        }

        if (await db.Pairs.AsNoTracking().AnyAsync(p => p.Symbol == pair.Symbol, cancellationToken))
        {
            return TradingErrors.DuplicatePair(pair.Symbol);
        }

        // Boot the engine loop first: a pair that cannot start is created Halted, never half-registered.
        var started = await registrar.TryStartPairAsync(
            pair.Symbol,
            pair.TickSize,
            pair.StepSize,
            pair.MinNotional,
            cancellationToken
        );
        if (!started)
        {
            pair.Halt(time.GetUtcNow());
        }

        db.Pairs.Add(pair);
        await db.SaveChangesAsync(cancellationToken);

        await audit.AppendAsync(
            new AuditEntryInput(
                "Trading.PairCreated",
                AuditActorType.Admin,
                command.ActorUserId,
                "TradingPair",
                SubjectId: null,
                command.IpAddress,
                command.UserAgent,
                BeforeJson: null,
                AfterJson: $"{{ \"symbol\": \"{pair.Symbol}\", \"engineStarted\": \"{started}\" }}"
            ),
            cancellationToken
        );

        return Result.Success(ToDto(pair));
    }

    internal static AdminPairDto ToDto(TradingPair p) =>
        new(
            p.Symbol,
            p.BaseAsset,
            p.QuoteAsset,
            p.Status == PairStatus.Trading ? "trading" : "halted",
            AmountText.Format(p.TickSize),
            AmountText.Format(p.StepSize),
            AmountText.Format(p.MinNotional),
            AmountText.Format(p.BandPercent),
            p.CreatedAt,
            p.UpdatedAt
        );
}
