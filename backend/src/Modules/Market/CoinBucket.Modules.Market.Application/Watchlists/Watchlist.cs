using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Coins;
using CoinBucket.Modules.Market.Domain;
using CoinBucket.Modules.Market.Domain.Watchlists;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Watchlists;

public sealed record GetWatchlistQuery(Guid UserId) : IQuery<IReadOnlyList<CoinSummaryDto>>;

public sealed record AddToWatchlistCommand(Guid UserId, string Slug) : ICommand;

public sealed record RemoveFromWatchlistCommand(Guid UserId, string Slug) : ICommand;

internal sealed class GetWatchlistHandler(IMarketDbContext db)
    : IQueryHandler<GetWatchlistQuery, IReadOnlyList<CoinSummaryDto>>
{
    public async Task<Result<IReadOnlyList<CoinSummaryDto>>> Handle(
        GetWatchlistQuery query,
        CancellationToken cancellationToken
    )
    {
        var coins = await db
            .WatchlistItems.AsNoTracking()
            .Where(w => w.UserId == query.UserId)
            .Join(db.Coins, w => w.CoinId, c => c.Id, (w, c) => c)
            .OrderBy(c => c.Rank == null)
            .ThenBy(c => c.Rank)
            .Select(CoinSummaryDto.Projection)
            .ToListAsync(cancellationToken);

        return coins;
    }
}

/// <summary>Idempotent: adding a coin that is already on the watchlist succeeds without changes.</summary>
internal sealed class AddToWatchlistHandler(IMarketDbContext db, TimeProvider timeProvider)
    : ICommandHandler<AddToWatchlistCommand>
{
    public async Task<Result> Handle(AddToWatchlistCommand command, CancellationToken cancellationToken)
    {
        var slug = command.Slug.Trim().ToLowerInvariant();
        var coinId = await db
            .Coins.Where(c => c.Slug == slug)
            .Select(c => (Guid?)c.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (coinId is null)
        {
            return MarketErrors.CoinNotFound(slug);
        }

        var items = db.WatchlistItems.Where(w => w.UserId == command.UserId);

        if (await items.AnyAsync(w => w.CoinId == coinId, cancellationToken))
        {
            return Result.Success();
        }

        if (await items.CountAsync(cancellationToken) >= WatchlistItem.MaxItemsPerUser)
        {
            return MarketErrors.WatchlistFull;
        }

        db.WatchlistItems.Add(new WatchlistItem(command.UserId, coinId.Value, timeProvider.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>Idempotent: removing a coin that is not on the watchlist succeeds.</summary>
internal sealed class RemoveFromWatchlistHandler(IMarketDbContext db) : ICommandHandler<RemoveFromWatchlistCommand>
{
    public async Task<Result> Handle(RemoveFromWatchlistCommand command, CancellationToken cancellationToken)
    {
        var slug = command.Slug.Trim().ToLowerInvariant();

        await db
            .WatchlistItems.Where(w =>
                w.UserId == command.UserId && db.Coins.Any(c => c.Id == w.CoinId && c.Slug == slug)
            )
            .ExecuteDeleteAsync(cancellationToken);

        return Result.Success();
    }
}
