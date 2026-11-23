using System.Text.Json;

namespace CoinBucket.Modules.Trading.Domain.Portfolio;

/// <summary>One asset's valuation inside a <see cref="PortfolioSnapshot"/>.</summary>
public sealed record PortfolioAssetSnapshot(string AssetCode, decimal Amount, decimal PriceUsd, decimal ValueUsd);

/// <summary>
/// One point-in-time valuation of a user's exchange balances (GRW-003), captured hourly by the portfolio
/// worker: total USD value plus the per-asset breakdown (jsonb). <see cref="UserId"/> references an
/// Identity user by id only — no cross-schema foreign key. Manually added external holdings are a
/// deferred follow-up and are not part of this snapshot yet.
/// </summary>
public sealed class PortfolioSnapshot
{
    // Matches the JsonSerializerDefaults.Web used for the per-asset jsonb payload.
    private static readonly JsonSerializerOptions AssetsSerializerOptions = new(JsonSerializerDefaults.Web);

    // Required by EF Core.
    private PortfolioSnapshot() { }

    private PortfolioSnapshot(Guid id, Guid userId, DateTimeOffset takenAt, decimal totalUsd, string assetsJson)
    {
        Id = id;
        UserId = userId;
        TakenAt = takenAt;
        TotalUsd = totalUsd;
        AssetsJson = assetsJson;
    }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public DateTimeOffset TakenAt { get; private set; }

    public decimal TotalUsd { get; private set; }

    /// <summary>Serialized <see cref="PortfolioAssetSnapshot"/> list: [{ assetCode, amount, priceUsd, valueUsd }, ...].</summary>
    public string AssetsJson { get; private set; } = string.Empty;

    public static PortfolioSnapshot Create(
        Guid userId,
        DateTimeOffset takenAt,
        decimal totalUsd,
        IReadOnlyList<PortfolioAssetSnapshot> assets
    ) =>
        new(
            Guid.CreateVersion7(),
            userId,
            takenAt,
            totalUsd,
            JsonSerializer.Serialize(assets, AssetsSerializerOptions)
        );

    public IReadOnlyList<PortfolioAssetSnapshot> ReadAssets() =>
        JsonSerializer.Deserialize<List<PortfolioAssetSnapshot>>(AssetsJson, AssetsSerializerOptions) ?? [];
}
