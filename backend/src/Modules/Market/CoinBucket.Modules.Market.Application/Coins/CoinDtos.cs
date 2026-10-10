using System.Linq.Expressions;
using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.Application.Coins;

public sealed record CoinSummaryDto(
    Guid Id,
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    int? Rank,
    decimal PriceUsd,
    decimal? Change24hPct,
    decimal? MarketCapUsd,
    decimal? Volume24hUsd,
    decimal? CirculatingSupply,
    DateTimeOffset LastUpdatedAt
)
{
    /// <summary>EF-translatable projection: selects only the needed columns.</summary>
    public static readonly Expression<Func<Coin, CoinSummaryDto>> Projection = c => new CoinSummaryDto(
        c.Id,
        c.Slug,
        c.Symbol,
        c.Name,
        c.ImageUrl,
        c.Rank,
        c.PriceUsd,
        c.Change24hPct,
        c.MarketCapUsd,
        c.Volume24hUsd,
        c.CirculatingSupply,
        c.LastUpdatedAt
    );
}

public sealed record CoinDetailDto(
    Guid Id,
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    int? Rank,
    decimal PriceUsd,
    decimal? Change24hPct,
    decimal? MarketCapUsd,
    decimal? Volume24hUsd,
    decimal? CirculatingSupply,
    DateTimeOffset LastUpdatedAt,
    decimal? High24hUsd,
    decimal? Low24hUsd,
    decimal? TotalSupply,
    decimal? MaxSupply,
    decimal? AthUsd,
    DateTimeOffset? AthDate
)
{
    public static readonly Expression<Func<Coin, CoinDetailDto>> Projection = c => new CoinDetailDto(
        c.Id,
        c.Slug,
        c.Symbol,
        c.Name,
        c.ImageUrl,
        c.Rank,
        c.PriceUsd,
        c.Change24hPct,
        c.MarketCapUsd,
        c.Volume24hUsd,
        c.CirculatingSupply,
        c.LastUpdatedAt,
        c.High24hUsd,
        c.Low24hUsd,
        c.TotalSupply,
        c.MaxSupply,
        c.AthUsd,
        c.AthDate
    );
}
