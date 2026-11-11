using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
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

        // One shared multiplexer for the whole process: the Redis OTel instrumentation, the Market module's
        // distributed lock and anything else needing direct Redis access. The caches/backplane below keep
        // their own pooled connections, which is fine — they are not observable through the multiplexer.
        services.TryAddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));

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
            options.AddPolicy(
                RateLimitPolicies.Auth,
                http =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = authPermitLimit,
                            Window = TimeSpan.FromMinutes(1),
                        }
                    )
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

    public static WebApplication MapHealthEndpoints(this WebApplication app)
    {
        // Liveness: the process is up. Readiness: dependencies are reachable.
        app.MapHealthChecks("/health", new() { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new() { Predicate = check => check.Tags.Contains("ready") });
        return app;
    }
}
