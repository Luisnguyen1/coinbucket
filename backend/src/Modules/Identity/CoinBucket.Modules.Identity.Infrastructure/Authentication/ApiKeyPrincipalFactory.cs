using System.Security.Claims;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.Modules.Identity.Domain.ApiKeys;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

internal static class ApiKeyPrincipalFactory
{
    public static ClaimsPrincipal Create(ApiKey key, string scheme)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, key.UserId.ToString()),
            new("sub", key.UserId.ToString()),
            new(ApiKeyDefaults.AuthenticationClaimType, "api_key"),
            new(ApiKeyDefaults.ApiKeyIdClaimType, key.KeyId),
        };

        if (key.Scopes.HasFlag(ApiKeyScopes.Read))
        {
            claims.Add(new Claim(ApiKeyDefaults.ScopeClaimType, ApiKeyDefaults.ReadScope));
        }

        if (key.Scopes.HasFlag(ApiKeyScopes.Trade))
        {
            claims.Add(new Claim(ApiKeyDefaults.ScopeClaimType, ApiKeyDefaults.TradeScope));
            claims.Add(new Claim(ApiKeyDefaults.ScopeClaimType, ApiKeyDefaults.ReadScope));
        }

        if (key.Scopes.HasFlag(ApiKeyScopes.Withdraw))
        {
            claims.Add(new Claim(ApiKeyDefaults.ScopeClaimType, ApiKeyDefaults.WithdrawScope));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims.DistinctBy(c => c.Type + ":" + c.Value), scheme));
    }
}
