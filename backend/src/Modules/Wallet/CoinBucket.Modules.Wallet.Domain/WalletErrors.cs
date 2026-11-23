using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Wallet.Domain;

/// <summary>Expected Wallet failures with stable codes (clients and other modules rely on these).</summary>
public static class WalletErrors
{
    public static readonly Error NetworkNotFound = Error.NotFound(
        "Wallet.NetworkNotFound",
        "The requested network is not registered."
    );

    public static readonly Error NetworkInactive = Error.Failure("Wallet.NetworkInactive", "The network is disabled.");

    public static readonly Error AssetNotOnNetwork = Error.NotFound(
        "Wallet.AssetNotOnNetwork",
        "The asset is not enabled on this network."
    );

    public static readonly Error DepositsDisabled = Error.Conflict(
        "Wallet.DepositsDisabled",
        "Deposits are currently suspended for this asset/network."
    );

    public static readonly Error WithdrawalsDisabled = Error.Conflict(
        "Wallet.WithdrawalsDisabled",
        "Withdrawals are currently suspended for this asset/network."
    );

    public static readonly Error AmountBelowMinimum = Error.Failure(
        "Wallet.AmountBelowMinimum",
        "The amount is below the network's minimum withdrawal amount."
    );

    public static readonly Error AddressInvalid = Error.Failure(
        "Wallet.AddressInvalid",
        "The destination address is not valid for this network."
    );

    public static readonly Error UsdPriceMissing = Error.Failure(
        "Wallet.UsdPriceMissing",
        "No USD price is configured for the asset; the withdrawal cannot be risk-assessed."
    );

    public static readonly Error DepositNotFound = Error.NotFound(
        "Wallet.DepositNotFound",
        "The requested deposit does not exist."
    );

    public static readonly Error WithdrawalNotFound = Error.NotFound(
        "Wallet.WithdrawalNotFound",
        "The requested withdrawal does not exist."
    );

    public static readonly Error WithdrawalAlreadyDecided = Error.Conflict(
        "Wallet.WithdrawalAlreadyDecided",
        "The withdrawal has already been approved, broadcast or rejected."
    );

    public static readonly Error WithdrawalNotDecidable = Error.Conflict(
        "Wallet.WithdrawalNotDecidable",
        "The withdrawal is not awaiting a decision."
    );

    public static readonly Error DuplicateApprover = Error.Forbidden(
        "Wallet.DuplicateApprover",
        "A withdrawal above the risk threshold requires approvals from two distinct administrators."
    );

    public static readonly Error BroadcastFailed = Error.Failure(
        "Wallet.BroadcastFailed",
        "The custody provider rejected the withdrawal broadcast."
    );
}
