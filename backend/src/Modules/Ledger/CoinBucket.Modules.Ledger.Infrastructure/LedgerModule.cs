using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Ledger.Application;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Infrastructure.Database;
using CoinBucket.Modules.Ledger.Infrastructure.Workers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace CoinBucket.Modules.Ledger.Infrastructure;

/// <summary>Named authorization policies owned by the Ledger module; roles are seeded by the orchestrator (Identity).</summary>
public static class LedgerAuthorizationPolicies
{
    /// <summary>Adjustment maker-checker endpoints and integrity results (LED-004/005).</summary>
    public const string Admin = "ledger-admin";
}

public static class LedgerModule
{
    public static IServiceCollection AddLedgerModule(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<LedgerOptions>()
            .Bind(configuration.GetSection(LedgerOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddModuleDbContext<LedgerDbContext>(configuration, LedgerDbContext.Schema);
        services.AddScoped<ILedgerDbContext>(sp => sp.GetRequiredService<LedgerDbContext>());
        services.AddScoped<ILedgerPostingService, Journal.LedgerPostingService>();

        // Redis lease for the integrity worker; reuses the multiplexer registered by the API when present.
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    EndPoints = { sp.GetRequiredService<IConfiguration>().GetConnectionString("Redis")! },
                }
            )
        );
        services.AddHostedService<LedgerIntegrityWorker>();

        services
            .AddAuthorizationBuilder()
            .AddPolicy(LedgerAuthorizationPolicies.Admin, policy => policy.RequireRole("ledger-admin"));

        services.AddLedgerApplication();
        services.AddEndpoints(typeof(LedgerModule).Assembly);

        // LED-003: registers IIdempotencyStore + the Idempotency-Key endpoint filter for every module.
        services.AddIdempotency();

        return services;
    }
}
