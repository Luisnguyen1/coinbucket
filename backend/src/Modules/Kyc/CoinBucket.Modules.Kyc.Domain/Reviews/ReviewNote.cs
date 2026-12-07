namespace CoinBucket.Modules.Kyc.Domain.Reviews;

/// <summary>
/// One free-text note on a manual KYC review (KYC-004). Notes are append-only evidence for compliance;
/// they never contain identity documents, only the reviewer's written assessment.
/// </summary>
public sealed class ReviewNote
{
    public const int NoteMaxLength = 2000;

    // Required by EF Core.
    private ReviewNote() { }

    public Guid Id { get; private set; }

    public Guid VerificationId { get; private set; }

    public Guid AuthorId { get; private set; }

    public string Note { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static ReviewNote Create(Guid verificationId, Guid authorId, string note, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(verificationId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(authorId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(note);

        var trimmed = note.Trim();
        if (trimmed.Length > NoteMaxLength)
        {
            trimmed = trimmed[..NoteMaxLength];
        }

        return new ReviewNote
        {
            Id = Guid.CreateVersion7(),
            VerificationId = verificationId,
            AuthorId = authorId,
            Note = trimmed,
            CreatedAt = now,
        };
    }
}
