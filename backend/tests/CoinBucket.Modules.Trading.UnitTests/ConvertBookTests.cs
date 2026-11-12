using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Application.Convert;

namespace CoinBucket.Modules.Trading.UnitTests;

public class ConvertBookTests
{
    private static readonly List<ConvertBook.RoutePair> Pairs =
    [
        new("BTCUSDT", "BTC", "USDT"),
        new("ETHUSDT", "ETH", "USDT"),
        new("BNBUSDT", "BNB", "USDT"),
    ];

    [Fact]
    public void ResolveRoute_prefers_the_direct_pair_in_base_orientation()
    {
        var legs = ConvertBook.ResolveRoute("BTC", "USDT", Pairs);

        legs.ShouldHaveSingleItem().ShouldBe(new ConvertBook.ConvertLeg("BTCUSDT", "BTC", "USDT", SellBase: true));
    }

    [Fact]
    public void ResolveRoute_handles_the_reversed_direct_orientation()
    {
        var legs = ConvertBook.ResolveRoute("USDT", "BTC", Pairs);

        legs.ShouldHaveSingleItem().ShouldBe(new ConvertBook.ConvertLeg("BTCUSDT", "USDT", "BTC", SellBase: false));
    }

    [Fact]
    public void ResolveRoute_bridges_through_USDT_when_no_direct_pair_exists()
    {
        var legs = ConvertBook.ResolveRoute("ETH", "BTC", Pairs);

        legs!.Count.ShouldBe(2);
        legs[0].ShouldBe(new ConvertBook.ConvertLeg("ETHUSDT", "ETH", "USDT", SellBase: true));
        legs[1].ShouldBe(new ConvertBook.ConvertLeg("BTCUSDT", "USDT", "BTC", SellBase: false));
    }

    [Fact]
    public void ResolveRoute_returns_null_for_same_asset_or_unreachable_assets()
    {
        ConvertBook.ResolveRoute("BTC", "BTC", Pairs).ShouldBeNull();
        ConvertBook.ResolveRoute("DOGE", "BTC", Pairs).ShouldBeNull(); // no DOGE pair at all
        ConvertBook.ResolveRoute("DOGE", "XRP", Pairs).ShouldBeNull(); // neither leg exists
    }

    [Fact]
    public void ResolveRoute_ignores_pairs_whose_orientation_cannot_serve_the_leg()
    {
        // Only BTCUSDT exists; a BTC→ETH request has no USDT problem — leg 2 needs USDT→ETH (ETHUSDT
        // with ETH as base), which exists. A BTC→SOL request fails on the missing SOLUSDT leg.
        ConvertBook.ResolveRoute("BTC", "SOL", Pairs).ShouldBeNull();
    }

    [Fact]
    public void WalkSellBase_walks_bids_best_first_and_prices_remainder_at_the_worst_level()
    {
        var bids = new[] { new DepthLevel(100m, 2m), new DepthLevel(99m, 3m) };

        // Fully covered: 2 × 100 + 1 × 99 = 299.
        ConvertBook.WalkSellBase(bids, 3m, fallbackPrice: null).OutputAmount.ShouldBe(299m);

        // 6 base: 2 × 100 + 3 × 99 from the book, the 1-base remainder at the deepest bid (99) = 596.
        ConvertBook.WalkSellBase(bids, 6m, fallbackPrice: null).OutputAmount.ShouldBe(596m);
    }

    [Fact]
    public void WalkSellBase_uses_fallback_price_on_an_empty_book()
    {
        var walk = ConvertBook.WalkSellBase([], 2m, fallbackPrice: 65_000m);

        walk.OutputAmount.ShouldBe(130_000m);
        walk.InputSpent.ShouldBe(2m);
    }

    [Fact]
    public void WalkSellBase_without_liquidity_or_reference_returns_zero()
    {
        ConvertBook.WalkSellBase([], 2m, fallbackPrice: null).OutputAmount.ShouldBe(0m);
    }

    [Fact]
    public void WalkBuyBase_spends_the_budget_across_asks()
    {
        var asks = new[] { new DepthLevel(100m, 1m), new DepthLevel(101m, 2m) };

        // 100 USDT buys 1 at 100; 200 more buy ~1.98 at 101.
        var walk = ConvertBook.WalkBuyBase(asks, 300m, fallbackPrice: null);
        walk.OutputAmount.ShouldBe(1m + 200m / 101m);
        walk.InputSpent.ShouldBe(300m);
    }

    [Fact]
    public void WalkBuyBase_prices_leftover_budget_at_the_deepest_ask()
    {
        var asks = new[] { new DepthLevel(100m, 0.5m) };

        // 0.5 base at 100 costs 50; the remaining 150 buys 1.5 more at the worst ask.
        ConvertBook.WalkBuyBase(asks, 200m, fallbackPrice: null).OutputAmount.ShouldBe(2m);
    }

    [Fact]
    public void WalkBuyBase_uses_fallback_price_on_an_empty_book()
    {
        ConvertBook.WalkBuyBase([], 500m, fallbackPrice: 50_000m).OutputAmount.ShouldBe(0.01m);
    }

    [Fact]
    public void RoundDownToStep_drops_sub_step_remainders()
    {
        ConvertBook.RoundDownToStep(1.23456789m, 0.000001m).ShouldBe(1.234567m);
        ConvertBook.RoundDownToStep(0.0000009m, 0.000001m).ShouldBe(0m);
        ConvertBook.RoundDownToStep(5m, 0m).ShouldBe(5m); // zero step passes through
    }
}
