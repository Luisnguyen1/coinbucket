using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// Best-effort User-Agent parsing into device/browser/OS labels for session and login-history
/// display (SEC-002/003). Deliberately dependency-free: a wrong label only affects display copy,
/// never a security decision — the device fingerprint is computed from the raw string.
/// </summary>
public sealed record UserAgentInfo(string DeviceName, string Browser, string Os)
{
    private static readonly Regex BrowserPattern = new(
        @"Edg/|Edge/|OPR/|SamsungBrowser/|Firefox/|Chrome/|Safari/|curl/|PostmanRuntime/",
        RegexOptions.Compiled
    );

    public static UserAgentInfo Parse(string? userAgent)
    {
        var ua = (userAgent ?? string.Empty).Trim();
        if (ua.Length == 0)
        {
            return new UserAgentInfo("Unknown device", "Unknown", "Unknown");
        }

        return new UserAgentInfo(ParseDevice(ua), ParseBrowser(ua), ParseOs(ua));
    }

    /// <summary>
    /// Stable fingerprint of a User-Agent for new-device detection: SHA-256 of the whitespace-
    /// normalized, lowercased string. Version digits are kept: an upgraded browser counts as a new
    /// device, which errs on the side of alerting.
    /// </summary>
    public static string? Fingerprint(string? userAgent)
    {
        var normalized = Regex.Replace((userAgent ?? string.Empty).Trim().ToLowerInvariant(), @"\s+", " ").Trim();
        return normalized.Length == 0 ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    private static string ParseBrowser(string ua)
    {
        if (!BrowserPattern.IsMatch(ua))
        {
            return "Other";
        }

        if (ua.Contains("Edg/", StringComparison.Ordinal) || ua.Contains("Edge/", StringComparison.Ordinal))
        {
            return "Edge";
        }

        if (ua.Contains("OPR/", StringComparison.Ordinal))
        {
            return "Opera";
        }

        if (ua.Contains("SamsungBrowser/", StringComparison.Ordinal))
        {
            return "Samsung Internet";
        }

        if (ua.Contains("Firefox/", StringComparison.Ordinal))
        {
            return "Firefox";
        }

        if (ua.Contains("Chrome/", StringComparison.Ordinal))
        {
            return "Chrome";
        }

        if (ua.Contains("curl/", StringComparison.Ordinal))
        {
            return "curl";
        }

        if (ua.Contains("PostmanRuntime/", StringComparison.Ordinal))
        {
            return "Postman";
        }

        return ua.Contains("Safari/", StringComparison.Ordinal) ? "Safari" : "Other";
    }

    private static string ParseOs(string ua)
    {
        if (ua.Contains("Windows", StringComparison.Ordinal))
        {
            return "Windows";
        }

        if (ua.Contains("Android", StringComparison.Ordinal))
        {
            return "Android";
        }

        if (ua.Contains("iPhone", StringComparison.Ordinal) || ua.Contains("iPad", StringComparison.Ordinal))
        {
            return "iOS";
        }

        if (ua.Contains("Mac OS X", StringComparison.Ordinal) || ua.Contains("Macintosh", StringComparison.Ordinal))
        {
            return "macOS";
        }

        if (ua.Contains("Linux", StringComparison.Ordinal) || ua.Contains("X11", StringComparison.Ordinal))
        {
            return "Linux";
        }

        return "Other";
    }

    private static string ParseDevice(string ua)
    {
        var os = ParseOs(ua);
        return os switch
        {
            "iOS" => ua.Contains("iPad", StringComparison.Ordinal) ? "iPad" : "iPhone",
            "Android" => "Android device",
            "Windows" => "Windows PC",
            "macOS" => "Mac",
            "Linux" => "Linux device",
            _ => "Unknown device",
        };
    }
}
