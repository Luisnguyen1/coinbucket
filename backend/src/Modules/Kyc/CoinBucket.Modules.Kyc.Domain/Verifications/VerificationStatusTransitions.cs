namespace CoinBucket.Modules.Kyc.Domain.Verifications;

/// <summary>
/// The only legal verification status transitions (KYC-001). Approved, Rejected, Expired and Cancelled
/// are terminal for one attempt; retrying means a new verification row.
/// </summary>
public static class VerificationStatusTransitions
{
    private static readonly IReadOnlyDictionary<VerificationStatus, VerificationStatus[]> Allowed = new Dictionary<
        VerificationStatus,
        VerificationStatus[]
    >
    {
        [VerificationStatus.Initiated] = [VerificationStatus.Pending, VerificationStatus.Cancelled],
        [VerificationStatus.Pending] =
        [
            VerificationStatus.InReview,
            VerificationStatus.Approved,
            VerificationStatus.Rejected,
            VerificationStatus.ResubmissionRequested,
        ],
        [VerificationStatus.InReview] =
        [
            VerificationStatus.Approved,
            VerificationStatus.Rejected,
            VerificationStatus.ResubmissionRequested,
        ],
        [VerificationStatus.ResubmissionRequested] = [VerificationStatus.Pending, VerificationStatus.Cancelled],
        [VerificationStatus.Approved] = [VerificationStatus.Expired],
        [VerificationStatus.Rejected] = [],
        [VerificationStatus.Expired] = [],
        [VerificationStatus.Cancelled] = [],
    };

    public static bool IsAllowed(VerificationStatus from, VerificationStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static IReadOnlyCollection<VerificationStatus> AllowedFrom(VerificationStatus status) =>
        Allowed.TryGetValue(status, out var targets) ? targets : [];

    /// <summary>States in which a verification is still considered active for its tier.</summary>
    public static bool IsActive(VerificationStatus status) =>
        status
            is VerificationStatus.Initiated
                or VerificationStatus.Pending
                or VerificationStatus.InReview
                or VerificationStatus.ResubmissionRequested;
}
