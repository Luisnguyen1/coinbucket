using CoinBucket.BuildingBlocks.Application;
using CoinBucket.Modules.Kyc.Application.Limits;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using CoinBucket.Modules.Kyc.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Kyc.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddKycApplication(this IServiceCollection services)
    {
        services.AddModuleApplication(typeof(DependencyInjection).Assembly);
        services.AddScoped<KycOutcomeProcessor>();
        services.AddScoped<ProviderResultApplier>();
        services.AddScoped<KycStatusChanger>();
        services.AddScoped<IKycApi, KycApi>();
        services.AddScoped<IKycLimitService, KycLimitService>();
        return services;
    }
}
