using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain.Fees;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.Fees;

public sealed record MyFeesDto(int Tier, int MakerBps, int TakerBps, string Volume30dUsd, string? NextTierVolumeUsd);

public sealed record GetMyFeesQuery(Guid UserId) : IQuery<MyFeesDto>;

/// <summary>The user's current fee tier and rates (TRD-008). Users without a computed row are tier 0.</summary>
internal sealed class GetMyFeesHandler(ITradingDbContext db) : IQueryHandler<GetMyFeesQuery, MyFeesDto>
{
    public async Task<Result<MyFeesDto>> Handle(GetMyFeesQuery query, CancellationToken cancellationToken)
    {
        var assignment = await db
            .UserFeeTiers.AsNoTracking()
            .SingleOrDefaultAsync(u => u.UserId == query.UserId, cancellationToken);

        var tier = assignment?.Tier ?? 0;
        var rates =
            await db
                .FeeTiers.AsNoTracking()
                .Where(t => t.Tier == tier)
                .Select(t => new { t.MakerBps, t.TakerBps })
                .SingleOrDefaultAsync(cancellationToken)
            ?? new { MakerBps = 10, TakerBps = 10 };

        var nextThreshold = await db
            .FeeTiers.AsNoTracking()
            .Where(t => t.Tier == tier + 1)
            .Select(t => (decimal?)t.VolumeThresholdUsd)
            .SingleOrDefaultAsync(cancellationToken);

        return Result.Success(
            new MyFeesDto(
                tier,
                rates.MakerBps,
                rates.TakerBps,
                AmountText.Format(assignment?.Volume30dUsd ?? 0m),
                nextThreshold is { } next ? AmountText.Format(next) : null
            )
        );
    }
}

/// <summary>Resolves maker/taker bps for settlement: the user's assigned tier, tier 0 when unassigned.</summary>
public sealed class FeeResolver(ITradingDbContext db)
{
    public async Task<(int MakerBps, int TakerBps)> ForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var tier =
            await db
                .UserFeeTiers.AsNoTracking()
                .Where(u => u.UserId == userId)
                .Select(u => (int?)u.Tier)
                .SingleOrDefaultAsync(cancellationToken)
            ?? 0;

        var rates = await db
            .FeeTiers.AsNoTracking()
            .Where(t => t.Tier == tier)
            .Select(t => new { t.MakerBps, t.TakerBps })
            .SingleOrDefaultAsync(cancellationToken);

        return rates is null ? (10, 10) : (rates.MakerBps, rates.TakerBps);
    }
}
