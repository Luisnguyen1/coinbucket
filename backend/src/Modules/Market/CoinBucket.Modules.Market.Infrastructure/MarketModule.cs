using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Market.Application;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Infrastructure.Ai;
using CoinBucket.Modules.Market.Infrastructure.Database;
using CoinBucket.Modules.Market.Infrastructure.Locking;
using CoinBucket.Modules.Market.Infrastructure.Providers;
using CoinBucket.Modules.Market.Infrastructure.RealTime;
using CoinBucket.Modules.Market.Infrastructure.Workers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace CoinBucket.Modules.Market.Infrastructure;

public static class MarketModule
{
    public static IServiceCollection AddMarketModule(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(MarketDataOptions.SectionName);
        services
            .AddOptions<MarketDataOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .Validate(o => o.Fx.Currencies.Length > 0, "MarketData:Fx:Currencies must contain at least USD.")
            .Validate(
                o => o.Leadership.RenewSeconds < o.Leadership.LeaseSeconds,
                "Leadership renewal must be more frequent than the lease."
            )
            .ValidateOnStart();
        var options = section.Get<MarketDataOptions>() ?? new MarketDataOptions();

        services
            .AddOptions<MarketReadsOptions>()
            .Bind(configuration.GetSection(MarketReadsOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var openRouterSection = configuration.GetSection(OpenRouterOptions.SectionName);
        services.AddOptions<OpenRouterOptions>().Bind(openRouterSection).ValidateDataAnnotations().ValidateOnStart();
        var openRouterOptions = openRouterSection.Get<OpenRouterOptions>() ?? new OpenRouterOptions();

        services.AddHttpClient<IOpenRouterClient, OpenRouterClient>(client =>
        {
            var baseUrl = openRouterOptions.BaseUrl.TrimEnd('/') + "/";
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(openRouterOptions.TimeoutSeconds);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CoinBucket/1.0");
            client.DefaultRequestHeaders.Add("HTTP-Referer", "https://coinbucket.local");
            client.DefaultRequestHeaders.Add("X-Title", "CoinBucket Crypto Intelligence");
            if (!string.IsNullOrWhiteSpace(openRouterOptions.ApiKey))
            {
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                    "Bearer",
                    openRouterOptions.ApiKey
                );
            }
        });

        services.AddModuleDbContext<MarketDbContext>(configuration, MarketDbContext.Schema);
        services.AddScoped<IMarketDbContext>(sp => sp.GetRequiredService<MarketDbContext>());
        services.AddScoped<ICandleReader, TimescaleCandleReader>();
        services.AddScoped<ISparklineReader, TimescaleSparklineReader>();
        services.AddScoped<TimescaleMaintenance>();
        services.AddSingleton<SignalRTickerPublisher>();
        services.AddSingleton<ITickerPublisher>(sp => sp.GetRequiredService<SignalRTickerPublisher>());
        services.AddSingleton<ITickerSnapshotStore>(sp => sp.GetRequiredService<SignalRTickerPublisher>());
        services.AddScoped<Application.Alerts.IPriceAlertEvaluator, Application.Alerts.PriceAlertEvaluator>();

        // Redis lock for single-instance ingestion (MKT-005). Reuses the multiplexer registered by the API's
        // AddStackExchangeRedisCache; if none exists, register one on the shared Redis connection string.
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    EndPoints = { sp.GetRequiredService<IConfiguration>().GetConnectionString("Redis")! },
                }
            )
        );
        services.AddSingleton<RedisDistributedLock>();

        // FX: live provider in CoinGecko mode, fixed offline rates when Simulated; fixed is also the fallback.
        services.AddSingleton<FixedFxRateProvider>();
        if (options.Provider == MarketDataProviderKind.Simulated)
        {
            services.AddSingleton<IFxRateProvider>(sp => sp.GetRequiredService<FixedFxRateProvider>());
        }
        else
        {
            services
                .AddHttpClient<IFxRateProvider, ErApiFxRateProvider>(client =>
                {
                    client.BaseAddress = new Uri(options.Fx.ErApiBaseUrl);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("CoinBucket/1.0");
                })
                .AddStandardResilienceHandler();
        }

        switch (options.Provider)
        {
            case MarketDataProviderKind.Simulated:
                services.AddSingleton<IMarketDataProvider, SimulatedMarketDataProvider>();
                break;
            default:
                services
                    .AddHttpClient<IMarketDataProvider, CoinGeckoMarketDataProvider>(client =>
                    {
                        client.BaseAddress = new Uri(options.CoinGecko.BaseUrl);
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("CoinBucket/1.0");
                        if (!string.IsNullOrWhiteSpace(options.CoinGecko.ApiKey))
                        {
                            client.DefaultRequestHeaders.Add("x-cg-demo-api-key", options.CoinGecko.ApiKey);
                        }
                    })
                    .AddStandardResilienceHandler();
                break;
        }

        services.AddHostedService<MarketDataSyncWorker>();
        services.AddHostedService<FxRateSyncWorker>();

        services.AddMarketApplication();
        services.AddEndpoints(typeof(MarketModule).Assembly);

        return services;
    }
}
