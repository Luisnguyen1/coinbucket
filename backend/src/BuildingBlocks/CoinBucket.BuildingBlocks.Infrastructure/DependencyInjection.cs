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
        services.AddScoped<IClientContext, ClientContext>();
        services.AddScoped<IEventBus, InProcessEventBus>();
        services.AddSingleton(TimeProvider.System);

        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = ctx =>
                ctx.ProblemDetails.Extensions.TryAdd("traceId", ctx.HttpContext.TraceIdentifier)
        );
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddCoinBucketAuthorization();

        return services;
    }
}

public static class RateLimitPolicies
{
    /// <summary>Fallback limit for auth endpoints that do not need a dedicated policy.</summary>
    public const string Auth = "auth";

    public const string AuthLogin = "auth-login";

    public const string AuthRegister = "auth-register";

    public const string AuthReset = "auth-reset";
}
