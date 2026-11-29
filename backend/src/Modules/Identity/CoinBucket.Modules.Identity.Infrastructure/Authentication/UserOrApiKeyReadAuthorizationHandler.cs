using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

public sealed class UserOrApiKeyReadRequirement : IAuthorizationRequirement;

internal sealed class UserOrApiKeyReadAuthorizationHandler : AuthorizationHandler<UserOrApiKeyReadRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, UserOrApiKeyReadRequirement requirement)
    {
        var apiKeyIdentity = context.User.Identities.FirstOrDefault(i => i.AuthenticationType == ApiKeyDefaults.Scheme);
        if (apiKeyIdentity is null)
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }

        if (apiKeyIdentity.HasClaim(ApiKeyDefaults.ScopeClaimType, ApiKeyDefaults.ReadScope))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
