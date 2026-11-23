using System.Security.Cryptography;
using System.Text;
using CoinBucket.Modules.Identity.Application.Abstractions;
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

        try
        {
            var response = await httpClient.GetAsync($"range/{prefix}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.ServiceUnavailable((int)response.StatusCode);
                return false;
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            foreach (var line in body.Split('\n'))
            {
                var separator = line.IndexOf(':');
                if (separator <= 0)
                {
                    continue;
                }

                if (
                    line[..separator].Equals(suffix, StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(line[(separator + 1)..], out var count)
                    && count > 0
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
            // Fail open: a HIBP outage must not block registration or password resets.
            logger.CheckFailed(exception);
            return false;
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
