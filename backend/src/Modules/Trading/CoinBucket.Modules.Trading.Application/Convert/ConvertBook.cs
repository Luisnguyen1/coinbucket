using CoinBucket.Modules.Trading.Application.Abstractions;

namespace CoinBucket.Modules.Trading.Application.Convert;

/// <summary>
/// Pure convert engine (PRD-001): route resolution over the live pair set and order-book walking used to
/// price a quote. No I/O — the handlers feed it pairs and depth so every rule is unit-testable.
/// </summary>
public static class ConvertBook
{
    /// <summary>The bridge asset used when no direct pair exists between two assets.</summary>
    public const string BridgeAsset = "USDT";

    /// <summary>
    /// One conversion step. SellBase = the input asset is the pair's BASE: a market sell walking bids pays
    /// out quote. Otherwise the input asset is the QUOTE: a market buy walking asks pays out base.
    /// </summary>
    public sealed record ConvertLeg(string Pair, string InputAsset, string OutputAsset, bool SellBase);

    /// <summary>Minimal pair facts the router needs.</summary>
    public sealed record RoutePair(string Symbol, string BaseAsset, string QuoteAsset);

    /// <summary>
    /// Resolves from→to as [direct pair] or [from→USDT, USDT→to], in either pair orientation. Null when no
    /// trading pair covers a leg.
    /// </summary>
    public static IReadOnlyList<ConvertLeg>? ResolveRoute(
        string fromAsset,
        string toAsset,
        IReadOnlyList<RoutePair> pairs
    )
    {
        var from = fromAsset.Trim().ToUpperInvariant();
        var to = toAsset.Trim().ToUpperInvariant();
        if (from == to)
        {
            return null;
        }

        var direct = LegBetween(from, to, pairs);
        if (direct is not null)
        {
            return [direct];
        }

        if (from == BridgeAsset || to == BridgeAsset)
        {
            return null; // a USDT leg would be a no-op; only a direct pair could have served this
        }

        var toBridge = LegBetween(from, BridgeAsset, pairs);
        var fromBridge = LegBetween(BridgeAsset, to, pairs);
        return toBridge is not null && fromBridge is not null ? [toBridge, fromBridge] : null;
    }

    private static ConvertLeg? LegBetween(string input, string output, IReadOnlyList<RoutePair> pairs)
    {
        foreach (var pair in pairs)
        {
            if (pair.BaseAsset == input && pair.QuoteAsset == output)
            {
                return new ConvertLeg(pair.Symbol, input, output, SellBase: true);
            }

            if (pair.QuoteAsset == input && pair.BaseAsset == output)
            {
                return new ConvertLeg(pair.Symbol, input, output, SellBase: false);
            }
        }

        return null;
    }

    /// <summary>Result of walking one side of the book.</summary>
    public readonly record struct WalkResult(decimal OutputAmount, decimal InputSpent, decimal AveragePrice);

    /// <summary>
    /// Market sell of <paramref name="baseQuantity"/> base: walks the bids (best first). A remainder the
    /// book cannot absorb is priced at the deepest bid seen, or at <paramref name="fallbackPrice"/> when the
    /// book is empty. Mirrors the placement handler's worst-walk estimate.
    /// </summary>
    public static WalkResult WalkSellBase(IReadOnlyList<DepthLevel> bids, decimal baseQuantity, decimal? fallbackPrice)
    {
        if (baseQuantity <= 0m)
        {
            return new WalkResult(0m, 0m, 0m);
        }

        decimal remaining = baseQuantity;
        decimal proceeds = 0m;
        decimal worstBid = 0m;
        foreach (var bid in bids)
        {
            worstBid = bid.Price;
            var take = Math.Min(remaining, bid.Quantity);
            proceeds += take * bid.Price;
            remaining -= take;
            if (remaining <= 0m)
            {
                break;
            }
        }

        if (remaining > 0m)
        {
            var price = worstBid > 0m ? worstBid : fallbackPrice.GetValueOrDefault(0m);
            if (price <= 0m)
            {
                return new WalkResult(0m, 0m, 0m); // no liquidity and no reference price at all
            }

            proceeds += remaining * price;
        }

        return new WalkResult(proceeds, baseQuantity, proceeds / baseQuantity);
    }

    /// <summary>
    /// Market buy spending at most <paramref name="quoteBudget"/> quote: walks the asks (best first) buying
    /// base. Budget left over after the book is exhausted spends at the deepest ask, or at
    /// <paramref name="fallbackPrice"/> when the book is empty — the conservative (fewest base) view.
    /// </summary>
    public static WalkResult WalkBuyBase(IReadOnlyList<DepthLevel> asks, decimal quoteBudget, decimal? fallbackPrice)
    {
        if (quoteBudget <= 0m)
        {
            return new WalkResult(0m, 0m, 0m);
        }

        decimal remaining = quoteBudget;
        decimal baseOut = 0m;
        decimal worstAsk = 0m;
        foreach (var ask in asks)
        {
            if (ask.Price <= 0m)
            {
                continue;
            }

            worstAsk = ask.Price;
            var take = Math.Min(remaining / ask.Price, ask.Quantity);
            if (take <= 0m)
            {
                continue; // the remaining budget cannot afford a single base unit at this level
            }

            baseOut += take;
            remaining -= take * ask.Price;
            if (remaining <= 0m)
            {
                remaining = 0m;
                break;
            }
        }

        if (remaining > 0m)
        {
            var price = worstAsk > 0m ? worstAsk : fallbackPrice.GetValueOrDefault(0m);
            if (price <= 0m)
            {
                return new WalkResult(0m, 0m, 0m);
            }

            baseOut += remaining / price;
            remaining = 0m;
        }

        return new WalkResult(baseOut, quoteBudget, quoteBudget / baseOut);
    }

    /// <summary>Rounds down to the pair's step size (executable quantity).</summary>
    public static decimal RoundDownToStep(decimal quantity, decimal stepSize)
    {
        if (stepSize <= 0m)
        {
            return quantity;
        }

        var steps = Math.Floor(quantity / stepSize);
        return steps * stepSize;
    }
}
