using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Domain.Watchlists;

namespace CoinBucket.Modules.Market.Domain;

public static class MarketErrors
{
    public static Error CoinNotFound(string slug) =>
        Error.NotFound("Market.CoinNotFound", $"Coin '{slug}' was not found.");

    public static readonly Error WatchlistFull = Error.Conflict(
        "Market.WatchlistFull",
        $"A watchlist can contain at most {WatchlistItem.MaxItemsPerUser} coins."
    );
}
