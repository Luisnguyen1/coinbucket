using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Market.Application;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Infrastructure.Database;
using CoinBucket.Modules.Market.Infrastructure.Providers;
using CoinBucket.Modules.Market.Infrastructure.RealTime;
using CoinBucket.Modules.Market.Infrastructure.Workers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Market.Infrastructure;

public static class MarketModule
{
    public static IServiceCollection AddMarketModule(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(MarketDataOptions.SectionName);
        services.AddOptions<MarketDataOptions>().Bind(section).ValidateDataAnnotations().ValidateOnStart();
        var options = section.Get<MarketDataOptions>() ?? new MarketDataOptions();

        services.AddModuleDbContext<MarketDbContext>(configuration, MarketDbContext.Schema);
        services.AddScoped<IMarketDbContext>(sp => sp.GetRequiredService<MarketDbContext>());
        services.AddScoped<ICandleReader, TimescaleCandleReader>();
        services.AddSingleton<ITickerPublisher, SignalRTickerPublisher>();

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

        services.AddMarketApplication();
        services.AddEndpoints(typeof(MarketModule).Assembly);

        return services;
    }
}
