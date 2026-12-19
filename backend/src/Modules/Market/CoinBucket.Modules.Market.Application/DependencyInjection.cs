using CoinBucket.BuildingBlocks.Application;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Agent;
using CoinBucket.Modules.Market.Application.Agent.Tools;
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
        services.AddMarketAgent();
        return services;
    }

    private static void AddMarketAgent(this IServiceCollection services)
    {
        services.AddScoped<MarketAgent>();
        services.AddScoped<CoinResolver>();

        // Market data & analysis (public)
        services.AddScoped<IAgentTool, SearchCoinsTool>();
        services.AddScoped<IAgentTool, GetCoinOverviewTool>();
        services.AddScoped<IAgentTool, AnalyzeCoinTool>();
        services.AddScoped<IAgentTool, CompareCoinsTool>();
        services.AddScoped<IAgentTool, GetPriceHistoryTool>();
        services.AddScoped<IAgentTool, GetMarketOverviewTool>();
        services.AddScoped<IAgentTool, GetMarketSentimentTool>();
        services.AddScoped<IAgentTool, ScreenCoinsTool>();
        services.AddScoped<IAgentTool, ListCoinsTool>();
        services.AddScoped<IAgentTool, GetCategoriesTool>();
        services.AddScoped<IAgentTool, ConvertAmountTool>();
        services.AddScoped<IAgentTool, CalculateProfitLossTool>();
        services.AddScoped<IAgentTool, OpenPageTool>();

        // Personal (signed-in users only)
        services.AddScoped<IAgentTool, GetMyWatchlistTool>();
        services.AddScoped<IAgentTool, UpdateWatchlistTool>();
        services.AddScoped<IAgentTool, ListMyAlertsTool>();
        services.AddScoped<IAgentTool, CreatePriceAlertTool>();
        services.AddScoped<IAgentTool, DeletePriceAlertTool>();
    }
}
