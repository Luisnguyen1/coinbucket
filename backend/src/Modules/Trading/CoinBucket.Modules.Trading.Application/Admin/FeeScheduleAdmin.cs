using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain.Fees;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.Admin;

public sealed record FeeTierDto(int Tier, string VolumeThresholdUsd, int MakerBps, int TakerBps);

public sealed record GetFeeScheduleQuery : IQuery<IReadOnlyList<FeeTierDto>>;

internal sealed class GetFeeScheduleHandler(ITradingDbContext db)
    : IQueryHandler<GetFeeScheduleQuery, IReadOnlyList<FeeTierDto>>
{
    public async Task<Result<IReadOnlyList<FeeTierDto>>> Handle(
        GetFeeScheduleQuery query,
        CancellationToken cancellationToken
    )
    {
        var tiers = await db.FeeTiers.AsNoTracking().OrderBy(t => t.Tier).ToListAsync(cancellationToken);
        return Result.Success(
            (IReadOnlyList<FeeTierDto>)
                [
                    .. tiers.Select(t => new FeeTierDto(
                        t.Tier,
                        AmountText.Format(t.VolumeThresholdUsd),
                        t.MakerBps,
                        t.TakerBps
                    )),
                ]
        );
    }
}

public sealed record UpdateFeeTierItem(int Tier, int MakerBps, int TakerBps);

public sealed record UpdateFeeScheduleCommand(
    Guid ActorUserId,
    string? IpAddress,
    string? UserAgent,
    IReadOnlyList<UpdateFeeTierItem> Tiers
) : ICommand<IReadOnlyList<FeeTierDto>>;

internal sealed class UpdateFeeScheduleValidator : AbstractValidator<UpdateFeeScheduleCommand>
{
    public UpdateFeeScheduleValidator()
    {
        RuleFor(c => c.Tiers).NotEmpty();
        RuleForEach(c => c.Tiers)
            .Must(t =>
                t
                    is {
                        Tier: >= 0 and <= FeeTier.MaxTier,
                        MakerBps: >= 0 and <= FeeTier.MaxBps,
                        TakerBps: >= 0 and <= FeeTier.MaxBps
                    }
            )
            .WithMessage($"Tiers must be 0..{FeeTier.MaxTier} and rates 0..{FeeTier.MaxBps} bps.");
    }
}

/// <summary>Updates maker/taker rates of existing tiers (TRD-008). Thresholds are fixed by the seeded ladder.</summary>
internal sealed class UpdateFeeScheduleHandler(ITradingDbContext db, IAuditLog audit)
    : ICommandHandler<UpdateFeeScheduleCommand, IReadOnlyList<FeeTierDto>>
{
    public async Task<Result<IReadOnlyList<FeeTierDto>>> Handle(
        UpdateFeeScheduleCommand command,
        CancellationToken cancellationToken
    )
    {
        var rows = await db.FeeTiers.Where(_ => true).ToDictionaryAsync(t => t.Tier, cancellationToken);

        foreach (var item in command.Tiers)
        {
            if (rows.TryGetValue(item.Tier, out var tier))
            {
                tier.UpdateRates(item.MakerBps, item.TakerBps);
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        await audit.AppendAsync(
            new AuditEntryInput(
                "Trading.FeeScheduleUpdated",
                AuditActorType.Admin,
                command.ActorUserId,
                "FeeSchedule",
                SubjectId: null,
                command.IpAddress,
                command.UserAgent,
                BeforeJson: null,
                AfterJson: System.Text.Json.JsonSerializer.Serialize(
                    command.Tiers.ToDictionary(t => t.Tier, t => new { t.MakerBps, t.TakerBps })
                )
            ),
            cancellationToken
        );

        var updated = await db.FeeTiers.AsNoTracking().OrderBy(t => t.Tier).ToListAsync(cancellationToken);
        return Result.Success(
            (IReadOnlyList<FeeTierDto>)
                [
                    .. updated.Select(t => new FeeTierDto(
                        t.Tier,
                        AmountText.Format(t.VolumeThresholdUsd),
                        t.MakerBps,
                        t.TakerBps
                    )),
                ]
        );
    }
}
