using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Abstractions;

/// <summary>Parses a User-Agent into a short display label and a coarse device class (SEC-002).</summary>
public interface IUserAgentParser
{
    UserAgentDetails Parse(string? userAgent);
}

public sealed record UserAgentDetails(string? DeviceName, DeviceType DeviceType);
