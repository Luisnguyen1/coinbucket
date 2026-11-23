using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// A single-use recovery code for TOTP 2FA (SEC-001). Only a SHA-256 hash of the code is stored;
/// the plain code is shown to the user exactly once when 2FA is enabled. Any unused code can
/// substitute for a TOTP code at sign-in, and is consumed on use.
/// </summary>
public sealed class RecoveryCode : Entity<Guid>
{
    // Required by EF Core.
    private RecoveryCode() { }

    private RecoveryCode(Guid id, Guid userId, string codeHash, DateTimeOffset createdAt)
        : base(id)
    {
        UserId = userId;
        CodeHash = codeHash;
        CreatedAt = createdAt;
    }

    public Guid UserId { get; private set; }

    public string CodeHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public bool IsUsed => UsedAt is not null;

    public static RecoveryCode Issue(Guid userId, string codeHash, DateTimeOffset now) =>
        new(Guid.CreateVersion7(), userId, codeHash, now);

    public void MarkUsed(DateTimeOffset now)
    {
        if (IsUsed)
        {
            return;
        }

        UsedAt = now;
    }
}
