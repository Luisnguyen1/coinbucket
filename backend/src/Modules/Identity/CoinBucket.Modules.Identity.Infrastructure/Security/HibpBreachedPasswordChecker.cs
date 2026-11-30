using System.Security.Cryptography;
using System.Text;
using CoinBucket.Modules.Identity.Application.Abstractions;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// Options for the Have I Been Pwned breached-password check (SEC-006), bound from "Identity:Hibp".
/// Disabled by default so offline development and hermetic test runs never depend on the service;
/// deployed environments set Identity:Hibp:Enabled=true.
/// </summary>
public sealed class HibpOptions
{
    public const string SectionName = "Identity:Hibp";

    public bool Enabled { get; init; }

    public string BaseUrl { get; init; } = "https://api.pwnedpasswords.com/";

    /// <summary>Minimum breach count that makes a password unacceptable (default 1).</summary>
    public int BreachedMinCount { get; init; } = 1;

    /// <summary>When true (default) a HIBP outage allows the password; when false it is rejected.</summary>
    public bool FailOpen { get; init; } = true;
}

/// <summary>
/// k-anonymity breached-password check against the HIBP range API (SEC-006): only the first five
/// characters of the SHA-1 hash are sent, the suffix is matched locally, so the password itself never
/// leaves the server in any recoverable form. Any network or parse failure fails OPEN (allow) with a
/// warning — availability beats the check, offline development must keep working.
/// </summary>
internal sealed partial class HibpBreachedPasswordChecker(
    HttpClient httpClient,
    IOptions<HibpOptions> options,
    HybridCache cache,
    ILogger<HibpBreachedPasswordChecker> logger
) : IBreachedPasswordChecker
{
    public async Task<bool> IsBreachedAsync(string password, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
        {
            return false;
        }

        // Uppercase hex SHA-1 is what the range API documents and returns.
        var sha1 = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
        var prefix = sha1[..5];
        var suffix = sha1[5..];
        var minCount = options.Value.BreachedMinCount < 1 ? 1 : options.Value.BreachedMinCount;

        try
        {
            var body = await cache.GetOrCreateAsync(
                $"hibp:{prefix}",
                async ct =>
                {
                    var response = await httpClient.GetAsync($"range/{prefix}", ct);
                    if (!response.IsSuccessStatusCode)
                    {
                        logger.ServiceUnavailable((int)response.StatusCode);
                        throw new HttpRequestException($"HIBP returned {(int)response.StatusCode}");
                    }

                    return await response.Content.ReadAsStringAsync(ct);
                },
                new HybridCacheEntryOptions { Expiration = TimeSpan.FromHours(24) },
                cancellationToken: cancellationToken
            );

            foreach (var line in body.Split('\n'))
            {
                var separator = line.IndexOf(':');
                if (separator <= 0)
                {
                    continue;
                }

                var countPart = line[(separator + 1)..].Trim();
                if (
                    line[..separator].Equals(suffix, StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(countPart, out var count)
                    && count >= minCount
                )
                {
                    return true;
                }
            }

            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.CheckFailed(exception);
            return options.Value.FailOpen ? false : true;
        }
    }
}

internal static partial class HibpLog
{
    [LoggerMessage(
        EventId = 2301,
        Level = LogLevel.Warning,
        Message = "HIBP range API returned {StatusCode}; allowing password (fail-open)"
    )]
    public static partial void ServiceUnavailable(this ILogger<HibpBreachedPasswordChecker> logger, int statusCode);

    [LoggerMessage(
        EventId = 2302,
        Level = LogLevel.Warning,
        Message = "HIBP breached-password check failed; allowing password (fail-open)"
    )]
    public static partial void CheckFailed(this ILogger<HibpBreachedPasswordChecker> logger, Exception exception);
}
