using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Kyc.Application;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Infrastructure.Database;
using CoinBucket.Modules.Kyc.Infrastructure.Providers;
using CoinBucket.Modules.Kyc.Infrastructure.Workers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace CoinBucket.Modules.Kyc.Infrastructure;

/// <summary>Named authorization policies owned by the Kyc module; roles are seeded by the Identity module.</summary>
public static class KycAuthorizationPolicies
{
    /// <summary>Review queue and limits management (KYC-003/004).</summary>
    public const string Admin = "kyc-admin";
}

public static class KycModule
{
    public static IServiceCollection AddKycModule(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<KycOptions>()
            .Bind(configuration.GetSection(KycOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddModuleDbContext<KycDbContext>(configuration, KycDbContext.Schema);
        services.AddScoped<IKycDbContext>(sp => sp.GetRequiredService<KycDbContext>());

        // Plain singleton bound from config; handlers inject it directly (Application avoids Options types).
        var recheck =
            configuration.GetSection($"{KycOptions.SectionName}:Recheck").Get<RecheckOptions>() ?? new RecheckOptions();
        services.AddSingleton(new KycRecheckOptions { Validity = TimeSpan.FromDays(recheck.ValidityMonths) });

        services.AddSingleton<SimulatedKycProvider>();
        services.AddSingleton<IKycProvider>(sp => sp.GetRequiredService<SimulatedKycProvider>());

        // Redis lease for the recheck worker; reuses the multiplexer registered by the API when present.
        services.TryAddSingleton<IConnectionMultiplexer>(sp =>
            ConnectionMultiplexer.Connect(
                new ConfigurationOptions
                {
                    AbortOnConnectFail = false,
                    EndPoints = { sp.GetRequiredService<IConfiguration>().GetConnectionString("Redis")! },
                }
            )
        );
        services.AddHostedService<KycReverificationWorker>();

        services
            .AddAuthorizationBuilder()
            .AddPolicy(KycAuthorizationPolicies.Admin, policy => policy.RequireRole("kyc-admin"));

        services.AddKycApplication();
        services.AddEndpoints(typeof(KycModule).Assembly);

        return services;
    }
}
