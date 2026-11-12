using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.PublicApi.Application.ListenKeys;
using CoinBucket.Modules.PublicApi.Application.RateLimiting;
using CoinBucket.Modules.PublicApi.Infrastructure.ListenKeys;
using CoinBucket.Modules.PublicApi.Infrastructure.RateLimiting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace CoinBucket.Modules.PublicApi.Infrastructure;

/// <summary>
/// The public trading API module (API-001/002/003): Binance-convention /api/v1 endpoints over the
/// Trading + Ledger modules, listen-key lifecycle, and Redis-backed weighted rate limiting. Stateless —
/// no schema and no DbContext; the only state (rate-limit counters, listen keys) lives in Redis.
/// </summary>
public static class PublicApiModule
{
    public static IServiceCollection AddPublicApiModule(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<PublicApiRateLimitOptions>()
            .Bind(configuration.GetSection(PublicApiRateLimitOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Redis multiplexer registered by the API host; a standalone fallback keeps engine-only hosts bootable.
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    EndPoints = { configuration.GetConnectionString("Redis")! },
                }
            )
        );

        services.AddSingleton<IRateLimitCounter, RedisRateLimitCounter>();
        services.AddSingleton<IListenKeyStore, RedisListenKeyStore>();
        services.AddSingleton<ListenKeyService>();
        services.AddSingleton<IListenKeyService>(sp => sp.GetRequiredService<ListenKeyService>());

        // Pipeline hook so the host's Program.cs stays untouched: the filter inserts the limiter in front
        // of every /api/v1 request (headers, 429/418) as soon as the module is registered.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IStartupFilter, PublicApiRateLimitStartupFilter>());

        services.AddEndpoints(typeof(PublicApiModule).Assembly);

        return services;
    }
}
