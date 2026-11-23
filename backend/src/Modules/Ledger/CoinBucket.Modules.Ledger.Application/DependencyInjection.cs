using CoinBucket.BuildingBlocks.Application;
using CoinBucket.Modules.Ledger.Application.Balances;
using CoinBucket.Modules.Ledger.Application.Integrity;
using CoinBucket.Modules.Ledger.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Ledger.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddLedgerApplication(this IServiceCollection services)
    {
        services.AddModuleApplication(typeof(DependencyInjection).Assembly);
        services.AddScoped<AccountProvisioner>();
        services.AddScoped<GetBalancesHandler>();
        services.AddScoped<IntegrityCheckRunner>();
        services.AddScoped<ILedgerApi, LedgerApi>();
        return services;
    }
}
