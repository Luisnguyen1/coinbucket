using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Market.Domain.Coins;

/// <summary>Latest market snapshot of a crypto asset, as reported by the configured market data provider.</summary>
public sealed record CoinMarketData(
    string? ImageUrl,
    int? Rank,
    decimal PriceUsd,
    decimal? Change24hPct,
    decimal? MarketCapUsd,
    decimal? Volume24hUsd,
    decimal? CirculatingSupply,
    decimal? TotalSupply,
    decimal? MaxSupply,
    decimal? High24hUsd,
    decimal? Low24hUsd,
    decimal? AthUsd,
    DateTimeOffset? AthDate
);

/// <summary>
/// A listed crypto asset (CoinMarketCap-style listing, not a tradable pair: pairs belong to the future Trading module).
/// </summary>
public sealed class Coin : Entity<Guid>
{
    // Required by EF Core.
    private Coin() { }

    private Coin(Guid id, string externalId, string slug)
        : base(id)
    {
        ExternalId = externalId;
        Slug = slug;
    }

    /// <summary>Identifier at the market data provider (e.g. CoinGecko id "bitcoin").</summary>
    public string ExternalId { get; private set; } = string.Empty;

    /// <summary>URL-friendly unique key used by the public API (e.g. "bitcoin").</summary>
    public string Slug { get; private set; } = string.Empty;

    public string Symbol { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? ImageUrl { get; private set; }

    public int? Rank { get; private set; }

    public decimal PriceUsd { get; private set; }

    public decimal? Change24hPct { get; private set; }

    public decimal? MarketCapUsd { get; private set; }

    public decimal? Volume24hUsd { get; private set; }

    public decimal? CirculatingSupply { get; private set; }

    public decimal? TotalSupply { get; private set; }

    public decimal? MaxSupply { get; private set; }

    public decimal? High24hUsd { get; private set; }

    public decimal? Low24hUsd { get; private set; }

    public decimal? AthUsd { get; private set; }

    public DateTimeOffset? AthDate { get; private set; }

    public DateTimeOffset LastUpdatedAt { get; private set; }

    /// <summary>When category assignments were last synced from the provider. Null = never synced.</summary>
    public DateTimeOffset? CategoriesSyncedAt { get; private set; }

    public void MarkCategoriesSynced(DateTimeOffset now) => CategoriesSyncedAt = now;

    public static Coin Create(string externalId, string symbol, string name, CoinMarketData data, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);

        var coin = new Coin(Guid.CreateVersion7(), externalId, ToSlug(externalId));
        coin.Update(symbol, name, data, now);
        return coin;
    }

    public void Update(string symbol, string name, CoinMarketData data, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegative(data.PriceUsd);

        Symbol = symbol.Trim().ToUpperInvariant();
        Name = name.Trim();
        ImageUrl = data.ImageUrl;
        Rank = data.Rank;
        PriceUsd = data.PriceUsd;
        Change24hPct = data.Change24hPct;
        MarketCapUsd = data.MarketCapUsd;
        Volume24hUsd = data.Volume24hUsd;
        CirculatingSupply = data.CirculatingSupply;
        TotalSupply = data.TotalSupply;
        MaxSupply = data.MaxSupply;
        High24hUsd = data.High24hUsd;
        Low24hUsd = data.Low24hUsd;
        AthUsd = data.AthUsd;
        AthDate = data.AthDate;
        LastUpdatedAt = now;
    }

    public static string ToSlug(string value) => value.Trim().ToLowerInvariant().Replace(' ', '-');
}
