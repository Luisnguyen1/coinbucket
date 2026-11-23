using CoinBucket.BuildingBlocks.Application;
using CoinBucket.Modules.Identity.Application.Auth.Login;
using CoinBucket.Modules.Identity.Application.Auth.Passkeys;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Application.Users;
using CoinBucket.Modules.Identity.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Identity.Application;

public static class DependencyInjection
{
    /// <summary>Registers the Identity module's application-layer services (called by AddIdentityModule).</summary>
    public static IServiceCollection AddIdentityApplication(this IServiceCollection services)
    {
        services.AddModuleApplication(typeof(DependencyInjection).Assembly);
        services.AddScoped<AccountEmailSender>();
        services.AddScoped<NewDeviceLoginAlerter>();
        services.AddScoped<TotpVerifier>();
        services.AddScoped<PasskeySecurityAlerter>();
        services.AddScoped<IIdentityApi, IdentityApi>();
        return services;
    }
}
