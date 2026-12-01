using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.ApiKeys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

internal sealed partial class ApiKeyAuthenticationHandler(
    IOptionsMonitor<ApiKeyAuthenticationOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IApiKeyLookup lookup,
    IApiKeyReplayGuard replayGuard,
    IApiKeyLastUsedThrottle lastUsedThrottle,
    IApiKeyRepository repository,
    TimeProvider timeProvider
) : AuthenticationHandler<ApiKeyAuthenticationOptions>(options, loggerFactory, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var keyId = Request.Headers[ApiKeyDefaults.ApiKeyHeader].ToString();
        if (string.IsNullOrWhiteSpace(keyId))
        {
            return AuthenticateResult.NoResult();
        }

        var timestampRaw = Request.Headers[ApiKeyDefaults.TimestampHeader].ToString();
        var recvWindowRaw = Request.Headers[ApiKeyDefaults.RecvWindowHeader].ToString();
        var signature = Request.Headers[ApiKeyDefaults.SignatureHeader].ToString();

        if (!long.TryParse(timestampRaw, out var timestampMs))
        {
            return Fail("Identity.ApiKeyTimestampOutOfWindow", "Invalid API key timestamp.");
        }

        var recvWindow = ApiKeyDefaults.DefaultRecvWindowMilliseconds;
        if (!string.IsNullOrWhiteSpace(recvWindowRaw))
        {
            if (!int.TryParse(recvWindowRaw, out recvWindow) || recvWindow <= 0 || recvWindow > ApiKeyDefaults.MaxRecvWindowMilliseconds)
            {
                return Fail("Identity.ApiKeyTimestampOutOfWindow", "Invalid API key recv window.");
            }
        }

        var now = timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
        if (timestampMs > now + 1000 || Math.Abs(now - timestampMs) > recvWindow)
        {
            return Fail("Identity.ApiKeyTimestampOutOfWindow", "API key timestamp is outside recv window.");
        }

        var entry = await lookup.GetAsync(keyId, Context.RequestAborted);
        var key = entry?.ApiKey;
        if (key is null || key.RevokedAt is not null || key.IsExpired(timeProvider.GetUtcNow()))
        {
            return Fail("Identity.InvalidApiKey", "Invalid API key.");
        }

        var remoteIp = Context.Connection.RemoteIpAddress?.ToString();
        if (!ApiKeyIpWhitelist.IsAllowed(key.IpWhitelist, remoteIp))
        {
            return ForbidFail("Identity.ApiKeyIpNotAllowed", "API key IP is not allowed.");
        }

        var bodyResult = await TryReadBodyAsync();
        if (!bodyResult.Ok)
        {
            return Fail("Identity.InvalidApiKeySignature", "Invalid API key request body.");
        }

        var canonical = ApiKeySignature.BuildCanonicalString(timestampRaw, Request.Method, Request.Path.Value ?? "/", Request.QueryString.Value, bodyResult.Body);
        var expected = ApiKeySignature.ComputeHex(entry!.SecretPlaintext, canonical);
        if (!ApiKeySignature.FixedEqualsHex(expected, signature))
        {
            return Fail("Identity.InvalidApiKeySignature", "Invalid API key signature.");
        }

        if (!await replayGuard.TryReserveAsync(key.KeyId, signature.ToLowerInvariant(), recvWindow, Context.RequestAborted))
        {
            return Fail("Identity.ApiKeyReplay", "API key signature replay detected.");
        }

        await TryMarkLastUsedAsync(key, remoteIp);

        var principal = ApiKeyPrincipalFactory.Create(key, Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    private async Task<(bool Ok, string Body)> TryReadBodyAsync()
    {
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body, Encoding.UTF8, false, 4096, leaveOpen: true);
        var chars = new char[4096];
        var total = 0;
        var sb = new StringBuilder();
        int read;
        while ((read = await reader.ReadAsync(chars.AsMemory(), Context.RequestAborted)) > 0)
        {
            total += Encoding.UTF8.GetByteCount(chars, 0, read);
            if (total > 1024 * 1024)
            {
                Request.Body.Position = 0;
                return (false, string.Empty);
            }

            sb.Append(chars, 0, read);
        }

        Request.Body.Position = 0;
        return (true, sb.ToString());
    }

    private AuthenticateResult Fail(string code, string message)
    {
        Context.Items["ApiKeyAuthError"] = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Detail = message,
            Extensions = { ["code"] = code },
        };
        return AuthenticateResult.Fail(message);
    }

    private AuthenticateResult ForbidFail(string code, string message)
    {
        Context.Items["ApiKeyAuthError"] = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Forbidden",
            Detail = message,
            Extensions = { ["code"] = code },
        };
        return AuthenticateResult.Fail(message);
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (Context.Items["ApiKeyAuthError"] is ProblemDetails problem)
        {
            Response.StatusCode = problem.Status ?? StatusCodes.Status401Unauthorized;
            return Response.WriteAsJsonAsync(problem);
        }

        Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "API key authentication required.",
                Extensions = { ["code"] = "Identity.InvalidApiKey" },
            }
        );
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = "API key does not have required scope.",
                Extensions = { ["code"] = "Identity.ApiKeyForbidden" },
            }
        );
    }

    private async Task TryMarkLastUsedAsync(ApiKey key, string? remoteIp)
    {
        if (!await lastUsedThrottle.TryMarkAsync(key.Id, Context.RequestAborted))
        {
            return;
        }

        var dbKey = await repository.GetAsync(key.Id, key.UserId, Context.RequestAborted);
        if (dbKey is null)
        {
            return;
        }

        dbKey.MarkUsed(timeProvider.GetUtcNow(), remoteIp);
        await repository.SaveChangesAsync(Context.RequestAborted);
    }
}
