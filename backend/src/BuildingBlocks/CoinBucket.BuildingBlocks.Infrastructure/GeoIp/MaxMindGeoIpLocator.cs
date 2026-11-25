using System.Net;
using System.Net.Sockets;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using MaxMind.GeoIP2;
using Microsoft.Extensions.Logging;

namespace CoinBucket.BuildingBlocks.Infrastructure.GeoIp;

/// <summary>
/// Locates public IPs with a MaxMind GeoLite2-City database. The reader is a singleton and disposed
/// with the container. Private, loopback and unparsable addresses are never looked up.
/// </summary>
internal sealed partial class MaxMindGeoIpLocator : IGeoIpLocator, IDisposable
{
    private readonly DatabaseReader _reader;
    private readonly ILogger<MaxMindGeoIpLocator> _logger;

    public MaxMindGeoIpLocator(string databasePath, ILogger<MaxMindGeoIpLocator> logger)
    {
        _reader = new DatabaseReader(databasePath);
        _logger = logger;
    }

    public GeoIpLocation? Locate(string? ipAddress)
    {
        if (!IPAddress.TryParse(ipAddress, out var address))
        {
            return null;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IsPrivateOrLoopback(address))
        {
            return null;
        }

        try
        {
            if (!_reader.TryCity(address, out var response) || response is null)
            {
                return null;
            }

            var country = response.Country.IsoCode;
            if (string.IsNullOrWhiteSpace(country))
            {
                return null;
            }

            return new GeoIpLocation(country, response.City.Name);
        }
        catch (Exception ex)
        {
            // GeoIP is best-effort metadata: a corrupt entry or unexpected DB layout never blocks sign-in.
            LogLookupFailed(_logger, ex);
            return null;
        }
    }

    public void Dispose() => _reader.Dispose();

    private static bool IsPrivateOrLoopback(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            return bytes[0] == 0
                || bytes[0] == 10
                || bytes[0] == 127
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168)
                || (bytes[0] == 169 && bytes[1] == 254)
                || (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127); // carrier-grade NAT
        }

        // IPv6 unique-local (fc00::/7), link-local (fe80::/10) and the unspecified address.
        return (bytes[0] & 0xfe) == 0xfc || (bytes[0] == 0xfe && (bytes[1] & 0xc0) == 0x80) || bytes.All(b => b == 0);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "GeoIP lookup failed; storing null location")]
    private static partial void LogLookupFailed(ILogger logger, Exception exception);
}
