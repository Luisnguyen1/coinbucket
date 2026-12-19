using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Events;
using CoinBucket.BuildingBlocks.Infrastructure.GeoIp;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoinBucket.BuildingBlocks.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBuildingBlocks(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IUserContext, UserContext>();
        services.AddScoped<IClientContext, ClientContext>();
        // GeoIp:DatabasePath is optional. A missing file (MaxMind files are not committed) must not
        // stop startup: sessions then store null country/city.
        services.AddSingleton<IGeoIpLocator>(sp =>
        {
            var path = sp.GetService<IConfiguration>()?.GetValue<string>("GeoIp:DatabasePath");
            return string.IsNullOrWhiteSpace(path) || !File.Exists(path)
                ? new NullGeoIpLocator()
                : new MaxMindGeoIpLocator(path, sp.GetRequiredService<ILogger<MaxMindGeoIpLocator>>());
        });
        services.AddScoped<IEventBus, InProcessEventBus>();
        services.AddSingleton(TimeProvider.System);

        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = ctx =>
                ctx.ProblemDetails.Extensions.TryAdd("traceId", ctx.HttpContext.TraceIdentifier)
        );
        services.AddExceptionHandler<GlobalExceptionHandler>();

        return services;
    }
}

public static class RateLimitPolicies
{
    /// <summary>Fallback limit for auth endpoints that do not need a dedicated policy.</summary>
    public const string Auth = "auth";

    /// <summary>Stricter per-IP limit for endpoints that trigger outbound email (forgot-password, resend).</summary>
    public const string AuthMail = "auth-mail";

    /// <summary>Per-IP limit for the credential endpoints (login, refresh).</summary>
    public const string AuthLogin = "auth-login";

    /// <summary>Per-IP limit for account creation; tighter than login to curb bulk sign-ups.</summary>
    public const string AuthRegister = "auth-register";

    /// <summary>Per-IP limit for password reset requests.</summary>
    public const string AuthReset = "auth-reset";

    /// <summary>Per-user limit for sensitive account-security operations (2FA).</summary>
    public const string Sensitive = "sensitive";

    /// <summary>Per-user (fallback IP) limit for AI agent runs, which call external LLMs.</summary>
    public const string Ai = "ai";
}
