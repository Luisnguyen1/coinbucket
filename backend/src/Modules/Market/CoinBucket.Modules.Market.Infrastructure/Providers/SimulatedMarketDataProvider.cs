using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.Infrastructure.Providers;

/// <summary>
/// Deterministic-ish offline market: a random walk around realistic starting prices. Lets the team (and the
/// integration tests) run the full stack without network access or provider rate limits.
/// </summary>
internal sealed class SimulatedMarketDataProvider(TimeProvider timeProvider) : IMarketDataProvider
{
    private static readonly SeedCoin[] Seeds =
    [
        new("bitcoin", "BTC", "Bitcoin", 62_000m, 19_700_000m, 21_000_000m),
        new("ethereum", "ETH", "Ethereum", 2_500m, 120_000_000m, null),
        new("tether", "USDT", "Tether", 1m, 118_000_000_000m, null, Volatility: 0.0002),
        new("binancecoin", "BNB", "BNB", 560m, 146_000_000m, 200_000_000m),
        new("solana", "SOL", "Solana", 145m, 470_000_000m, null),
        new("usd-coin", "USDC", "USDC", 1m, 35_000_000_000m, null, Volatility: 0.0002),
        new("ripple", "XRP", "XRP", 0.55m, 56_000_000_000m, 100_000_000_000m),
        new("dogecoin", "DOGE", "Dogecoin", 0.11m, 146_000_000_000m, null),
        new("tron", "TRX", "TRON", 0.15m, 86_000_000_000m, null),
        new("toncoin", "TON", "Toncoin", 5.4m, 2_500_000_000m, null),
        new("cardano", "ADA", "Cardano", 0.35m, 35_000_000_000m, 45_000_000_000m),
        new("avalanche-2", "AVAX", "Avalanche", 26m, 405_000_000m, 720_000_000m),
        new("shiba-inu", "SHIB", "Shiba Inu", 0.000017m, 589_000_000_000_000m, null),
        new("chainlink", "LINK", "Chainlink", 11m, 627_000_000m, 1_000_000_000m),
        new("polkadot", "DOT", "Polkadot", 4.3m, 1_500_000_000m, null),
        new("bitcoin-cash", "BCH", "Bitcoin Cash", 330m, 19_700_000m, 21_000_000m),
        new("near", "NEAR", "NEAR Protocol", 4.8m, 1_200_000_000m, null),
        new("litecoin", "LTC", "Litecoin", 66m, 75_000_000m, 84_000_000m),
        new("uniswap", "UNI", "Uniswap", 7.2m, 600_000_000m, 1_000_000_000m),
        new("stellar", "XLM", "Stellar", 0.095m, 29_000_000_000m, 50_000_000_000m),
    ];

    private readonly Lock _lock = new();
    private readonly Random _random = new(42);
    private readonly Dictionary<string, (decimal Price, decimal Open24h)> _state = Seeds.ToDictionary(
        s => s.Id,
        s => (s.StartPrice, s.StartPrice)
    );

    public TimeSpan HistoryRequestDelay => TimeSpan.Zero;

    public Task<IReadOnlyList<ProviderCoinQuote>> GetTopCoinsAsync(int count, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            var quotes = Seeds
                .Select(seed =>
                {
                    var (price, open) = _state[seed.Id];
                    price = Step(price, seed.Volatility);
                    _state[seed.Id] = (price, open);

                    var marketCap = price * seed.CirculatingSupply;
                    return (seed, price, open, marketCap);
                })
                .OrderByDescending(x => x.marketCap)
                .Take(count)
                .Select(
                    (x, index) =>
                        new ProviderCoinQuote(
                            x.seed.Id,
                            x.seed.Symbol,
                            x.seed.Name,
                            new CoinMarketData(
                                ImageUrl: null,
                                Rank: index + 1,
                                PriceUsd: x.price,
                                Change24hPct: Math.Round((x.price - x.open) / x.open * 100, 2),
                                MarketCapUsd: Math.Round(x.marketCap, 2),
                                Volume24hUsd: Math.Round(
                                    x.marketCap * (decimal)(0.02 + _random.NextDouble() * 0.05),
                                    2
                                ),
                                CirculatingSupply: x.seed.CirculatingSupply,
                                TotalSupply: x.seed.MaxSupply ?? x.seed.CirculatingSupply,
                                MaxSupply: x.seed.MaxSupply,
                                High24hUsd: Math.Max(x.price, x.open) * 1.01m,
                                Low24hUsd: Math.Min(x.price, x.open) * 0.99m,
                                AthUsd: x.seed.StartPrice * 1.4m,
                                AthDate: new DateTimeOffset(2025, 1, 20, 0, 0, 0, TimeSpan.Zero)
                            )
                        )
                )
                .ToList();

            return Task.FromResult<IReadOnlyList<ProviderCoinQuote>>(quotes);
        }
    }

    public Task<IReadOnlyList<PricePoint>> GetPriceHistoryAsync(
        string externalId,
        int days,
        CancellationToken cancellationToken
    )
    {
        lock (_lock)
        {
            var seed = Seeds.FirstOrDefault(s => s.Id == externalId);
            if (seed is null || !_state.TryGetValue(externalId, out var state))
            {
                return Task.FromResult<IReadOnlyList<PricePoint>>([]);
            }

            // Walk backwards from the current price in 15-minute steps.
            var step = TimeSpan.FromMinutes(15);
            var time = timeProvider.GetUtcNow() - step;
            var price = state.Price;
            var points = new List<PricePoint>();

            for (var i = 0; i < days * 24 * 4; i++, time -= step)
            {
                price = Step(price, seed.Volatility);
                points.Add(new PricePoint(time, price));
            }

            points.Reverse();
            return Task.FromResult<IReadOnlyList<PricePoint>>(points);
        }
    }

    private decimal Step(decimal price, double volatility)
    {
        var change = (decimal)((_random.NextDouble() * 2 - 1) * volatility);
        return Math.Max(price * (1 + change), 0.00000001m);
    }

    private sealed record SeedCoin(
        string Id,
        string Symbol,
        string Name,
        decimal StartPrice,
        decimal CirculatingSupply,
        decimal? MaxSupply,
        double Volatility = 0.004
    );
}
