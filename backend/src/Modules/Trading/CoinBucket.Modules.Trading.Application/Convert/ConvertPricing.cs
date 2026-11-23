using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.TradingPairs;

namespace CoinBucket.Modules.Trading.Application.Convert;

/// <summary>
/// Walks a resolved convert route over the live books (PRD-001). Used at quote time to price the
/// conversion and again at execute time for the slippage re-check — both must walk identically so the
/// comparison is meaningful.
/// </summary>
internal static class ConvertPricing
{
    /// <summary>Depth levels walked per leg (matches the exchange state's depth cache).</summary>
    public const int DepthLevels = 100;

    /// <summary>
    /// Safety margin on the IOC limit price above the best ask (or last trade): high enough to cover the
    /// spread and a modest requote, low enough to bound the buy's worst price at execution.
    /// </summary>
    private const decimal BuyPriceSafetyPercent = 2m;

    /// <summary>Executed order parameters for one leg (wire names for PlaceOrderCommand).</summary>
    public sealed record LegOrder(string Side, string Type, string? TimeInForce, decimal Quantity, decimal? Price);

    /// <summary>
    /// A buy leg as an IOC LIMIT: price capped above the walked book so the funds lock (qty × price) is
    /// deterministic, while IOC fills only what the book offers — never resting, never paying beyond the cap.
    /// </summary>
    public static LegOrder BuildBuyLimitIoc(
        IExchangeMarketData marketData,
        TradingPair pair,
        ConvertBook.ConvertLeg leg,
        decimal budget
    )
    {
        var (bids, asks) = marketData.GetDepth(leg.Pair, DepthLevels);
        var lastTrade = marketData.GetLastTradePrice(leg.Pair);
        var reference = asks.Count > 0 ? asks[0].Price : lastTrade;
        var limit = RoundUpToTick((reference ?? 0m) * (1m + BuyPriceSafetyPercent / 100m), pair.TickSize);
        if (limit <= 0m)
        {
            return new LegOrder("buy", "limit", "ioc", 0m, null);
        }

        var walk = ConvertBook.WalkBuyBase(asks, budget, lastTrade);
        var quantity = ConvertBook.RoundDownToStep(Math.Min(walk.OutputAmount, budget / limit), pair.StepSize);
        return new LegOrder("buy", "limit", "ioc", quantity, limit);
    }

    /// <summary>Rounds up to the pair's tick size (wire prices must be tick multiples).</summary>
    public static decimal RoundUpToTick(decimal price, decimal tickSize)
    {
        if (tickSize <= 0m)
        {
            return price;
        }

        return Math.Ceiling(price / tickSize) * tickSize;
    }

    /// <summary>
    /// One leg of the walk. For a sell leg the input must already be step-aligned; a buy leg's output is
    /// rounded down to the step size and scaled so the worst-case lock (walk cost + the placement handler's
    /// slippage buffer) never exceeds the input budget — otherwise a user converting their full balance
    /// would be rejected for the buffer alone.
    /// </summary>
    public static Result<decimal> WalkLeg(
        IExchangeMarketData marketData,
        TradingPair pair,
        ConvertBook.ConvertLeg leg,
        decimal inputAmount,
        bool applyBuyBufferScaling
    )
    {
        if (inputAmount <= 0m)
        {
            return TradingErrors.ConvertBelowMinimum();
        }

        var (bids, asks) = marketData.GetDepth(leg.Pair, DepthLevels);
        var lastTrade = marketData.GetLastTradePrice(leg.Pair);

        if (leg.SellBase)
        {
            var quantity = ConvertBook.RoundDownToStep(inputAmount, pair.StepSize);
            if (quantity <= 0m)
            {
                return TradingErrors.ConvertAmountNotStepAligned(inputAmount, pair.StepSize);
            }

            var walk = ConvertBook.WalkSellBase(bids, quantity, lastTrade);
            if (walk.OutputAmount <= 0m)
            {
                return TradingErrors.ConvertBookUnavailable(leg.Pair);
            }

            if (walk.OutputAmount < pair.MinNotional)
            {
                return TradingErrors.BelowMinNotional(pair.MinNotional);
            }

            return walk.OutputAmount;
        }

        var buyWalk = ConvertBook.WalkBuyBase(asks, inputAmount, lastTrade);
        var executable = ConvertBook.RoundDownToStep(buyWalk.OutputAmount, pair.StepSize);
        if (executable <= 0m)
        {
            return buyWalk.OutputAmount <= 0m
                ? TradingErrors.ConvertBookUnavailable(leg.Pair)
                : TradingErrors.ConvertBelowMinimum();
        }

        if (
            applyBuyBufferScaling
            && marketData.EstimateMarketBuyCost(leg.Pair, executable) is { } worst
            && worst > inputAmount
        )
        {
            // Scale so the worst-case lock (walk + slippage buffer) stays within the budget, then step
            // down further while rounding left it a hair above — otherwise converting an entire balance
            // would be rejected over the buffer alone.
            executable = ConvertBook.RoundDownToStep(executable * inputAmount / worst, pair.StepSize);
            while (executable > pair.StepSize)
            {
                if (marketData.EstimateMarketBuyCost(leg.Pair, executable) is not { } still || still <= inputAmount)
                {
                    break;
                }

                executable -= pair.StepSize;
            }

            if (executable <= 0m)
            {
                return TradingErrors.ConvertBelowMinimum();
            }
        }

        if (inputAmount < pair.MinNotional)
        {
            return TradingErrors.BelowMinNotional(pair.MinNotional);
        }

        return executable;
    }
}
