using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;

namespace CoinBucket.BuildingBlocks.Infrastructure.Authentication;

/// <summary>
/// Returns RFC 7807 problem details instead of an empty 403 when the <see cref="AuthorizationPolicies.EmailVerified"/>
/// policy fails, so clients can show a "verify your email" prompt.
/// </summary>
internal sealed class ProblemAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult
    )
    {
        if (
            authorizeResult.Forbidden
            && IsEmailVerifiedPolicy(policy)
            && context.User.Identity?.IsAuthenticated == true
        )
        {
            await Results
                .Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Confirm your email address before using this feature.",
                    extensions: new Dictionary<string, object?> { ["code"] = "Identity.EmailNotVerified" }
                )
                .ExecuteAsync(context);
            return;
        }

        await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
    }

    private static bool IsEmailVerifiedPolicy(AuthorizationPolicy policy) =>
        policy.Requirements.OfType<ClaimsAuthorizationRequirement>().Any(r => r.ClaimType == "email_verified");
}
