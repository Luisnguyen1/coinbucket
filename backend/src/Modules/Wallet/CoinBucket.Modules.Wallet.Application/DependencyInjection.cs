using CoinBucket.BuildingBlocks.Application;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Application.Deposits;
using CoinBucket.Modules.Wallet.Application.Reconciliation;
using CoinBucket.Modules.Wallet.Application.Withdrawals;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Wallet.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddWalletApplication(this IServiceCollection services)
    {
        services.AddModuleApplication(typeof(DependencyInjection).Assembly);
        services.AddScoped<DepositProcessor>();
        services.AddScoped<WithdrawalProcessor>();
        services.AddScoped<ReconciliationRunner>();
        return services;
    }
}
