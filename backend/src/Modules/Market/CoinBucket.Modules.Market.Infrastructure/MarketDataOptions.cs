using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Market.Infrastructure;

public enum MarketDataProviderKind
{
    /// <summary>Live data from the CoinGecko public API (rate limited; set an API key for higher limits).</summary>
    CoinGecko,

    /// <summary>Offline random-walk prices for ~20 well-known coins. Used by tests and when offline.</summary>
    Simulated,
}

public sealed class MarketDataOptions
{
    public const string SectionName = "MarketData";

    public MarketDataProviderKind Provider { get; init; } = MarketDataProviderKind.CoinGecko;

    /// <summary>Run the background sync worker. Only the leader instance (Redis lock) actually ingests.</summary>
    public bool EnableSync { get; init; } = true;

    [Range(5, 3600)]
    public int SyncIntervalSeconds { get; init; } = 60;

    [Range(1, 250)]
    public int TopCoins { get; init; } = 100;

    /// <summary>How many coins lacking history one backfill pass processes (0 disables backfill).</summary>
    [Range(0, 250)]
    public int BackfillTopCoins { get; init; } = 20;

    /// <summary>Days of hourly history every tracked coin must have (MKT-004: at least 30).</summary>
    [Range(1, 365)]
    public int BackfillDays { get; init; } = 30;

    /// <summary>How many coins get their category assignments refreshed per sync cycle.</summary>
    [Range(0, 250)]
    public int CategoryCoinsPerSync { get; init; } = 10;

    /// <summary>How long category assignments stay fresh before the sync re-reads them from the provider.</summary>
    public TimeSpan CategoryRefreshInterval { get; init; } = TimeSpan.FromDays(7);

    public CoinGeckoOptions CoinGecko { get; init; } = new();

    public LeadershipOptions Leadership { get; init; } = new();

    public FxOptions Fx { get; init; } = new();

    public RetentionOptions Retention { get; init; } = new();
}

public sealed class CoinGeckoOptions
{
    [Required, Url]
    public string BaseUrl { get; init; } = "https://api.coingecko.com/api/v3/";

    /// <summary>Optional CoinGecko demo API key (header x-cg-demo-api-key). Store in user-secrets, never in git.</summary>
    public string? ApiKey { get; init; }
}

/// <summary>
/// Redis-based leader election for ingestion (MKT-005): SET NX PX with lease renewal via a background timer.
/// The lease is shorter than the sync interval, so when the leader dies another replica takes over within
/// one sync interval.
/// </summary>
public sealed class LeadershipOptions
{
    /// <summary>Redis key guarding the market sync leadership.</summary>
    public string SyncLockKey { get; init; } = "coinbucket:market:sync-leader";

    /// <summary>Redis key guarding the FX sync leadership.</summary>
    public string FxLockKey { get; init; } = "coinbucket:market:fx-leader";

    /// <summary>Lock lease duration. Must be well below the sync interval for prompt failover.</summary>
    [Range(3, 300)]
    public int LeaseSeconds { get; init; } = 15;

    /// <summary>How often the lease is renewed while held.</summary>
    [Range(1, 120)]
    public int RenewSeconds { get; init; } = 5;
}

/// <summary>Fiat display currencies (LST-007): which currencies are synced and served.</summary>
public sealed class FxOptions
{
    /// <summary>Free, key-less FX API (open.er-api.com). Falls back to fixed rates offline.</summary>
    [Required, Url]
    public string ErApiBaseUrl { get; init; } = "https://open.er-api.com/v6/latest/USD";

    /// <summary>FX rate refresh interval. The feature requires at least hourly.</summary>
    [Range(60, 86_400)]
    public int SyncIntervalSeconds { get; init; } = 3600;

    /// <summary>ISO 4217 codes to sync and expose. USD is always included.</summary>
    public string[] Currencies { get; init; } = ["USD", "EUR", "VND", "GBP", "JPY"];
}

/// <summary>TimescaleDB retention (MKT-006). Compression of raw ticks after 7 days is fixed in the migration.</summary>
public sealed class RetentionOptions
{
    /// <summary>Raw price ticks older than this are dropped (0 disables retention). Applied idempotently at startup.</summary>
    [Range(0, 3650)]
    public int RawTickRetentionDays { get; init; } = 90;
}
