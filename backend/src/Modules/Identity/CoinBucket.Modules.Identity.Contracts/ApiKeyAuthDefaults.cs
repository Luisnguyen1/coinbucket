namespace CoinBucket.Modules.Identity.Contracts;

/// <summary>
/// Shared names for the API-key authentication scheme (SEC-005). The public trading API
/// (later waves) protects its endpoints with the "ApiKey" scheme and the scope policies below.
/// </summary>
public static class ApiKeyAuthDefaults
{
    /// <summary>Authentication scheme registered by the Identity module.</summary>
    public const string Scheme = "ApiKey";

    /// <summary>Policy: authenticated via the ApiKey scheme (any scope).</summary>
    public const string Policy = "ApiKey";

    /// <summary>Header carrying the public key id.</summary>
    public const string KeyHeader = "X-API-KEY";

    /// <summary>Header carrying the client timestamp in milliseconds since the Unix epoch.</summary>
    public const string TimestampHeader = "X-TIMESTAMP";

    /// <summary>Header carrying the lowercase-hex HMAC-SHA256 signature.</summary>
    public const string SignatureHeader = "X-SIGNATURE";
}

/// <summary>Scope claim values and their authorization policies. The claim type is "scope".</summary>
public static class ApiKeyScopes
{
    public const string ClaimType = "scope";

    public const string Read = "api_read";
    public const string Trade = "api_trade";
    public const string Withdraw = "api_withdraw";
}
