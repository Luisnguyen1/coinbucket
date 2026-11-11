namespace CoinBucket.Modules.Kyc.Domain.Profiles;

public enum KycTier
{
    /// <summary>Email-verified accounts (granted by Identity, no KYC application needed).</summary>
    Tier0 = 0,

    /// <summary>Identity verified (document + selfie/liveness).</summary>
    Tier1 = 1,

    /// <summary>Address and proof of funds verified.</summary>
    Tier2 = 2,
}

public enum KycStatus
{
    /// <summary>No application yet (or none in flight).</summary>
    None = 0,

    /// <summary>Submitted to the provider, awaiting their webhook.</summary>
    Pending = 1,

    /// <summary>Provider flagged "review needed"; waiting for a manual decision (KYC-004).</summary>
    InReview = 2,

    Approved = 3,

    Rejected = 4,

    /// <summary>Re-verification became due and lapsed (KYC-005); effective tier drops to Tier0 until re-submitted.</summary>
    Expired = 5,
}

/// <summary>
/// A user's KYC application state (KYC-001). One profile per user. Status transitions happen only
/// through the domain methods, which validate the legal transitions; every transition is audited by
/// the Application layer via the shared <c>IAuditLog</c>.
/// </summary>
public sealed class KycProfile
{
    // Required by EF Core.
    private KycProfile() { }

    public Guid Id { get; private set; }

    /// <summary>Identity user id — reference by id only, never a foreign key across schemas.</summary>
    public Guid UserId { get; private set; }

    /// <summary>The tier this application is for (the granted tier once Approved).</summary>
    public KycTier Tier { get; private set; } = KycTier.Tier0;

    public KycStatus Status { get; private set; } = KycStatus.None;

    /// <summary>Applicant reference at the KYC provider (e.g. Sumsub applicant id).</summary>
    public string? ProviderReference { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Admin who decided a manual review; null for automatic provider decisions.</summary>
    public Guid? DecidedBy { get; private set; }

    public string? RejectionReason { get; private set; }

    /// <summary>When an Approved profile must be re-verified (KYC-005); set on approval.</summary>
    public DateTimeOffset? RecheckDueAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The tier other modules may rely on: only Approved profiles grant their tier (KYC-005 downgrade).</summary>
    public KycTier EffectiveTier => Status == KycStatus.Approved ? Tier : KycTier.Tier0;

    public static KycProfile Create(Guid userId, KycTier tier, string providerReference, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Tier = tier,
            Status = KycStatus.Pending,
            ProviderReference = providerReference,
            SubmittedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };

    /// <summary>Submits (or re-submits after rejection/expiry, or upgrades from Approved) an application.</summary>
    public void Submit(KycTier tier, string providerReference, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerReference);
        EnsureStatus(KycStatus.None, KycStatus.Rejected, KycStatus.Expired, KycStatus.Approved);

        Tier = tier;
        Status = KycStatus.Pending;
        ProviderReference = providerReference;
        SubmittedAt = now;
        DecidedAt = null;
        DecidedBy = null;
        RejectionReason = null;
        RecheckDueAt = null;
        UpdatedAt = now;
    }

    public void MarkInReview(DateTimeOffset now)
    {
        EnsureStatus(KycStatus.Pending);
        Status = KycStatus.InReview;
        UpdatedAt = now;
    }

    public void Approve(DateTimeOffset now, TimeSpan recheckInterval, Guid? decidedBy = null)
    {
        EnsureStatus(KycStatus.Pending, KycStatus.InReview);
        Status = KycStatus.Approved;
        DecidedAt = now;
        DecidedBy = decidedBy;
        RejectionReason = null;
        RecheckDueAt = now + recheckInterval;
        UpdatedAt = now;
    }

    public void Reject(DateTimeOffset now, string reason, Guid? decidedBy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        EnsureStatus(KycStatus.Pending, KycStatus.InReview);
        Status = KycStatus.Rejected;
        DecidedAt = now;
        DecidedBy = decidedBy;
        RejectionReason = reason.Trim();
        RecheckDueAt = null;
        UpdatedAt = now;
    }

    /// <summary>Re-verification lapsed (KYC-005); called by the background worker on Approved profiles.</summary>
    public void MarkExpired(DateTimeOffset now)
    {
        EnsureStatus(KycStatus.Approved);
        Status = KycStatus.Expired;
        DecidedAt = now;
        RecheckDueAt = null;
        UpdatedAt = now;
    }

    public bool IsDueForRecheck(DateTimeOffset now) =>
        Status == KycStatus.Approved && RecheckDueAt is { } due && due <= now;

    private void EnsureStatus(params KycStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new InvalidOperationException(
                $"Illegal KYC transition from {Status} (allowed from: {string.Join(", ", allowed)})."
            );
        }
    }
}
