using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Identity.Domain.ApiKeys;

public static class ApiKeyErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "Identity.ApiKeyNotFound",
        "The API key was not found."
    );

    public static readonly Error LimitReached = Error.Conflict(
        "Identity.ApiKeyLimitReached",
        "The maximum number of active API keys has been reached."
    );

    public static readonly Error WithdrawScopeRequiresIpWhitelist = Error.Failure(
        "Identity.WithdrawScopeRequiresIpWhitelist",
        "Withdraw scope requires a non-empty IP whitelist."
    );

    public static readonly Error InvalidIpWhitelist = Error.Failure(
        "Identity.InvalidIpWhitelist",
        "One or more IP whitelist entries are invalid."
    );

    public static readonly Error TwoFactorRequired = Error.Forbidden(
        "Identity.TwoFactorRequired",
        "Two-factor authentication is required for this action."
    );
}
