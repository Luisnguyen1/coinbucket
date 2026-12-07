namespace CoinBucket.Modules.Kyc.Domain.Reviews;

public enum KycReviewStatus
{
    Open = 0,

    Approved = 1,

    Rejected = 2,
}

/// <summary>
/// One manual-review queue item (KYC-004), created when the provider reports "review needed".
/// The deciding admin must differ from the applicant; both the profile and the review transition
/// together in <c>DecideKycReview</c>.
/// </summary>
public sealed class KycReview
{
    public const int NoteMaxLength = 1024;

    // Required by EF Core.
    private KycReview() { }

    public Guid Id { get; private set; }

    /// <summary>The verification being reviewed; the profile and review transition together.</summary>
    public Guid VerificationId { get; private set; }

    /// <summary>The applicant (also on the profile) — compared against the deciding admin.</summary>
    public Guid UserId { get; private set; }

    public int Tier { get; private set; }

    public KycReviewStatus Status { get; private set; } = KycReviewStatus.Open;

    /// <summary>Why the provider escalated, when given.</summary>
    public string? ProviderNote { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public string? DecisionNote { get; private set; }

    public static KycReview Create(
        Guid userId,
        Guid verificationId,
        int tier,
        string? providerNote,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            VerificationId = verificationId,
            Tier = tier,
            ProviderNote = string.IsNullOrWhiteSpace(providerNote) ? null : providerNote.Trim(),
            CreatedAt = now,
        };

    public void Approve(Guid decidedBy, string? note, DateTimeOffset now) =>
        Decide(KycReviewStatus.Approved, decidedBy, note, now);

    public void Reject(Guid decidedBy, string? note, DateTimeOffset now) =>
        Decide(KycReviewStatus.Rejected, decidedBy, note, now);

    private void Decide(KycReviewStatus status, Guid decidedBy, string? note, DateTimeOffset now)
    {
        if (Status != KycReviewStatus.Open)
        {
            throw new InvalidOperationException($"Review {Id} was already decided ({Status}).");
        }

        Status = status;
        DecidedBy = decidedBy;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        DecidedAt = now;
    }
}
