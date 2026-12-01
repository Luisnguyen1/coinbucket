using CoinBucket.BuildingBlocks.Application.Abstractions;

namespace CoinBucket.BuildingBlocks.Infrastructure.GeoIp;

/// <summary>No GeoIP database configured: sessions simply store null country/city.</summary>
internal sealed class NullGeoIpLocator : IGeoIpLocator
{
    public GeoIpLocation? Locate(string? ipAddress) => null;
}
