using System.Linq.Expressions;
using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.Application.Coins;

/// <summary>Monetary fields are in <see cref="Currency"/> (default USD); converted server-side via <see cref="ConvertTo"/>.</summary>
public sealed record CoinSummaryDto(
    Guid Id,
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    int? Rank,
    decimal Price,
    decimal? Change24hPct,
    decimal? MarketCap,
    decimal? Volume24h,
    decimal? CirculatingSupply,
    DateTimeOffset LastUpdatedAt,
    string Currency = "USD"
)
{
    /// <summary>EF-translatable projection: selects only the needed columns (always USD).</summary>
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

    public CoinSummaryDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            Price = Price * ratePerUsd,
            MarketCap = MarketCap * ratePerUsd,
            Volume24h = Volume24h * ratePerUsd,
            Currency = currency,
        };
}

public sealed record CoinCategoryDto(string Id, string Name);

public sealed record CoinDetailDto(
    Guid Id,
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    int? Rank,
    decimal Price,
    decimal? Change24hPct,
    decimal? MarketCap,
    decimal? Volume24h,
    decimal? CirculatingSupply,
    DateTimeOffset LastUpdatedAt,
    decimal? High24h,
    decimal? Low24h,
    decimal? TotalSupply,
    decimal? MaxSupply,
    decimal? Ath,
    DateTimeOffset? AthDate,
    IReadOnlyList<CoinCategoryDto> Categories,
    string Currency = "USD"
)
{
    /// <summary>
    /// EF-translatable projection: selects only the needed columns (always USD). Categories are not
    /// translatable in the tree — they are <c>null</c> here and loaded separately by the handler.
    /// </summary>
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
        c.AthDate,
        null!,
        "USD"
    );

    public CoinDetailDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            Price = Price * ratePerUsd,
            MarketCap = MarketCap * ratePerUsd,
            Volume24h = Volume24h * ratePerUsd,
            High24h = High24h * ratePerUsd,
            Low24h = Low24h * ratePerUsd,
            Ath = Ath * ratePerUsd,
            Currency = currency,
        };
}
