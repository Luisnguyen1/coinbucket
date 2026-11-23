namespace CoinBucket.Modules.PublicApi.Infrastructure.RateLimiting;

/// <summary>Limits of the weighted request limiter (API-003), bound from "PublicApi:RateLimiting".</summary>
public sealed class PublicApiRateLimitOptions
{
    public const string SectionName = "PublicApi:RateLimiting";

    /// <summary>Weight budget per minute for anonymous callers, counted per IP. Default 1200.</summary>
    public int IpWeightPerMinute { get; set; } = 1200;

    /// <summary>Weight budget per minute for authenticated callers, counted per API key id. Default 6000.</summary>
    public int KeyWeightPerMinute { get; set; } = 6000;
}
