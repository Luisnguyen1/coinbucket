using System.Security.Claims;
using CoinBucket.Modules.Identity.Contracts;
using Microsoft.AspNetCore.Authorization;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

/// <summary>
/// Requirement for endpoints that accept either a user bearer session or an API key: keys must
/// additionally carry the "api_read" scope claim. Bearer sessions satisfy it directly.
/// </summary>
public sealed class ApiKeyReadScopeRequirement : IAuthorizationRequirement;

/// <summary>
/// Approves the request when the caller is a signed-in user (JWT bearer) or an API key whose
/// identity carries the "api_read" scope claim. The policy authenticates both schemes and merges
/// the principals, so <see cref="ClaimsPrincipal"/> identities are inspected by authentication type:
/// an identity of type "ApiKey" without the read scope stays forbidden.
/// </summary>
internal sealed class ApiKeyReadScopeAuthorizationHandler : AuthorizationHandler<ApiKeyReadScopeRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ApiKeyReadScopeRequirement requirement
    )
    {
        var apiKeyIdentity = context.User.Identities.FirstOrDefault(i =>
            i.AuthenticationType == ApiKeyAuthDefaults.Scheme
        );

        // Pure bearer session, or an API key with the read scope.
        if (apiKeyIdentity is null || apiKeyIdentity.HasClaim(ApiKeyScopes.ClaimType, ApiKeyScopes.Read))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
