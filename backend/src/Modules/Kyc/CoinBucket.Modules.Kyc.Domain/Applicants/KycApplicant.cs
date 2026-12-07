using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Kyc.Domain.Applicants;

/// <summary>
/// A user's KYC applicant record (KYC-001). One row per user; it holds the currently granted tier and
/// the provider-side applicant id, never any identity documents. Tier changes are validated here and
/// applied by the Application layer's status changer, which audits and publishes every change.
/// </summary>
public sealed class KycApplicant
{
    public const int ProviderApplicantIdMaxLength = 128;

    // Required by EF Core.
    private KycApplicant() { }

    public Guid Id { get; private set; }

    /// <summary>Identity user id — referenced by id only, never a cross-schema foreign key.</summary>
    public Guid UserId { get; private set; }

    public Tier CurrentTier { get; private set; } = Tier.Tier0;

    public bool EmailVerified { get; private set; }

    /// <summary>Sumsub/Onfido applicant id; null until the first verification is started.</summary>
    public string? ProviderApplicantId { get; private set; }

    /// <summary>When the current tier must be re-verified (KYC-005); null for Tier 0.</summary>
    public DateTimeOffset? TierExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static KycApplicant Create(Guid userId, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);

        return new KycApplicant
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            CurrentTier = Tier.Tier0,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>Idempotent: confirming an already-confirmed address only refreshes the timestamp.</summary>
    public Result MarkEmailVerified(DateTimeOffset now)
    {
        EmailVerified = true;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Stores the provider applicant id once; re-using the same id is a no-op.</summary>
    public Result SetProviderApplicantId(string providerApplicantId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerApplicantId);

        if (providerApplicantId.Length > ProviderApplicantIdMaxLength)
        {
            return Error.Failure(
                "Kyc.InvalidProviderApplicantId",
                $"The provider applicant id cannot exceed {ProviderApplicantIdMaxLength} characters."
            );
        }

        if (string.Equals(ProviderApplicantId, providerApplicantId, StringComparison.Ordinal))
        {
            return Result.Success();
        }

        ProviderApplicantId = providerApplicantId;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Grants a higher tier after a successful verification. Tier 1 requires a verified email; Tier 2
    /// requires Tier 1 already granted. Downgrades go through <see cref="DowngradeTo"/> instead.
    /// </summary>
    public Result GrantTier(Tier tier, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        if (tier <= CurrentTier)
        {
            return KycErrors.TierAlreadyGranted;
        }

        var prerequisite = EnsureTierPrerequisite(tier);
        if (prerequisite.IsFailure)
        {
            return prerequisite;
        }

        CurrentTier = tier;
        TierExpiresAt = expiresAt;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Moves the applicant down after expiry or a revoked verification.</summary>
    public Result DowngradeTo(Tier tier, DateTimeOffset now)
    {
        if (tier >= CurrentTier)
        {
            return Error.Conflict(
                "Kyc.TierNotDowngraded",
                "The requested tier is not lower than the applicant's current tier."
            );
        }

        CurrentTier = tier;
        TierExpiresAt = null;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Shortens/sets the current tier expiry (KYC-005 re-verification request).</summary>
    public void SetTierExpiry(DateTimeOffset expiresAt, DateTimeOffset now)
    {
        TierExpiresAt = expiresAt;
        UpdatedAt = now;
    }

    /// <summary>Checks the tier prerequisites without changing state (used before starting a verification).</summary>
    public Result EnsureTierPrerequisite(Tier tier) =>
        tier switch
        {
            Tier.Tier0 => Result.Success(),
            Tier.Tier1 when EmailVerified => Result.Success(),
            Tier.Tier1 => KycErrors.TierPrerequisiteMissing,
            Tier.Tier2 when CurrentTier >= Tier.Tier1 => Result.Success(),
            Tier.Tier2 => KycErrors.TierPrerequisiteMissing,
            _ => Error.Failure("Kyc.InvalidTier", "Unknown KYC tier."),
        };

    public bool IsActiveTierExpired(DateTimeOffset now) => CurrentTier != Tier.Tier0 && TierExpiresAt <= now;
}
