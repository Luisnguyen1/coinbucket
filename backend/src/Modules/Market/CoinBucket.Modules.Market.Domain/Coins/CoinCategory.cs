namespace CoinBucket.Modules.Market.Domain.Coins;

/// <summary>
/// A coin classification synced from the provider (e.g. CoinGecko /coins/categories/list: "layer-1", "stablecoins").
/// Memberships live in <see cref="CoinCategoryLink"/>; a coin can belong to several categories.
/// </summary>
public sealed class CoinCategory
{
    // Required by EF Core.
    private CoinCategory() { }

    public CoinCategory(Guid id, string externalId, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Id = id;
        ExternalId = externalId.Trim().ToLowerInvariant();
        Name = name.Trim();
    }

    public Guid Id { get; private set; }

    /// <summary>Stable provider-side identifier, also used as the public id in URLs ("layer-1").</summary>
    public string ExternalId { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;
}

/// <summary>Membership of a coin in a category. Composite key (coin, category); upserted by the sync.</summary>
public sealed class CoinCategoryLink
{
    // Required by EF Core.
    private CoinCategoryLink() { }

    public CoinCategoryLink(Guid coinId, Guid categoryId)
    {
        CoinId = coinId;
        CategoryId = categoryId;
    }

    public Guid CoinId { get; private set; }

    public Guid CategoryId { get; private set; }
}
