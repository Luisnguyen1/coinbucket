using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using CoinBucket.Modules.Trading.Infrastructure.MarketData;
using CoinBucket.Modules.Trading.Infrastructure.Persistence;
using CoinBucket.Modules.Trading.Infrastructure.Projections;
using CoinBucket.Modules.Trading.Infrastructure.RealTime;
using CoinBucket.Modules.Trading.Infrastructure.Workers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CoinBucket.Modules.Trading.Infrastructure;

/// <summary>Named authorization policies owned by the Trading module; roles are seeded by the orchestrator.</summary>
public static class TradingAuthorizationPolicies
{
    /// <summary>Pair and fee schedule management (TRD-001/TRD-008, ADX-001).</summary>
    public const string Admin = "trading-admin";
}

public static class TradingModule
{
    public static IServiceCollection AddTradingModule(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<TradingEngineOptions>()
            .Bind(configuration.GetSection(TradingEngineOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The host is a singleton, so persistence goes through a DbContext factory; the scoped registration
        // AddDbContextFactory provides keeps `MigrateDatabaseAsync<TradingDbContext>` working for the host.
        var connectionString =
            configuration.GetConnectionString(DatabaseExtensions.ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{DatabaseExtensions.ConnectionStringName}' is missing."
            );
        services.AddDbContextFactory<TradingDbContext>(options =>
            options
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", TradingDbContext.Schema)
                )
                .UseSnakeCaseNamingConvention()
        );
        services.AddScoped<ITradingDbContext>(sp => sp.GetRequiredService<TradingDbContext>());

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ICommandLogStore, CommandLogStore>();
        services.AddSingleton<IEngineSnapshotStore, SnapshotStore>();
        services.AddSingleton<EngineRecoveryService>();
        services.AddSingleton<EngineHostLog>();
        services.AddSingleton<TradingEngineHost>();
        services.AddSingleton<TradingPairStartupRegistrar>();
        services.AddSingleton<IPairEngineRegistrar, PairEngineRegistrar>();
        services.AddSingleton<ICommandGateway, CommandGateway>();

        // Event sink: the real projection pipeline (settlement, market data, pushes) is the default. The
        // engine-agent contract is "register your own IEngineEventSink BEFORE AddTradingModule to override
        // the NoOp" — honored by not registering ours when a sink is already present. The projection takes
        // only singleton dependencies (scoped cross-module APIs resolve inside per-batch scopes), so it
        // constructs safely even in engine-only test hosts.
        if (!services.Any(d => d.ServiceType == typeof(IEngineEventSink)))
        {
            services.AddSingleton<IEngineEventSink>(sp => sp.GetRequiredService<TradingProjectionService>());
        }

        services.TryAddSingleton<IEngineEventSink, NoOpEngineEventSink>();
        services.AddSingleton<TradingProjectionService>();
        services.AddSingleton<TradeSettlementService>();
        services.AddScoped<SettlementRetryService>();
        services.AddSingleton<EngineOutcomeAwaiter>();
        services.AddSingleton<IEngineOutcomeAwaiter>(sp => sp.GetRequiredService<EngineOutcomeAwaiter>());

        // ADX-002: số liệu vận hành engine + ngưỡng cảnh báo cho dashboard sàn.
        services.AddSingleton<IEngineStatsProvider, EngineStatsProvider>();
        services
            .AddOptions<Application.Ops.OpsAlertOptions>()
            .Bind(configuration.GetSection(Application.Ops.OpsAlertOptions.SectionName));

        // Market data + real-time (MDX).
        services.AddSingleton<ExchangeMarketState>();
        services.AddSingleton<IExchangeMarketData>(sp => sp.GetRequiredService<ExchangeMarketState>());
        services.AddSingleton<ExchangePushService>();

        // Redis lease for the leader-gated workers; reuses the multiplexer registered by the API host.
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    EndPoints = { configuration.GetConnectionString("Redis")! },
                }
            )
        );

        services.AddHostedService<TradingEngineHostedService>();
        services.AddHostedService<TradingOpsAlertWorker>();
        services.AddHostedService<MarketDataPublisherWorker>();
        services.AddHostedService<SettlementRetryWorker>();
        services.AddHostedService<FeeTierRecalcWorker>();
        services.AddHostedService<DemoMarketMakerWorker>();
        services.AddHostedService<PortfolioSnapshotWorker>();

        // GRW-003: portfolio snapshots (Application service; per-user capture through the scoped UoW).
        services.AddScoped<Application.Portfolio.PortfolioSnapshotService>();

        // PRD-001: convert quotes live in-memory, single-use and short-lived.
        services.AddSingleton<Application.Convert.IConvertQuoteStore, Application.Convert.ConvertQuoteStore>();
        services
            .AddOptions<Application.Convert.ConvertQuoteOptions>()
            .Bind(configuration.GetSection(Application.Convert.ConvertQuoteOptions.SectionName));

        services
            .AddAuthorizationBuilder()
            .AddPolicy(TradingAuthorizationPolicies.Admin, policy => policy.RequireRole("trading-admin"));

        services.AddTradingApplication();
        // Cross-module surface (API-001): scoped facades delegating to the same handlers the web API uses.
        services.AddScoped<ITradingOrdersApi, Application.Facades.TradingOrdersApi>();
        services.AddScoped<ITradingMarketDataApi, Application.Facades.TradingMarketDataApi>();
        services.AddScoped<Application.Fees.FeeResolver>();
        services.AddEndpoints(typeof(TradingModule).Assembly);

        return services;
    }
}
