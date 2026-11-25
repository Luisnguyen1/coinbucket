using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using UAParser;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// Parses User-Agents with UAParser for the sessions list (SEC-002). Labels are display-only;
/// security decisions keep using the raw User-Agent fingerprint.
/// </summary>
internal sealed class UaParserUserAgentParser : IUserAgentParser
{
    private static readonly Parser Parser = UAParser.Parser.GetDefault();

    public UserAgentDetails Parse(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return new UserAgentDetails("Unknown device", DeviceType.Unknown);
        }

        var client = Parser.Parse(userAgent);
        var deviceFamily = client.Device.Family ?? string.Empty;
        var osFamily = client.OS.Family ?? string.Empty;
        var browser = client.UA.Family ?? string.Empty;

        var deviceType = Classify(deviceFamily, osFamily, userAgent);
        if (deviceType == DeviceType.Unknown)
        {
            return new UserAgentDetails("Unknown device", DeviceType.Unknown);
        }

        var browserLabel = string.IsNullOrEmpty(browser) ? "Browser" : browser;
        if (!string.IsNullOrWhiteSpace(client.UA.Major))
        {
            browserLabel = $"{browserLabel} {client.UA.Major}";
        }

        var osLabel = string.IsNullOrEmpty(osFamily) ? "Unknown OS" : osFamily;
        return new UserAgentDetails($"{browserLabel} on {osLabel}", deviceType);
    }

    private static DeviceType Classify(string deviceFamily, string osFamily, string userAgent)
    {
        if (IsSpider(deviceFamily, userAgent))
        {
            return DeviceType.Unknown;
        }

        if (
            deviceFamily.Contains("tablet", StringComparison.OrdinalIgnoreCase)
            || deviceFamily.Contains("ipad", StringComparison.OrdinalIgnoreCase)
            || (
                osFamily.Contains("iOS", StringComparison.OrdinalIgnoreCase)
                && !userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return DeviceType.Tablet;
        }

        if (
            deviceFamily.Contains("mobile", StringComparison.OrdinalIgnoreCase)
            || deviceFamily.Contains("iphone", StringComparison.OrdinalIgnoreCase)
            || osFamily.Contains("Android", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
        )
        {
            return DeviceType.Mobile;
        }

        return osFamily is "Other" or "" ? DeviceType.Unknown : DeviceType.Desktop;
    }

    private static bool IsSpider(string deviceFamily, string userAgent) =>
        deviceFamily.Contains("Spider", StringComparison.OrdinalIgnoreCase)
        || deviceFamily.Contains("Bot", StringComparison.OrdinalIgnoreCase)
        || userAgent.Contains("curl/", StringComparison.OrdinalIgnoreCase)
        || userAgent.Contains("PostmanRuntime/", StringComparison.OrdinalIgnoreCase);
}
