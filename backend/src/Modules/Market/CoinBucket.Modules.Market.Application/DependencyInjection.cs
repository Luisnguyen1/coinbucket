using CoinBucket.BuildingBlocks.Application;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Fx;
using CoinBucket.Modules.Market.Application.Sync;
using CoinBucket.Modules.Market.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Market.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddMarketApplication(this IServiceCollection services)
    {
        services.AddModuleApplication(typeof(DependencyInjection).Assembly);
        services.AddScoped<MarketDataSyncService>();
        services.AddScoped<CategorySyncService>();
        services.AddScoped<FxSyncService>();
        services.AddScoped<IFxService, CachedFxService>();
        services.AddScoped<IMarketApi, MarketApi>();
        return services;
    }
}
