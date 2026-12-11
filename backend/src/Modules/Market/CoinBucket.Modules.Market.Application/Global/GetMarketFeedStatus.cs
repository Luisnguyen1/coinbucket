using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Market.Application.Global;

public sealed record GetMarketFeedStatusQuery : IQuery<MarketFeedStatusDto>;

public sealed record MarketFeedStatusDto(int SyncIntervalSeconds, DateTimeOffset? LastSyncAt, string Provider);

internal sealed class GetMarketFeedStatusHandler(IMarketDbContext db, IMarketFeedInfo feedInfo, HybridCache cache)
    : IQueryHandler<GetMarketFeedStatusQuery, MarketFeedStatusDto>
{
    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromSeconds(5),
        LocalCacheExpiration = TimeSpan.FromSeconds(5),
    };

    public async Task<Result<MarketFeedStatusDto>> Handle(GetMarketFeedStatusQuery query, CancellationToken ct)
    {
        var dto = await cache.GetOrCreateAsync(
            "market:feed-status",
            async token =>
            {
                // Cast to nullable so an empty table yields null instead of throwing.
                var lastSyncAt = await db
                    .Coins.AsNoTracking()
                    .MaxAsync(c => (DateTimeOffset?)c.LastUpdatedAt, token);

                return new MarketFeedStatusDto(feedInfo.SyncIntervalSeconds, lastSyncAt, feedInfo.ProviderName);
            },
            CacheOptions,
            tags: [MarketCacheTags.Market],
            cancellationToken: ct
        );

        return dto; // or Result.Success(dto) if there is no implicit conversion
    }
}