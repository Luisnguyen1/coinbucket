using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Events;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.BuildingBlocks.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBuildingBlocks(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IUserContext, UserContext>();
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
    /// <summary>Strict per-IP limit for credential endpoints (login, register, refresh).</summary>
    public const string Auth = "auth";

    /// <summary>Stricter per-IP limit for endpoints that trigger outbound email (forgot-password, resend).</summary>
    public const string AuthMail = "auth-mail";
}
