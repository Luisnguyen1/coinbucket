using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Kyc.Application;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Reviews;
using CoinBucket.Modules.Kyc.Application.Verifications;
using CoinBucket.Modules.Kyc.Infrastructure.Database;
using CoinBucket.Modules.Kyc.Infrastructure.Providers;
using CoinBucket.Modules.Kyc.Infrastructure.Providers.Fake;
using CoinBucket.Modules.Kyc.Infrastructure.Providers.Sumsub;
using CoinBucket.Modules.Kyc.Infrastructure.Workers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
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

        services.AddOptions<SumsubOptions>().Bind(configuration.GetSection($"{KycOptions.SectionName}:Sumsub"));

        services.AddModuleDbContext<KycDbContext>(configuration, KycDbContext.Schema);
        services.AddScoped<IKycDbContext>(sp => sp.GetRequiredService<KycDbContext>());
        services.AddScoped<ILimitUsageStore, LimitUsageStore>();

        // Manual-review settings (KYC-004): claim window and provider dashboard deep link.
        var review = configuration.GetSection($"{KycOptions.SectionName}:Review").Get<ReviewOptions>()
            ?? new ReviewOptions();
        var dashboardTemplate = configuration.GetValue(
            $"{KycOptions.SectionName}:Sumsub:DashboardApplicantUrlTemplate",
            "https://cockpit.sumsub.com/checkus#/applicant/{0}/basicInfo"
        );
        services.AddSingleton(
            new KycReviewOptions
            {
                ClaimWindow = TimeSpan.FromMinutes(review.ClaimWindowMinutes),
                DashboardApplicantUrlTemplate = dashboardTemplate ?? string.Empty,
            }
        );

        // Recheck options for expiry worker (KYC-005)
        var recheck =
            configuration.GetSection($"{KycOptions.SectionName}:Recheck").Get<RecheckOptions>() ?? new RecheckOptions();
        services.AddSingleton(
            new KycRecheckOptions
            {
                Tier1Validity = TimeSpan.FromDays(recheck.Tier1ValidityDays),
                Tier2Validity = TimeSpan.FromDays(recheck.Tier2ValidityDays),
                ReminderDaysBefore = recheck.ReminderDaysBefore.Length == 0 ? [30, 7, 1] : recheck.ReminderDaysBefore,
                GracePeriodDays = recheck.GracePeriodDays,
            }
        );

        // Provider abstraction (KYC-002)
        var providerKind = configuration.GetValue($"{KycOptions.SectionName}:Provider", KycProviderKind.Simulated);

        // Provider levels mapping (tier -> levelName)
        var levels = new KycProviderLevels(
            configuration.GetValue($"{KycOptions.SectionName}:Sumsub:Levels:Tier1", "basic-kyc-level"),
            configuration.GetValue($"{KycOptions.SectionName}:Sumsub:Levels:Tier2", "advanced-kyc-level")
        );
        services.AddSingleton(levels);

        // Always register Sumsub provider for webhook parsing (KYC-002-BE2) and as active provider when selected.
        services.AddTransient<SumsubRequestSigner>();
        services
            .AddHttpClient<SumsubKycProvider>(client =>
            {
                var sumsub =
                    configuration.GetSection($"{KycOptions.SectionName}:Sumsub").Get<SumsubOptions>()
                    ?? new SumsubOptions();
                client.BaseAddress = new Uri(sumsub.BaseUrl);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("CoinBucket/1.0");
            })
            .AddHttpMessageHandler<SumsubRequestSigner>()
            .AddStandardResilienceHandler(options =>
            {
                options.Retry.MaxRetryAttempts = 2;
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
            });

        // Register provider based on configuration
        switch (providerKind)
        {
            case KycProviderKind.Sumsub:
                services.AddSingleton<IKycProvider>(sp => sp.GetRequiredService<SumsubKycProvider>());
                break;

            case KycProviderKind.Fake:
                services.AddSingleton<FakeKycProvider>();
                services.AddSingleton<IKycProvider>(sp => sp.GetRequiredService<FakeKycProvider>());
                break;

            case KycProviderKind.Simulated:
            default:
                services.AddSingleton<SimulatedKycProvider>();
                services.AddSingleton<IKycProvider>(sp => sp.GetRequiredService<SimulatedKycProvider>());
                break;
        }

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
        services.AddHostedService<KycExpiryWorker>();

        // Reconciliation worker (KYC-002-BE2)
        var reconciliation =
            configuration.GetSection($"{KycOptions.SectionName}:Reconciliation").Get<ReconciliationOptions>()
            ?? new ReconciliationOptions();
        if (reconciliation.IntervalMinutes > 0)
        {
            services.AddSingleton(reconciliation);
            services.AddHostedService<KycStatusReconciliationWorker>();
        }

        services
            .AddAuthorizationBuilder()
            .AddPolicy(KycAuthorizationPolicies.Admin, policy => policy.RequireRole("kyc-admin"));

        services.AddKycApplication();
        services.AddEndpoints(typeof(KycModule).Assembly);

        return services;
    }
}
