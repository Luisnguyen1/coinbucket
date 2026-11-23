using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Application.Fees;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Trading.Infrastructure.Projections;

/// <summary>Pair facts settlement needs, cached from the pair row.</summary>
public sealed record PairSettlementInfo(
    string Symbol,
    string BaseAsset,
    string QuoteAsset,
    int BasePrecision,
    int QuotePrecision
)
{
    public static PairSettlementInfo From(TradingPair pair) =>
        new(pair.Symbol, pair.BaseAsset, pair.QuoteAsset, pair.BasePrecision, pair.QuotePrecision);
}

/// <summary>
/// Trade settlement into the double-entry ledger (TRD-005/008). Every operation is exactly-once:
/// trade posting keys on <c>trade:{tradeId}</c>; releases key on the order id + asset. Legs per fill
/// (buyer pays quote from Locked, seller pays base from Locked; fees are charged in the asset each side
/// RECEIVES — buyer in base, seller in quote — rounded UP to the asset precision per ADR-0005 and booked
/// to the system Fees account):
/// <code>
/// quote: buyer Locked −notional | seller Available +(notional − sellerFee) | Fees +sellerFee
/// base:  seller Locked −qty     | buyer Available +(qty − buyerFee)        | Fees +buyerFee
/// </code>
/// </summary>
public sealed partial class TradeSettlementService(
    IServiceScopeFactory scopeFactory,
    TimeProvider time,
    ILogger<TradeSettlementService> logger
)
{
    public static string TradeKey(Guid tradeId) => $"trade:{tradeId}";

    public static string ReleaseKey(Guid orderId, string asset) => $"release:{orderId}:{asset}";

    public static string AmendKey(Guid orderId, long sequence) => $"amend:{orderId}:{sequence}";

    /// <summary>
    /// Posts one trade's settlement entry and stamps <see cref="TradeExecutionRecord.SettledAt"/>.
    /// Returns false when the ledger rejected the entry (the retry worker sweeps it); never throws.
    /// </summary>
    public async Task<bool> SettleAsync(
        TradingDbContext db,
        TradeExecutionRecord trade,
        PairSettlementInfo pair,
        CancellationToken cancellationToken
    )
    {
        if (trade.SettledAt is not null)
        {
            return true;
        }

        using var scope = scopeFactory.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        var fees = scope.ServiceProvider.GetRequiredService<FeeResolver>();

        var makerRates = await fees.ForUserAsync(trade.MakerUserId, cancellationToken);
        var takerRates = await fees.ForUserAsync(trade.TakerUserId, cancellationToken);

        var buyerIsTaker = trade.AggressorSide == Domain.Orders.OrderSide.Buy;
        var buyerUserId = buyerIsTaker ? trade.TakerUserId : trade.MakerUserId;
        var sellerUserId = buyerIsTaker ? trade.MakerUserId : trade.TakerUserId;
        var buyerBps = buyerIsTaker ? takerRates.TakerBps : makerRates.MakerBps;
        var sellerBps = buyerIsTaker ? makerRates.MakerBps : takerRates.TakerBps;

        // The fill's quote value must be representable in the quote asset's precision; one consistent
        // rounding keeps every leg balanced (see FillNotional).
        var notional = FillNotional(trade.Price, trade.Quantity, pair.QuotePrecision);
        var buyerFee = RoundUp(trade.Quantity * buyerBps / 10_000m, pair.BasePrecision);
        var sellerFee = RoundUp(notional * sellerBps / 10_000m, pair.QuotePrecision);

        var postings = new List<LedgerPostingRequest>
        {
            // Quote leg: buyer's locked quote pays for the whole fill.
            new(buyerUserId, LedgerAccountPurpose.Locked, pair.QuoteAsset, -notional),
            new(
                sellerUserId,
                LedgerAccountPurpose.Available,
                pair.QuoteAsset,
                sellerFee > 0m ? notional - sellerFee : notional
            ),
        };
        if (sellerFee > 0m)
        {
            postings.Add(new(null, LedgerAccountPurpose.Fees, pair.QuoteAsset, sellerFee));
        }

        // Base leg: seller's locked base delivers the quantity.
        postings.Add(new(sellerUserId, LedgerAccountPurpose.Locked, pair.BaseAsset, -trade.Quantity));
        postings.Add(
            new(
                buyerUserId,
                LedgerAccountPurpose.Available,
                pair.BaseAsset,
                buyerFee > 0m ? trade.Quantity - buyerFee : trade.Quantity
            )
        );
        if (buyerFee > 0m)
        {
            postings.Add(new(null, LedgerAccountPurpose.Fees, pair.BaseAsset, buyerFee));
        }

        var result = await ledger.PostAsync(
            new JournalEntryRequest(
                "Trade",
                trade.TradeId,
                postings,
                LedgerActorType.System,
                Memo: $"{pair.Symbol} fill {trade.Quantity} @ {trade.Price}",
                IdempotencyKey: TradeKey(trade.TradeId)
            ),
            cancellationToken
        );
        if (result.IsFailure)
        {
            LogSettlementFailed(logger, trade.TradeId, pair.Symbol, result.Error.Code, result.Error.Description);
            return false;
        }

        var makerFee = buyerIsTaker ? sellerFee : buyerFee;
        var makerFeeAsset = buyerIsTaker ? pair.QuoteAsset : pair.BaseAsset;
        var takerFee = buyerIsTaker ? buyerFee : sellerFee;
        var takerFeeAsset = buyerIsTaker ? pair.BaseAsset : pair.QuoteAsset;
        trade.Settle(makerFee, makerFeeAsset, takerFee, takerFeeAsset, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>Releases everything still tracked as locked for a terminal order (cancel/expire/reject/fill-complete).</summary>
    public async Task ReleaseRemainingAsync(
        TradingDbContext db,
        OrderRecord order,
        PairSettlementInfo pair,
        CancellationToken cancellationToken
    )
    {
        if (!order.IsTerminal || (order.LockedQuote <= 0m && order.LockedBase <= 0m))
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();

        if (order.LockedQuote > 0m)
        {
            var released = await PostReleaseAsync(
                ledger,
                order.UserId,
                pair.QuoteAsset,
                order.LockedQuote,
                ReleaseKey(order.OrderId, pair.QuoteAsset),
                order.OrderId,
                cancellationToken
            );
            if (released)
            {
                order.ReduceLock(order.LockedQuote, 0m);
            }
        }

        if (order.LockedBase > 0m)
        {
            var released = await PostReleaseAsync(
                ledger,
                order.UserId,
                pair.BaseAsset,
                order.LockedBase,
                ReleaseKey(order.OrderId, pair.BaseAsset),
                order.OrderId,
                cancellationToken
            );
            if (released)
            {
                order.ReduceLock(0m, order.LockedBase);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Releases the freed portion of an amend-down (projection computes the delta).</summary>
    public async Task<bool> ReleaseAmendDeltaAsync(
        Guid userId,
        string asset,
        decimal amount,
        string idempotencyKey,
        Guid orderId,
        CancellationToken cancellationToken
    )
    {
        if (amount <= 0m)
        {
            return true;
        }

        using var scope = scopeFactory.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        return await PostReleaseAsync(ledger, userId, asset, amount, idempotencyKey, orderId, cancellationToken);
    }

    private static async Task<bool> PostReleaseAsync(
        ILedgerApi ledger,
        Guid userId,
        string asset,
        decimal amount,
        string idempotencyKey,
        Guid orderId,
        CancellationToken cancellationToken
    )
    {
        var result = await ledger.PostAsync(
            new JournalEntryRequest(
                "Unlock",
                orderId,
                [
                    new LedgerPostingRequest(userId, LedgerAccountPurpose.Locked, asset, -amount),
                    new LedgerPostingRequest(userId, LedgerAccountPurpose.Available, asset, amount),
                ],
                LedgerActorType.System,
                Memo: "order lock release",
                IdempotencyKey: idempotencyKey
            ),
            cancellationToken
        );
        return result.IsSuccess;
    }

    /// <summary>Fee rounding per ADR-0005: always UP to the asset's precision (never silently less).</summary>
    private static decimal RoundUp(decimal value, int precision)
    {
        var factor = ScaledAmount.PowersOfTen[precision];
        return Math.Ceiling(value * factor) / factor;
    }

    /// <summary>
    /// The fill's quote value: rounded once, deterministically, to the quote asset's precision (price·qty
    /// can carry more decimals, e.g. a 2dp tick times a 6dp step). The SAME value must flow into the ledger
    /// legs and the order projection's lock consumption, or the tracked remainder drifts.
    /// </summary>
    public static decimal FillNotional(decimal price, decimal quantity, int quotePrecision)
    {
        var factor = ScaledAmount.PowersOfTen[quotePrecision];
        return decimal.Round(price * quantity * factor, 0, MidpointRounding.AwayFromZero) / factor;
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Settlement of trade {TradeId} on {Pair} failed ({Code}: {Description}); the retry worker will sweep it"
    )]
    private static partial void LogSettlementFailed(
        ILogger logger,
        Guid tradeId,
        string pair,
        string code,
        string description
    );
}
