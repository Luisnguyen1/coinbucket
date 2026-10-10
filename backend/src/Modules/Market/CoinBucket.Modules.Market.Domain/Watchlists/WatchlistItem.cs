namespace CoinBucket.Modules.Market.Domain.Watchlists;

/// <summary>
/// A coin a user follows. <see cref="UserId"/> references an Identity user by id only:
/// modules never share tables or foreign keys across schemas.
/// </summary>
public sealed class WatchlistItem
{
    public const int MaxItemsPerUser = 100;

    // Required by EF Core.
    private WatchlistItem() { }

    public WatchlistItem(Guid userId, Guid coinId, DateTimeOffset addedAt)
    {
        UserId = userId;
        CoinId = coinId;
        AddedAt = addedAt;
    }

    public Guid UserId { get; private set; }

    public Guid CoinId { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }
}
