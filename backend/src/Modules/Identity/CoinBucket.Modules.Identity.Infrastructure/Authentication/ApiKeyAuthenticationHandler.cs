using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

/// <summary>Configuration for API-key authentication (SEC-005), bound from "Identity:ApiKeys".</summary>
public sealed class ApiKeyOptions : AuthenticationSchemeOptions
{
    public const string SectionName = "Identity:ApiKeys";

    /// <summary>How far the X-TIMESTAMP header may drift from server time, in milliseconds. Default 5000.</summary>
    public int RecvWindowMilliseconds { get; init; } = 5000;
}

/// <summary>
/// Validates HMAC-signed API-key requests (SEC-005).
///
/// Canonical string that is signed (UTF-8, exact order):
/// <code>
/// {timestamp} + "\n" + {METHOD} + "\n" + {pathAndQuery} + "\n" + {sha256Hex(body)}
/// </code>
/// - timestamp: the exact value of the X-TIMESTAMP header (milliseconds since Unix epoch)
/// - METHOD: HTTP method, uppercase
/// - pathAndQuery: path plus query string, e.g. "/api/market/coins?page=1"
/// - sha256Hex(body): lowercase hex SHA-256 of the raw request body; empty body = SHA-256 of ""
///
/// X-SIGNATURE = lowercase hex HMAC-SHA256(secret, canonicalString).
/// On success the principal carries the user id (NameIdentifier), one "scope" claim per granted
/// scope (api_read / api_trade / api_withdraw) and a keyId claim.
/// </summary>
internal sealed partial class ApiKeyAuthenticationHandler(
    IOptionsMonitor<ApiKeyOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder urlEncoder,
    IServiceProvider serviceProvider
) : AuthenticationHandler<ApiKeyOptions>(options, loggerFactory, urlEncoder)
{
    public const string KeyIdClaimType = "keyId";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // The scheme is opt-in: requests without the key header are simply not authenticated here.
        var keyId = Request.Headers[ApiKeyAuthDefaults.KeyHeader].ToString();
        if (keyId.Length == 0)
        {
            return AuthenticateResult.NoResult();
        }

        var timestamp = Request.Headers[ApiKeyAuthDefaults.TimestampHeader].ToString();
        var signature = Request.Headers[ApiKeyAuthDefaults.SignatureHeader].ToString();
        if (timestamp.Length == 0 || signature.Length == 0)
        {
            return Reject("Missing timestamp or signature header.");
        }

        if (!long.TryParse(timestamp, out var timestampMs))
        {
            return Reject("Malformed timestamp header.");
        }

        var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (Math.Abs(nowMs - timestampMs) > Options.RecvWindowMilliseconds)
        {
            return Reject("Timestamp outside the receive window.");
        }

        var (key, secret) = await LoadKeyAsync(keyId);
        if (key is null || secret is null)
        {
            return Reject("Unknown or revoked API key.");
        }

        if (!key.IsIpAllowed(Context.Connection.RemoteIpAddress?.ToString()))
        {
            return Reject("Remote IP is not whitelisted for this API key.");
        }

        if (key.Requires2Fa && !await IsTwoFactorEnabledAsync(key.UserId))
        {
            return Reject("The API key requires two-factor authentication on the account.");
        }

        var canonical = await BuildCanonicalStringAsync(timestamp);
        var expected = ComputeHmacHex(secret, canonical);
        if (!FixedEqualsHex(expected, signature))
        {
            return Reject("Invalid request signature.");
        }

        try
        {
            await MarkUsedAsync(key, nowMs);
        }
        catch (Exception exception)
        {
            // Best-effort telemetry: never fail a valid request because of bookkeeping.
            Logger.MarkUsedFailed(exception);
        }

        return Success(key);
    }

    private async Task<(ApiKey? Key, string? Secret)> LoadKeyAsync(string keyId)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IApiKeyRepository>();
        var key = await repository.GetByKeyIdAsync(keyId, Context.RequestAborted);
        if (key is null || key.IsRevoked)
        {
            return (null, null);
        }

        var protector = scope.ServiceProvider.GetRequiredKeyedService<ISecretProtector>(SecretPurposes.ApiKey);
        var secret = protector.TryUnprotect(key.SecretCipher);
        return secret is null ? (null, null) : (key, secret);
    }

    private async Task<bool> IsTwoFactorEnabledAsync(Guid userId)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user?.TwoFactorEnabled ?? false;
    }

    private async Task MarkUsedAsync(ApiKey key, long nowMs)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IApiKeyRepository>();
        var fresh = await repository.GetByKeyIdAsync(key.KeyId, Context.RequestAborted);
        if (fresh is not null && !fresh.IsRevoked)
        {
            fresh.MarkUsed(DateTimeOffset.FromUnixTimeMilliseconds(nowMs));
            await repository.SaveChangesAsync(Context.RequestAborted);
        }
    }

    private async Task<string> BuildCanonicalStringAsync(string timestamp)
    {
        Request.EnableBuffering();
        string body;
        using (
            var reader = new StreamReader(
                Request.Body,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: false,
                bufferSize: 4096,
                leaveOpen: true
            )
        )
        {
            body = await reader.ReadToEndAsync(Context.RequestAborted);
        }

        Request.Body.Position = 0;

        var pathAndQuery = Request.Path.Value ?? "/";
        if (Request.QueryString.HasValue)
        {
            pathAndQuery += Request.QueryString.Value;
        }

        var bodyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
        return $"{timestamp}\n{Request.Method.ToUpperInvariant()}\n{pathAndQuery}\n{bodyHash}";
    }

    private static string ComputeHmacHex(string secret, string canonical)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }

    private static bool FixedEqualsHex(string expectedHex, string receivedHex)
    {
        if (receivedHex.Length != expectedHex.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(expectedHex),
            Convert.FromHexString(receivedHex)
        );
    }

    private AuthenticateResult Success(ApiKey key)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, key.UserId.ToString()),
            new(KeyIdClaimType, key.KeyId),
        };

        if (key.CanRead)
        {
            claims.Add(new Claim(ApiKeyScopes.ClaimType, ApiKeyScopes.Read));
        }

        if (key.CanTrade)
        {
            claims.Add(new Claim(ApiKeyScopes.ClaimType, ApiKeyScopes.Trade));
        }

        if (key.CanWithdraw)
        {
            claims.Add(new Claim(ApiKeyScopes.ClaimType, ApiKeyScopes.Withdraw));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return AuthenticateResult.Success(ticket);
    }

    private AuthenticateResult Reject(string message)
    {
        // The auth middleware turns a failed result into 401; the message is generic so it does not
        // leak whether the key exists, which scope failed, etc.
        Logger.ApiKeyRejected(message);
        return AuthenticateResult.Fail(message);
    }
}

internal static partial class ApiKeyAuthenticationLog
{
    [LoggerMessage(EventId = 2201, Level = LogLevel.Warning, Message = "API key authentication rejected: {Reason}")]
    public static partial void ApiKeyRejected(this ILogger logger, string reason);

    [LoggerMessage(EventId = 2202, Level = LogLevel.Warning, Message = "Failed to record API key last-use timestamp")]
    public static partial void MarkUsedFailed(this ILogger logger, Exception exception);
}
