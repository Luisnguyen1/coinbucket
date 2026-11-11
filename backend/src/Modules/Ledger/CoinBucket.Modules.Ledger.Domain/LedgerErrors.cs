using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Ledger.Domain;

/// <summary>Expected ledger failures with stable codes (clients and other modules rely on these).</summary>
public static class LedgerErrors
{
    public static readonly Error AssetNotFound = Error.NotFound(
        "Ledger.AssetNotFound",
        "The requested asset is not registered in the ledger."
    );

    public static readonly Error AssetInactive = Error.Failure(
        "Ledger.AssetInactive",
        "The asset is disabled for ledger operations."
    );

    public static readonly Error AccountNotFound = Error.NotFound(
        "Ledger.AccountNotFound",
        "The requested ledger account does not exist."
    );

    public static readonly Error InsufficientFunds = Error.Conflict(
        "Ledger.InsufficientFunds",
        "The account balance is insufficient for this operation."
    );

    public static readonly Error UnbalancedEntry = Error.Failure(
        "Ledger.UnbalancedEntry",
        "Journal entry postings must sum to zero for each asset."
    );

    public static readonly Error TooFewPostings = Error.Failure(
        "Ledger.TooFewPostings",
        "A journal entry requires at least two postings."
    );

    public static readonly Error ZeroAmountPosting = Error.Failure(
        "Ledger.ZeroAmountPosting",
        "Posting amounts must be non-zero."
    );

    public static readonly Error MixedNullOwners = Error.Failure(
        "Ledger.MixedNullOwners",
        "A journal entry cannot mix system and user accounts across its postings."
    );

    public static readonly Error IdempotencyConflict = Error.Conflict(
        "Ledger.IdempotencyConflict",
        "An entry with this idempotency key already exists."
    );

    public static readonly Error DuplicateAccount = Error.Conflict(
        "Ledger.DuplicateAccount",
        "An account already exists for this owner, purpose and asset."
    );

    public static readonly Error AmountNotPositive = Error.Failure(
        "Ledger.AmountNotPositive",
        "The amount must be greater than zero."
    );

    public static readonly Error PrecisionExceeded = Error.Failure(
        "Ledger.PrecisionExceeded",
        "The amount exceeds the asset's decimal precision."
    );

    public static readonly Error LockReferenceNotFound = Error.NotFound(
        "Ledger.LockReferenceNotFound",
        "No lock exists for this reference, user and asset."
    );

    public static readonly Error AdjustmentNotFound = Error.NotFound(
        "Ledger.AdjustmentNotFound",
        "The requested adjustment does not exist."
    );

    public static readonly Error AdjustmentAlreadyDecided = Error.Conflict(
        "Ledger.AdjustmentAlreadyDecided",
        "The adjustment has already been approved or rejected."
    );

    public static readonly Error AdjustmentNotApproved = Error.Conflict(
        "Ledger.AdjustmentNotApproved",
        "Only approved adjustments can be applied."
    );

    public static readonly Error AdjustmentCreatorCannotDecide = Error.Forbidden(
        "Ledger.AdjustmentCreatorCannotDecide",
        "The creator of an adjustment cannot approve or reject it (maker-checker)."
    );

    public static readonly Error IntegrityDriftDetected = Error.Failure(
        "Ledger.IntegrityDriftDetected",
        "Ledger integrity check failed: postings and balances diverge."
    );
}
