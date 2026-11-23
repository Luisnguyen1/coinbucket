using CoinBucket.BuildingBlocks.Application;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Audit.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddAuditApplication(this IServiceCollection services)
    {
        services.AddModuleApplication(typeof(DependencyInjection).Assembly);
        return services;
    }
}
