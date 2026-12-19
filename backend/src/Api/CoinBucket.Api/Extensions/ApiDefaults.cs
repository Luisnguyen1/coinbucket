using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace CoinBucket.Api.Extensions;

public static class ApiDefaults
{
    public const string CorsPolicy = "frontend";
    private const string RedisConnectionStringName = "Redis";

    public static IServiceCollection AddApiDefaults(this IServiceCollection services, IConfiguration configuration)
    {
        var redis =
            configuration.GetConnectionString(RedisConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{RedisConnectionStringName}' is missing.");

        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.Converters.Add(new NormalizedDecimalConverter());
            // Numbers are numbers: don't accept "123" for numeric fields (also keeps OpenAPI types clean).
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        });

        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            options.AddSchemaTransformer<DecimalSchemaTransformer>();
        });

        // Trust X-Forwarded-* only from proxies the deployment explicitly lists.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders =
                ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;

            foreach (var cidr in configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
            {
                if (System.Net.IPNetwork.TryParse(cidr, out var network))
                {
                    options.KnownIPNetworks.Add(network);
                }
            }
        });

        // One shared multiplexer for the whole process: the Redis OTel instrumentation, the Market module's
        // distributed lock and anything else needing direct Redis access. The caches/backplane below keep
        // their own pooled connections, which is fine — they are not observable through the multiplexer.
        var multiplexer = ConnectionMultiplexer.Connect(redis);
        services.TryAddSingleton<IConnectionMultiplexer>(multiplexer);

        // Email confirmation / password reset tokens must stay valid across instances and restarts.
        services
            .AddDataProtection()
            .SetApplicationName("CoinBucket")
            .PersistKeysToStackExchangeRedis(multiplexer, "coinbucket:dataprotection-keys");

        // L1 in-memory + L2 Redis cache shared by all instances.
        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redis;
            options.InstanceName = "coinbucket:";
        });
        services.AddHybridCache();

        // Redis backplane so SignalR broadcasts reach clients connected to any instance.
        services
            .AddSignalR()
            .AddJsonProtocol(options =>
                options.PayloadSerializerOptions.Converters.Add(new NormalizedDecimalConverter())
            )
            .AddStackExchangeRedis(
                redis,
                options => options.Configuration.ChannelPrefix = RedisChannel.Literal("coinbucket")
            );

        services.AddCors(options =>
            options.AddPolicy(
                CorsPolicy,
                policy =>
                    policy
                        .WithOrigins(configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials()
            )
        );

        var authPermitLimit = configuration.GetValue("RateLimiting:AuthPermitsPerMinute", 10);
        var authMailPermitLimit = configuration.GetValue("RateLimiting:AuthMailPermitsPerMinute", 3);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await Results
                    .Problem(
                        statusCode: StatusCodes.Status429TooManyRequests,
                        title: "Too many requests. Please try again later.",
                        extensions: new Dictionary<string, object?> { ["code"] = "Identity.TooManyRequests" }
                    )
                    .ExecuteAsync(context.HttpContext);
            };

            AddPolicy(
                options,
                RateLimitPolicies.Auth,
                authPermitLimit,
                configuration.GetValue("RateLimiting:Auth:Default:WindowMinutes", 1)
            );
            AddPolicy(
                options,
                RateLimitPolicies.AuthLogin,
                configuration.GetValue("RateLimiting:Auth:Login:PermitLimit", 10),
                configuration.GetValue("RateLimiting:Auth:Login:WindowMinutes", 1)
            );
            AddPolicy(
                options,
                RateLimitPolicies.AuthRegister,
                configuration.GetValue("RateLimiting:Auth:Register:PermitLimit", 5),
                configuration.GetValue("RateLimiting:Auth:Register:WindowMinutes", 10)
            );
            AddPolicy(
                options,
                RateLimitPolicies.AuthReset,
                configuration.GetValue("RateLimiting:Auth:Reset:PermitLimit", 5),
                configuration.GetValue("RateLimiting:Auth:Reset:WindowMinutes", 15)
            );
            // Sensitive account-security and KYC operations: 20 per minute keyed by the signed-in user (fallback IP).
            options.AddPolicy(
                RateLimitPolicies.Sensitive,
                http =>
                {
                    var key =
                        http.User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                        ?? http.Connection.RemoteIpAddress?.ToString()
                        ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        key,
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }
                    );
                }
            );

            // AI agent runs fan out to external LLM calls: keyed by the signed-in user (fallback IP).
            var aiPermitLimit = configuration.GetValue("RateLimiting:Ai:PermitLimit", 12);
            options.AddPolicy(
                RateLimitPolicies.Ai,
                http =>
                {
                    var key =
                        (http.User?.GetUserId() is { } userId ? $"user:{userId}" : null)
                        ?? $"ip:{http.Connection.RemoteIpAddress}";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        key,
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = aiPermitLimit,
                            Window = TimeSpan.FromMinutes(1),
                        }
                    );
                }
            );

            options.AddPolicy(
                "ApiKey",
                http =>
                {
                    var key =
                        http.User.FindFirst(
                            CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.ApiKeyIdClaimType
                        )?.Value
                        ?? http.Request.Headers[
                                CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.ApiKeyHeader
                            ]
                            .ToString();
                    if (string.IsNullOrWhiteSpace(key))
                    {
                        key = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    }

                    return RateLimitPartition.GetFixedWindowLimiter(
                        key,
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = 1200, Window = TimeSpan.FromMinutes(1) }
                    );
                }
            );

            // Mail-triggering endpoints are stricter: every request can fan out to an SMTP send.
            options.AddPolicy(
                RateLimitPolicies.AuthMail,
                http =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = authMailPermitLimit,
                            Window = TimeSpan.FromMinutes(1),
                        }
                    )
            );
        });

        services
            .AddHealthChecks()
            .AddNpgSql(
                configuration.GetConnectionString(DatabaseExtensions.ConnectionStringName)!,
                name: "postgres",
                tags: ["ready"]
            )
            .AddRedis(redis, name: "redis", tags: ["ready"]);

        return services;
    }

    private static void AddPolicy(RateLimiterOptions options, string name, int permitLimit, int windowMinutes) =>
        options.AddPolicy(
            name,
            http =>
                RateLimitPartition.GetFixedWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromMinutes(windowMinutes),
                    }
                )
        );

    public static WebApplication MapHealthEndpoints(this WebApplication app)
    {
        // Liveness: the process is up. Readiness: dependencies are reachable.
        app.MapHealthChecks("/health", new() { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
        return app;
    }
}
