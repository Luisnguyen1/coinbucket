using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Wallet.Application;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Infrastructure.Custody;
using CoinBucket.Modules.Wallet.Infrastructure.Database;
using CoinBucket.Modules.Wallet.Infrastructure.Workers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace CoinBucket.Modules.Wallet.Infrastructure;

/// <summary>Named authorization policies owned by the Wallet module; roles are seeded by the orchestrator (Identity).</summary>
public static class WalletAuthorizationPolicies
{
    /// <summary>Withdrawal review queue, approve/reject and reconciliation results (CUS-006/RCN-001).</summary>
    public const string Admin = "wallet-admin";
}

public static class WalletModule
{
    public static IServiceCollection AddWalletModule(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<WalletOptions>()
            .Bind(configuration.GetSection(WalletOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var wallet = configuration.GetSection(WalletOptions.SectionName).Get<WalletOptions>() ?? new WalletOptions();

        // Plain singletons bound from config; handlers inject them directly (Application avoids Options types).
        services.AddSingleton(new WithdrawalRiskSettings(wallet.Withdrawal.AutoApproveBelowUsd));
        services.AddSingleton<IUsdPriceSource>(new ConfiguredUsdPriceSource(wallet.Pricing.UsdPrices));

        services.AddModuleDbContext<WalletDbContext>(configuration, WalletDbContext.Schema);
        services.AddScoped<IWalletDbContext>(sp => sp.GetRequiredService<WalletDbContext>());

        // ADR-0007 swap point: replace the simulated adapter with the Fireblocks/BitGo implementation here.
        services.AddSingleton<SimulatedCustodyProvider>();
        services.AddSingleton<ICustodyProvider>(sp => sp.GetRequiredService<SimulatedCustodyProvider>());

        // Redis lease for the workers; reuses the multiplexer registered by the API when present.
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    EndPoints = { sp.GetRequiredService<IConfiguration>().GetConnectionString("Redis")! },
                }
            )
        );
        services.AddHostedService<SimulatedDepositWorker>();
        services.AddHostedService<WithdrawalProcessingWorker>();
        services.AddHostedService<ReconciliationWorker>();

        services
            .AddAuthorizationBuilder()
            .AddPolicy(WalletAuthorizationPolicies.Admin, policy => policy.RequireRole("wallet-admin"));

        services.AddWalletApplication();
        services.AddEndpoints(typeof(WalletModule).Assembly);

        return services;
    }
}
