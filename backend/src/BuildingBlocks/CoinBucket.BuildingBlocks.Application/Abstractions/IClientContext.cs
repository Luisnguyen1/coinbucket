namespace CoinBucket.BuildingBlocks.Application.Abstractions;

/// <summary>Best-effort information about the caller, used for auditing and throttling.</summary>
public interface IClientContext
{
    /// <summary>Client IP, honouring forwarded headers from trusted proxies.</summary>
    string? IpAddress { get; }

    /// <summary>User-Agent header, truncated to 512 characters.</summary>
    string? UserAgent { get; }
}
