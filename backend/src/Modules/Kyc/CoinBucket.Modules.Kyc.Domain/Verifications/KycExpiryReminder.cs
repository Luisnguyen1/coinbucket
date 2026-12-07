namespace CoinBucket.Modules.Kyc.Domain.Verifications;

/// <summary>
/// One sent "verification expiring soon" reminder (KYC-005). The unique (verification, days-before) key
/// makes repeated worker scans safe to run.
/// </summary>
public sealed class KycExpiryReminder
{
    // Required by EF Core.
    private KycExpiryReminder() { }

    public Guid Id { get; private set; }

    public Guid VerificationId { get; private set; }

    public int DaysBefore { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public static KycExpiryReminder Create(Guid verificationId, int daysBefore, DateTimeOffset sentAt)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(verificationId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(daysBefore);

        return new KycExpiryReminder
        {
            Id = Guid.CreateVersion7(),
            VerificationId = verificationId,
            DaysBefore = daysBefore,
            SentAt = sentAt,
        };
    }
}
