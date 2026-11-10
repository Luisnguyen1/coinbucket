using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.BuildingBlocks.Infrastructure.Authentication;

/// <summary>Authorization policy names shared by every module.</summary>
public static class AuthorizationPolicies
{
    /// <summary>Requires the access token to carry <c>email_verified=true</c>.</summary>
    public const string EmailVerified = "EmailVerified";
}

public static class AuthorizationExtensions
{
    public static IServiceCollection AddCoinBucketAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
            options.AddPolicy(
                AuthorizationPolicies.EmailVerified,
                policy => policy.RequireClaim("email_verified", "true")
            )
        );

        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemAuthorizationResultHandler>();
        return services;
    }
}
