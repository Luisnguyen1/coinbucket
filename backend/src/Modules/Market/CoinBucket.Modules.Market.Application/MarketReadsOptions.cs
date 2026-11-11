using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Market.Application;

/// <summary>
/// Read-side tuning knobs for the Market module's public queries (highlights, sparklines).
/// Bound to the "MarketReads" section; defaults live in code so no appsettings change is required.
/// </summary>
public sealed class MarketReadsOptions
{
    public const string SectionName = "MarketReads";

    /// <summary>Minimum 24h USD volume for a coin to qualify as a gainer/loser (filters illiquid noise).</summary>
    [Range(0, 1_000_000_000)]
    public decimal HighlightsMinVolumeUsd { get; init; } = 1_000_000m;

    /// <summary>How many gainers/losers/trending coins to return.</summary>
    [Range(1, 25)]
    public int HighlightsTopCount { get; init; } = 5;

    /// <summary>Number of points per sparkline.</summary>
    [Range(8, 200)]
    public int SparklinePoints { get; init; } = 48;

    /// <summary>Maximum coins requested in one sparklines call.</summary>
    [Range(1, 50)]
    public int SparklineMaxCoins { get; init; } = 10;
}
