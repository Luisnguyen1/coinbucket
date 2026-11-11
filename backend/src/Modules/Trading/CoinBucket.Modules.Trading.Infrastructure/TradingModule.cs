using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using CoinBucket.Modules.Trading.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Trading.Infrastructure;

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

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ICommandLogStore, CommandLogStore>();
        services.AddSingleton<IEngineSnapshotStore, SnapshotStore>();
        services.AddSingleton<EngineRecoveryService>();
        services.AddSingleton<EngineHostLog>();
        services.AddSingleton<TradingEngineHost>();
        services.TryAddSingleton<IEngineEventSink, NoOpEngineEventSink>();
        services.AddSingleton<ICommandGateway, CommandGateway>();
        services.AddHostedService<TradingEngineHostedService>();

        services.AddTradingApplication();

        return services;
    }
}
