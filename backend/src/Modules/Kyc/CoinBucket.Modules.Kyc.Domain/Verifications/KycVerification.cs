using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Domain.Applicants;

namespace CoinBucket.Modules.Kyc.Domain.Verifications;

/// <summary>
/// One verification attempt against a provider (KYC-001/002). Only review metadata is stored — reject
/// labels and the provider's comment — never documents, images or raw provider payloads.
/// </summary>
public sealed class KycVerification
{
    public const int ProviderMaxLength = 32;
    public const int ProviderLevelNameMaxLength = 128;
    public const int CommentMaxLength = 1000;
    public const int RejectTypeMaxLength = 32;
    public const int ReviewAnswerMaxLength = 32;

    // Required by EF Core.
    private KycVerification() { }

    public Guid Id { get; private set; }

    public Guid ApplicantId { get; private set; }

    public Guid UserId { get; private set; }

    public Tier TargetTier { get; private set; }

    public VerificationStatus Status { get; private set; } = VerificationStatus.Initiated;

    public string Provider { get; private set; } = string.Empty;

    public string ProviderLevelName { get; private set; } = string.Empty;

    /// <summary>Provider decision: GREEN | RED (Sumsub's reviewAnswer).</summary>
    public string? ReviewAnswer { get; private set; }

    /// <summary>FINAL | RETRY (Sumsub's reviewRejectType).</summary>
    public string? RejectType { get; private set; }

    public string[] RejectLabels { get; private set; } = [];

    /// <summary>Provider/reviewer comment, truncated to <see cref="CommentMaxLength"/>.</summary>
    public string? ProviderComment { get; private set; }

    /// <summary>The reviewer who claimed the manual-review item (KYC-004).</summary>
    public Guid? AssignedReviewerId { get; private set; }

    /// <summary>When the manual-review item was claimed; claims expire after a short window.</summary>
    public DateTimeOffset? AssignedAt { get; private set; }

    /// <summary>The reviewer who decided the verification (KYC-004).</summary>
    public Guid? ReviewerId { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>When an approval must be re-verified (min of tier validity and document validity).</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static KycVerification Create(
        Guid applicantId,
        Guid userId,
        Tier targetTier,
        string provider,
        string providerLevelName,
        DateTimeOffset now
    )
    {
        ArgumentOutOfRangeException.ThrowIfEqual(applicantId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerLevelName);

        return new KycVerification
        {
            Id = Guid.CreateVersion7(),
            ApplicantId = applicantId,
            UserId = userId,
            TargetTier = targetTier,
            Status = VerificationStatus.Initiated,
            Provider = provider.Trim(),
            ProviderLevelName = providerLevelName.Trim(),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>Applies one legal transition; invalid transitions leave the entity untouched.</summary>
    public Result TransitionTo(VerificationStatus next, DateTimeOffset now)
    {
        if (!VerificationStatusTransitions.IsAllowed(Status, next))
        {
            return KycErrors.InvalidStatusTransition;
        }

        Status = next;
        UpdatedAt = now;

        switch (next)
        {
            case VerificationStatus.Pending:
                SubmittedAt = now;
                break;
            case VerificationStatus.Approved:
            case VerificationStatus.Rejected:
                DecidedAt = now;
                break;
            case VerificationStatus.Expired:
                DecidedAt = now;
                break;
            case VerificationStatus.Initiated:
            case VerificationStatus.InReview:
            case VerificationStatus.ResubmissionRequested:
            case VerificationStatus.Cancelled:
            default:
                break;
        }

        return Result.Success();
    }

    /// <summary>Stores the provider's decision metadata. Never stores documents or the raw payload.</summary>
    public Result ApplyProviderReview(
        string? reviewAnswer,
        string? rejectType,
        IEnumerable<string>? rejectLabels,
        string? comment,
        DateTimeOffset now
    )
    {
        ReviewAnswer = Truncate(reviewAnswer, ReviewAnswerMaxLength);
        RejectType = Truncate(rejectType, RejectTypeMaxLength);
        RejectLabels =
            rejectLabels
                ?.Where(label => !string.IsNullOrWhiteSpace(label))
                .Select(label => label.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToArray()
            ?? [];
        ProviderComment = Truncate(comment, CommentMaxLength);
        UpdatedAt = now;
        return Result.Success();
    }

    public Result SetExpiry(DateTimeOffset expiresAt, DateTimeOffset now)
    {
        ExpiresAt = expiresAt;
        UpdatedAt = now;
        return Result.Success();
    }

    public Result AssignReviewer(Guid reviewerId, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(reviewerId, Guid.Empty);
        ReviewerId = reviewerId;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Claims the manual-review item for a reviewer; a stale claim can be taken over.</summary>
    public Result Claim(Guid reviewerId, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(reviewerId, Guid.Empty);
        AssignedReviewerId = reviewerId;
        AssignedAt = now;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>True while another reviewer holds a claim newer than <paramref name="claimWindow"/>.</summary>
    public bool IsClaimedByOther(Guid reviewerId, DateTimeOffset now, TimeSpan claimWindow) =>
        AssignedReviewerId is { } assigned
        && assigned != reviewerId
        && AssignedAt is { } claimedAt
        && claimedAt > now - claimWindow;

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
