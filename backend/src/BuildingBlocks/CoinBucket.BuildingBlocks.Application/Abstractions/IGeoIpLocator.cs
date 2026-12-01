namespace CoinBucket.BuildingBlocks.Application.Abstractions;

/// <summary>Best-effort country/city lookup for an IP. Shared by Identity sessions and future AML checks.</summary>
public interface IGeoIpLocator
{
    /// <summary>Returns null for private/loopback addresses and when no GeoIP database is configured.</summary>
    GeoIpLocation? Locate(string? ipAddress);
}

public sealed record GeoIpLocation(string Country, string? City);
