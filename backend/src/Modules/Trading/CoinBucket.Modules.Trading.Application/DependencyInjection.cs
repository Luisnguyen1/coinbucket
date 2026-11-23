using CoinBucket.BuildingBlocks.Application;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Trading.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTradingApplication(this IServiceCollection services)
    {
        services.AddModuleApplication(typeof(DependencyInjection).Assembly);
        return services;
    }
}
