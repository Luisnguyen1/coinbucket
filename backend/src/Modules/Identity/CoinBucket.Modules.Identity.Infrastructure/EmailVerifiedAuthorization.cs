using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Infrastructure;

public sealed class EmailVerifiedRequirement : IAuthorizationRequirement;

internal sealed class EmailVerifiedAuthorizationHandler(UserManager<User> userManager)
    : AuthorizationHandler<EmailVerifiedRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        EmailVerifiedRequirement requirement
    )
    {
        var sub =
            context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? context.User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(sub, out var userId))
        {
            return;
        }

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user?.EmailConfirmed == true)
        {
            context.Succeed(requirement);
        }
    }
}
