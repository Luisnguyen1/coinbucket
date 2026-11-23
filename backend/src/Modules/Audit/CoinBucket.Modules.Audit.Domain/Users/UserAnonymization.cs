namespace CoinBucket.Modules.Audit.Domain.Users;

/// <summary>
/// Tombstone mapping an original user id to its anonymized replacement after account closure
/// (AUD-003). Audit entries legally must be retained, so their actor/subject ids keep pointing at the
/// original id; anyone reporting on audit data joins through this table to replace ids with
/// <see cref="AnonymousId"/>. The mapping is write-once: an account can only be closed once.
/// </summary>
public sealed class UserAnonymization
{
    // Required by EF Core.
    private UserAnonymization() { }

    public Guid Id { get; private set; }

    /// <summary>The user id as it appears in existing audit entries.</summary>
    public Guid OriginalUserId { get; private set; }

    /// <summary>The replacement id shown in exports/reports after closure.</summary>
    public Guid AnonymousId { get; private set; }

    public DateTimeOffset ClosedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserAnonymization Create(Guid originalUserId, Guid anonymousId, DateTimeOffset closedAt) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OriginalUserId = originalUserId,
            AnonymousId = anonymousId,
            ClosedAt = closedAt,
            CreatedAt = closedAt,
        };
}
