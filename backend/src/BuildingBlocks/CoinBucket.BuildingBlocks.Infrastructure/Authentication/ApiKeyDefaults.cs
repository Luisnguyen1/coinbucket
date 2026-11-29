namespace CoinBucket.BuildingBlocks.Infrastructure.Authentication;

public static class ApiKeyDefaults
{
    public const string Scheme = "ApiKey";
    public const string ApiKeyHeader = "X-CB-APIKEY";
    public const string TimestampHeader = "X-CB-TIMESTAMP";
    public const string RecvWindowHeader = "X-CB-RECV-WINDOW";
    public const string SignatureHeader = "X-CB-SIGNATURE";

    public const string AuthenticationClaimType = "cb_auth";
    public const string ApiKeyIdClaimType = "cb_api_key_id";
    public const string ScopeClaimType = "cb_scope";

    public const string ReadScope = "read";
    public const string TradeScope = "trade";
    public const string WithdrawScope = "withdraw";

    public const int DefaultRecvWindowMilliseconds = 5000;
    public const int MaxRecvWindowMilliseconds = 60000;
}
