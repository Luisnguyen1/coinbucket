namespace CoinBucket.Modules.Trading.Domain.Fees;

/// <summary>
/// A user's current fee tier (TRD-008): the outcome of the daily 30-day-volume recomputation. Settlement
/// reads this to pick maker/taker bps; users without a row are tier 0.
/// </summary>
public sealed class UserFeeTier
{
    // Required by EF Core.
    private UserFeeTier() { }

    public Guid UserId { get; private set; }

    public int Tier { get; private set; }

    /// <summary>The rolling 30-day traded volume (quote value in USD) that produced <see cref="Tier"/>.</summary>
    public decimal Volume30dUsd { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static UserFeeTier Create(Guid userId, int tier, decimal volume30dUsd, DateTimeOffset updatedAt) =>
        new()
        {
            UserId = userId,
            Tier = tier,
            Volume30dUsd = volume30dUsd,
            UpdatedAt = updatedAt,
        };

    public void Update(int tier, decimal volume30dUsd, DateTimeOffset at)
    {
        Tier = tier;
        Volume30dUsd = volume30dUsd;
        UpdatedAt = at;
    }
}
