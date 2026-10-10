using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.UnitTests.Domain;

public class CoinTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static CoinMarketData Data(decimal price = 100m) =>
        new(null, 1, price, 2.5m, 1_000_000m, 50_000m, 10_000m, 21_000m, 21_000m, 110m, 90m, 150m, Now);

    [Fact]
    public void Create_normalizes_symbol_and_derives_slug_from_external_id()
    {
        var coin = Coin.Create("Bitcoin Cash", " bch ", "Bitcoin Cash", Data(), Now);

        coin.Slug.ShouldBe("bitcoin-cash");
        coin.Symbol.ShouldBe("BCH");
        coin.LastUpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Update_replaces_market_data()
    {
        var coin = Coin.Create("bitcoin", "btc", "Bitcoin", Data(100m), Now);

        coin.Update("btc", "Bitcoin", Data(120m), Now.AddMinutes(1));

        coin.PriceUsd.ShouldBe(120m);
        coin.LastUpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void Update_rejects_negative_price()
    {
        var coin = Coin.Create("bitcoin", "btc", "Bitcoin", Data(), Now);

        Should.Throw<ArgumentOutOfRangeException>(() => coin.Update("btc", "Bitcoin", Data(-1m), Now));
    }
}
