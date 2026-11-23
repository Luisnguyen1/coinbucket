using System.Security.Claims;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

/// <summary>
/// Enriches authenticated principals with role claims fetched fresh from the store (revoking a role
/// takes effect immediately, unlike baking roles into 15-minute access tokens). Results are cached
/// briefly per user so busy sessions do not query the roles table on every request.
/// </summary>
internal sealed partial class RolesClaimsTransformation(UserManager<User> userManager, HybridCache cache)
    : IClaimsTransformation
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not { IsAuthenticated: true })
        {
            return principal;
        }

        var sub = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (sub is null || !Guid.TryParse(sub, out _) || HasRole(principal))
        {
            return principal;
        }

        var roles = await cache.GetOrCreateAsync(
            $"identity:roles:{sub}",
            async _ =>
            {
                var user = await userManager.FindByIdAsync(sub);
                return user is null ? [] : await userManager.GetRolesAsync(user);
            },
            new HybridCacheEntryOptions { Expiration = CacheTtl, LocalCacheExpiration = CacheTtl }
        );

        if (roles.Count == 0)
        {
            return principal;
        }

        var extra = new ClaimsIdentity(
            roles.Select(role => new Claim(ClaimTypes.Role, role)),
            principal.Identity.AuthenticationType
        );
        return new ClaimsPrincipal([.. principal.Identities, extra]);
    }

    private static bool HasRole(ClaimsPrincipal principal) =>
        principal.Claims.Any(claim => claim.Type == ClaimTypes.Role);
}
