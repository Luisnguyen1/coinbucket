namespace CoinBucket.Modules.Market.Contracts;

/// <summary>
/// In-process API other modules use to read market data (e.g. Trading needs reference prices for
/// price bands, Wallet needs USD valuations). Never reach into Market's tables directly.
/// </summary>
public interface IMarketApi
{
    /// <summary>Latest USD price of a coin by slug, or null if the coin is not listed.</summary>
    Task<decimal?> GetPriceUsdAsync(string slug, CancellationToken cancellationToken = default);

    /// <summary>
    /// Latest USD prices by coin symbol (e.g. "BTC", "ETH"), one entry per requested symbol; unlisted
    /// symbols are missing from the result. Used for batch USD valuation of balances (TUI-004).
    /// </summary>
    Task<IReadOnlyDictionary<string, decimal>> GetPricesBySymbolUsdAsync(
        IReadOnlyCollection<string> symbols,
        CancellationToken cancellationToken = default
    );
}
