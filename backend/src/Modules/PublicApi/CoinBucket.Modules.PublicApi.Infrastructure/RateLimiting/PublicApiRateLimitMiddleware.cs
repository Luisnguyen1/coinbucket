using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.Modules.PublicApi.Application.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.PublicApi.Infrastructure.RateLimiting;

/// <summary>Header every /api/v1 response carries: the weight consumed in the current minute (API-003).</summary>
public static class UsedWeightHeader
{
    public const string Name = "X-MBX-USED-WEIGHT-1M";
}

/// <summary>
/// Weighted rate limiting for every /api/v1/* request (API-003), Binance-convention:
/// - budget per API key id when X-API-KEY is present (failed signatures included — brute forcing a key
///   still burns the attacker's own budget), per client IP otherwise;
/// - Redis fixed 60s window of the request's weight (see <see cref="ApiWeights"/>);
/// - X-MBX-USED-WEIGHT-1M on every response (429 included; a 418 block carries only Retry-After);
/// - over budget → 429 + Retry-After; a third 429 inside the offense window → 418 block for 2 minutes.
/// Fail-open when Redis is unavailable: the exchange stays reachable, the limiter reports the failure.
/// </summary>
internal sealed partial class PublicApiRateLimitMiddleware(
    RequestDelegate next,
    IRateLimitCounter counter,
    IOptions<PublicApiRateLimitOptions> options,
    ILogger<PublicApiRateLimitMiddleware> logger
)
{
    private const string RoutePrefix = "/api/v1";

    public async Task InvokeAsync(HttpContext context)
    {
        if (
            !context.Request.Path.StartsWithSegments(RoutePrefix, StringComparison.OrdinalIgnoreCase)
            || context.RequestServices is null
        )
        {
            await next(context);
            return;
        }

        var (scope, identity, limit) = ResolveCaller(context);
        try
        {
            var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var blockTtl = await counter.GetBlockTtlAsync(scope, identity, context.RequestAborted);
            if (blockTtl > 0)
            {
                await RejectAsync(
                    context,
                    StatusCodes.Status418ImATeapot,
                    RateLimitPolicy.RemainingBlockSeconds(blockTtl)
                );
                return;
            }

            var weight = WeightOf(context);
            var used = await counter.AddWeightAsync(
                scope,
                identity,
                RateLimitPolicy.WindowOf(nowMs),
                weight,
                context.RequestAborted
            );
            context.Response.Headers[UsedWeightHeader.Name] = used.ToString(
                System.Globalization.CultureInfo.InvariantCulture
            );

            var decision = RateLimitPolicy.Evaluate(used, limit, nowMs);
            if (decision.Verdict == RateLimitVerdict.TooManyRequests)
            {
                var offenses = await counter.AddOffenseAsync(scope, identity, context.RequestAborted);
                if (RateLimitPolicy.ShouldBlock(offenses))
                {
                    await counter.BlockAsync(scope, identity, RateLimitPolicy.BlockSeconds, context.RequestAborted);
                    LogRepeatOffenderBlocked(logger, scope);
                }

                await RejectAsync(context, StatusCodes.Status429TooManyRequests, decision.RetryAfterSeconds);
                return;
            }
        }
        catch (RedisException exception)
        {
            // Fail-open: availability of the public API beats strictness of the limiter.
            LogCounterFailed(logger, exception);
        }

        await next(context);
    }

    private (string Scope, string Identity, long Limit) ResolveCaller(HttpContext context)
    {
        var keyId = context.Request.Headers[ApiKeyDefaults.ApiKeyHeader].ToString();
        if (keyId.Length > 0)
        {
            return ("key", keyId, options.Value.KeyWeightPerMinute);
        }

        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return ("ip", ip, options.Value.IpWeightPerMinute);
    }

    private static int WeightOf(HttpContext context)
    {
        var query = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, values) in context.Request.Query)
        {
            query[key] = values.Count > 0 ? values[0] : null;
        }

        return ApiWeights.Resolve(context.Request.Method, context.Request.Path.Value ?? "/", query);
    }

    private static async Task RejectAsync(HttpContext context, int statusCode, int retryAfterSeconds)
    {
        context.Response.StatusCode = statusCode;
        context.Response.Headers.RetryAfter = retryAfterSeconds.ToString(
            System.Globalization.CultureInfo.InvariantCulture
        );
        await context.Response.WriteAsJsonAsync(
            new
            {
                code = statusCode == StatusCodes.Status429TooManyRequests ? -1003 : -1002,
                msg = "Too many requests.",
            },
            context.RequestAborted
        );
    }

    [LoggerMessage(
        EventId = 2501,
        Level = LogLevel.Warning,
        Message = "Rate limit: {Scope} caller blocked for 2 minutes (repeat offender)"
    )]
    private static partial void LogRepeatOffenderBlocked(ILogger logger, string scope);

    [LoggerMessage(EventId = 2502, Level = LogLevel.Error, Message = "Rate limit counter unavailable; failing open")]
    private static partial void LogCounterFailed(ILogger logger, Exception exception);
}

/// <summary>
/// Hooks the limiter into the pipeline without touching the host's Program.cs: IStartupFilter runs during
/// app.Build(), inserting the middleware at the very front of the chain (before routing, so it also
/// covers 404s under /api/v1).
/// </summary>
internal sealed class PublicApiRateLimitStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            app.UseMiddleware<PublicApiRateLimitMiddleware>();
            next(app);
        };
}
