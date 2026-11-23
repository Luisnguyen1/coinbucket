using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Domain.Alerts;
using CoinBucket.Modules.Market.Domain.Watchlists;

namespace CoinBucket.Modules.Market.Domain;

public static class MarketErrors
{
    public static Error CoinNotFound(string slug) =>
        Error.NotFound("Market.CoinNotFound", $"Coin '{slug}' was not found.");

    public static Error CategoryNotFound(string id) =>
        Error.NotFound("Market.CategoryNotFound", $"Category '{id}' was not found.");

    public static Error CurrencyNotSupported(string code, IReadOnlyCollection<string> supported) =>
        Error.Failure(
            "Market.CurrencyNotSupported",
            $"Currency '{code}' is not supported. Supported currencies: {string.Join(", ", supported)}."
        );

    public static Error FxRatesUnavailable() =>
        Error.Failure("Market.FxRatesUnavailable", "FX rates are not available yet; try again shortly.");

    public static readonly Error WatchlistFull = Error.Conflict(
        "Market.WatchlistFull",
        $"A watchlist can contain at most {WatchlistItem.MaxItemsPerUser} coins."
    );

    public static Error AlertNotFound(Guid id) =>
        Error.NotFound("Market.AlertNotFound", $"Price alert '{id}' does not exist.");

    public static readonly Error AlertLimitReached = Error.Conflict(
        "Market.AlertLimitReached",
        $"At most {PriceAlert.MaxActivePerUser} active price alerts per user."
    );
}
