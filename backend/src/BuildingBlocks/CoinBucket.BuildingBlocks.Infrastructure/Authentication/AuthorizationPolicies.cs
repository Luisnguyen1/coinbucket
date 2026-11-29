namespace CoinBucket.BuildingBlocks.Infrastructure.Authentication;

public static class AuthorizationPolicies
{
    public const string ApiKeyRead = "ApiKeyRead";
    public const string ApiKeyTrade = "ApiKeyTrade";
    public const string ApiKeyWithdraw = "ApiKeyWithdraw";
    public const string UserOrApiKeyRead = "UserOrApiKeyRead";
}
