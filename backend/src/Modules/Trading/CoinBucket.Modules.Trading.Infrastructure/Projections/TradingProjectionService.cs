using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Notifications.Contracts;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Trading.Infrastructure.MarketData;
using CoinBucket.Modules.Trading.Infrastructure.RealTime;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OrderCancelReason = CoinBucket.Modules.Trading.Domain.Orders.OrderCancelReason;
using OrderRejectReason = CoinBucket.Modules.Trading.Domain.Orders.OrderRejectReason;
using OrderSide = CoinBucket.Modules.Trading.Domain.Orders.OrderSide;
using OrderStatus = CoinBucket.Modules.Trading.Domain.Orders.OrderStatus;
using OrderType = CoinBucket.Modules.Trading.Domain.Orders.OrderType;
using PublicTrade = CoinBucket.Modules.Trading.Application.Abstractions.PublicTrade;
using SelfTradePreventionMode = CoinBucket.Modules.Trading.Domain.Orders.SelfTradePreventionMode;
using TimeInForce = CoinBucket.Modules.Trading.Domain.Orders.TimeInForce;

namespace CoinBucket.Modules.Trading.Infrastructure.Projections;

/// <summary>
/// The Trading module's <see cref="IEngineEventSink"/> (TRD-005/008/009, MDX-001/002/003): per batch —
/// (1) persist orders/trades into <c>trading.orders</c>/<c>trading.trade_executions</c> idempotently
/// (trade rows insert in the same transaction as the order advances, so replays are no-ops);
/// (2) settle each new trade into the ledger exactly-once (key trade:{tradeId}) with per-role fees;
/// (3) release remaining locks of terminal orders and amend-down deltas;
/// (4) push Trades/OrderUpdated/MyTradeExecuted/BalancesChanged hub events and in-app fill notifications;
/// (5) run the 60s circuit breaker on executed trades (auto-halt, cancel open orders, audit).
/// Batches arrive sequentially per pair from the engine pump; settlement failures are logged and left to
/// the retry worker — the engine state remains authoritative.
/// </summary>
public sealed partial class TradingProjectionService(
    IDbContextFactory<TradingDbContext> dbFactory,
    IServiceScopeFactory scopeFactory,
    TradeSettlementService settlement,
    ExchangeMarketState marketState,
    EngineOutcomeAwaiter outcomeAwaiter,
    ExchangePushService push,
    TimeProvider time,
    ILogger<TradingProjectionService> logger
) : IEngineEventSink
{
    public async ValueTask HandleAsync(EngineEventBatch batch, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var pair = await LoadPairAsync(db, batch.Pair, cancellationToken);
        if (pair is null)
        {
            LogUnknownPair(logger, batch.Pair);
            return;
        }

        marketState.EnsurePair(batch.Pair).OnSequence(batch.Sequence);

        var newTrades = new List<(TradeExecutedDto Trade, TradeExecutionRecord Row)>();
        var touchedOrderIds = new HashSet<Guid>();

        foreach (var engineEvent in batch.Events)
        {
            switch (engineEvent)
            {
                case OrderAcceptedDto accepted:
                    await OnAcceptedAsync(db, batch.Pair, accepted, touchedOrderIds, cancellationToken);
                    break;
                case OrderRejectedDto rejected:
                    await OnTerminalAsync(
                        db,
                        rejected.OrderId,
                        o => o.Reject((OrderRejectReason)rejected.Reason, time.GetUtcNow()),
                        "rejected",
                        TradingEnumNames.Write((OrderRejectReason)rejected.Reason),
                        touchedOrderIds,
                        cancellationToken
                    );
                    break;
                case OrderCanceledDto canceled:
                    await OnTerminalAsync(
                        db,
                        canceled.OrderId,
                        o => o.Cancel((OrderCancelReason)canceled.Reason, time.GetUtcNow()),
                        "canceled",
                        TradingEnumNames.Write((OrderCancelReason)canceled.Reason),
                        touchedOrderIds,
                        cancellationToken
                    );
                    break;
                case OrderExpiredDto expired:
                    await OnTerminalAsync(
                        db,
                        expired.OrderId,
                        o => o.Expire(time.GetUtcNow()),
                        "expired",
                        null,
                        touchedOrderIds,
                        cancellationToken
                    );
                    break;
                case OrderUpdatedDto updated:
                    await OnAmendedAsync(db, pair, updated, batch.Sequence, touchedOrderIds, cancellationToken);
                    break;
                case StopTriggeredDto triggered:
                    await OnTriggeredAsync(db, triggered.OrderId, touchedOrderIds, cancellationToken);
                    break;
                case TradeExecutedDto trade:
                    await OnTradeAsync(
                        db,
                        batch.Pair,
                        pair,
                        batch.CommandTimestamp,
                        trade,
                        newTrades,
                        touchedOrderIds,
                        cancellationToken
                    );
                    break;
            }
        }

        // Phase 1 commit: rows and trades land atomically; a replay of this batch sees existing trade rows.
        await db.SaveChangesAsync(cancellationToken);

        // Phase 2: exactly-once settlement of the batch's new trades.
        foreach (var (trade, row) in newTrades)
        {
            await settlement.SettleAsync(db, row, pair, cancellationToken);
        }

        // Phase 3: release remaining locks — every touched order that reached a terminal state (cancel,
        // expire, reject, or fully filled). Releases key per order+asset and zero the tracked remainder,
        // so reprocessing is a no-op.
        foreach (var orderId in touchedOrderIds)
        {
            if (await db.Orders.FindAsync([orderId], cancellationToken) is { IsTerminal: true } row)
            {
                await settlement.ReleaseRemainingAsync(db, row, pair, cancellationToken);
            }
        }

        // Phase 4: hub pushes, fill notifications, market data windows, circuit breaker.
        foreach (var orderId in touchedOrderIds)
        {
            if (await db.Orders.FindAsync([orderId], cancellationToken) is { } row)
            {
                await push.OrderUpdatedAsync(row.UserId, OrderPayload(row));
            }
        }

        foreach (var (trade, row) in newTrades)
        {
            var tripped = marketState
                .EnsurePair(batch.Pair)
                .OnTrade(
                    new PublicTrade(
                        batch.Pair,
                        trade.TradeId,
                        trade.Price,
                        trade.Quantity,
                        TradingEnumNames.Write((OrderSide)trade.AggressorSide),
                        batch.CommandTimestamp
                    )
                );

            await push.TradesUpdatedAsync(
                batch.Pair,
                trade.TradeId.ToString(),
                trade.Price,
                trade.Quantity,
                TradingEnumNames.Write((OrderSide)trade.AggressorSide),
                batch.CommandTimestamp
            );
            await push.MyTradeExecutedAsync(trade.MakerUserId, MyTradePayload(row, isMaker: true));
            await push.MyTradeExecutedAsync(trade.TakerUserId, MyTradePayload(row, isMaker: false));
            await PushBalancesAsync(trade.MakerUserId, cancellationToken);
            await PushBalancesAsync(trade.TakerUserId, cancellationToken);
            await NotifyFillAsync(batch.Pair, trade, cancellationToken);

            if (tripped)
            {
                await AutoHaltPairAsync(db, batch.Pair, trade, cancellationToken);
            }
        }
    }

    private static async Task<PairSettlementInfo?> LoadPairAsync(
        TradingDbContext db,
        string symbol,
        CancellationToken ct
    )
    {
        var pair = await db.Pairs.AsNoTracking().SingleOrDefaultAsync(p => p.Symbol == symbol, ct);
        return pair is null ? null : PairSettlementInfo.From(pair);
    }

    private async Task OnAcceptedAsync(
        TradingDbContext db,
        string pairSymbol,
        OrderAcceptedDto accepted,
        HashSet<Guid> touched,
        CancellationToken ct
    )
    {
        if (await db.Orders.FindAsync([accepted.OrderId], ct) is null)
        {
            // Defensive: accepted order without a placement row (our flow always persists first; recovery
            // does not re-emit). Zero locks means fills settle only if funds exist — logged, never crash.
            db.Orders.Add(
                OrderRecord.Create(
                    accepted.OrderId,
                    accepted.UserId,
                    pairSymbol,
                    accepted.ClientOrderId,
                    (OrderSide)accepted.Side,
                    (OrderType)accepted.Type,
                    (TimeInForce)accepted.TimeInForce,
                    (SelfTradePreventionMode)accepted.SelfTradePrevention,
                    accepted.Price,
                    accepted.StopPrice,
                    accepted.Quantity,
                    0m,
                    0m,
                    time.GetUtcNow()
                )
            );
        }

        touched.Add(accepted.OrderId);
        outcomeAwaiter.Complete(accepted.OrderId, "new", null);
    }

    private async Task OnTerminalAsync(
        TradingDbContext db,
        Guid orderId,
        Action<OrderRecord> apply,
        string outcomeStatus,
        string? outcomeReason,
        HashSet<Guid> touched,
        CancellationToken ct
    )
    {
        outcomeAwaiter.Complete(orderId, outcomeStatus, outcomeReason);
        if (await db.Orders.FindAsync([orderId], ct) is not { } row || row.IsTerminal)
        {
            return; // unknown order or idempotent replay of the terminal event
        }

        apply(row);
        touched.Add(orderId);
    }

    private async Task OnAmendedAsync(
        TradingDbContext db,
        PairSettlementInfo pair,
        OrderUpdatedDto updated,
        long sequence,
        HashSet<Guid> touched,
        CancellationToken ct
    )
    {
        outcomeAwaiter.Complete(updated.OrderId, "new", null);
        if (await db.Orders.FindAsync([updated.OrderId], ct) is not { } row || !row.IsOpen)
        {
            return; // engine already guards amends; a replayed amend on a terminal order is a no-op
        }

        var delta = row.Quantity - updated.NewQuantity;
        if (delta > 0m)
        {
            // Amend-down: release the freed lock immediately (buy: quote at the limit price; sell: base).
            var quoteDelta =
                row.Side == OrderSide.Buy
                    ? AmountText.RoundUp(delta * row.Price.GetValueOrDefault(0m), pair.QuotePrecision)
                    : 0m;
            var baseDelta = row.Side == OrderSide.Sell ? delta : 0m;
            var released = await settlement.ReleaseAmendDeltaAsync(
                row.UserId,
                quoteDelta > 0m ? pair.QuoteAsset : pair.BaseAsset,
                quoteDelta > 0m ? quoteDelta : baseDelta,
                TradeSettlementService.AmendKey(updated.OrderId, sequence),
                updated.OrderId,
                ct
            );
            if (released)
            {
                row.ReduceLock(quoteDelta, baseDelta);
            }
        }

        row.AmendQuantity(updated.NewQuantity);
        row.Touch(time.GetUtcNow());
        touched.Add(updated.OrderId);
    }

    private async Task OnTriggeredAsync(TradingDbContext db, Guid orderId, HashSet<Guid> touched, CancellationToken ct)
    {
        outcomeAwaiter.Complete(orderId, "new", null);
        if (await db.Orders.FindAsync([orderId], ct) is { } row)
        {
            row.MarkTriggered(time.GetUtcNow());
            touched.Add(orderId);
        }
    }

    private async Task OnTradeAsync(
        TradingDbContext db,
        string pairSymbol,
        PairSettlementInfo pair,
        DateTimeOffset executedAt,
        TradeExecutedDto trade,
        List<(TradeExecutedDto Trade, TradeExecutionRecord Row)> newTrades,
        HashSet<Guid> touched,
        CancellationToken ct
    )
    {
        // Idempotency gate: a committed trade row means this fill was already projected and settled.
        if (await db.TradeExecutions.FindAsync([trade.TradeId], ct) is not null)
        {
            return;
        }

        var row = TradeExecutionRecord.Create(
            trade.TradeId,
            pairSymbol,
            trade.Price,
            trade.Quantity,
            trade.MakerOrderId,
            trade.TakerOrderId,
            trade.MakerUserId,
            trade.TakerUserId,
            (OrderSide)trade.AggressorSide,
            executedAt
        );
        db.TradeExecutions.Add(row);
        newTrades.Add((trade, row));

        // Advance both orders' fill state; the SAME rounded notional the ledger posts keeps the tracked
        // lock remainder exactly representable (see TradeSettlementService.FillNotional).
        var notional = TradeSettlementService.FillNotional(trade.Price, trade.Quantity, pair.QuotePrecision);
        if (await db.Orders.FindAsync([trade.MakerOrderId], ct) is { } makerRow)
        {
            makerRow.ApplyFill(trade.Quantity, notional);
            touched.Add(trade.MakerOrderId);
        }

        if (await db.Orders.FindAsync([trade.TakerOrderId], ct) is { } takerRow)
        {
            takerRow.ApplyFill(trade.Quantity, notional);
            touched.Add(trade.TakerOrderId);
        }
    }

    private async Task PushBalancesAsync(Guid userId, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        var balances = await ledger.GetBalancesAsync(userId, ct);
        await push.BalancesChangedAsync(
            userId,
            new
            {
                balances = balances.Select(b => new
                {
                    assetCode = b.AssetCode,
                    available = AmountText.Format(b.Available),
                    locked = AmountText.Format(b.Locked),
                }),
            }
        );
    }

    private async Task NotifyFillAsync(string pairSymbol, TradeExecutedDto trade, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationsApi>();

        foreach (var (userId, role) in new[] { (trade.MakerUserId, "maker"), (trade.TakerUserId, "taker") })
        {
            await notifications.NotifyUserAsync(
                new UserNotificationRequest(
                    userId,
                    "trade.fill",
                    NotificationCategory.Trading,
                    Title: $"Order filled on {pairSymbol}",
                    Body: $"Your {role} order on {pairSymbol} filled {AmountText.Format(trade.Quantity)} @ {AmountText.Format(trade.Price)}.",
                    Data: $"{{ \"pair\": \"{pairSymbol}\", \"tradeId\": \"{trade.TradeId}\", \"role\": \"{role}\" }}"
                ),
                ct
            );
        }
    }

    /// <summary>TRD-009 circuit breaker: pair halted (status + audit) and open orders canceled via engine submits.</summary>
    private async Task AutoHaltPairAsync(
        TradingDbContext db,
        string pairSymbol,
        TradeExecutedDto trigger,
        CancellationToken ct
    )
    {
        var row = await db.Pairs.SingleOrDefaultAsync(p => p.Symbol == pairSymbol, ct);
        if (row is null || row.Status != PairStatus.Trading)
        {
            return;
        }

        row.Halt(time.GetUtcNow());
        await db.SaveChangesAsync(ct);

        var open = await db
            .Orders.AsNoTracking()
            .Where(o => o.Pair == pairSymbol)
            .Where(o =>
                o.Status == OrderStatus.New
                || o.Status == OrderStatus.PartiallyFilled
                || o.Status == OrderStatus.SuspendedPendingTrigger
            )
            .Select(o => o.OrderId)
            .ToListAsync(ct);
        // Resolved through a scope: the sink is constructed while the engine host itself is still being
        // built, so a constructor-injected gateway would create a DI cycle (sink -> gateway -> host -> sink).
        using (var cancelScope = scopeFactory.CreateScope())
        {
            var gateway = cancelScope.ServiceProvider.GetRequiredService<ICommandGateway>();
            foreach (var orderId in open)
            {
                _ = await gateway.SubmitCancelAsync(new CancelOrderCommandDto(pairSymbol, orderId), ct);
            }
        }

        using (var scope = scopeFactory.CreateScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<IAuditLog>()
                .AppendAsync(
                    new AuditEntryInput(
                        "Trading.PairAutoHalted",
                        AuditActorType.System,
                        ActorUserId: null,
                        "TradingPair",
                        SubjectId: null,
                        IpAddress: null,
                        UserAgent: null,
                        BeforeJson: $"{{ \"symbol\": \"{pairSymbol}\", \"status\": \"trading\" }}",
                        AfterJson: $"{{ \"symbol\": \"{pairSymbol}\", \"status\": \"halted\", \"lastTradePrice\": \"{AmountText.Format(trigger.Price)}\", \"canceledOrders\": \"{open.Count}\" }}"
                    ),
                    ct
                );
        }

        LogCircuitBreakerTripped(logger, pairSymbol, trigger.Price, open.Count);
    }

    private static object OrderPayload(OrderRecord row) =>
        new
        {
            orderId = row.OrderId,
            clientOrderId = row.ClientOrderId,
            pair = row.Pair,
            side = TradingEnumNames.Write(row.Side),
            type = TradingEnumNames.Write(row.Type),
            timeInForce = TradingEnumNames.Write(row.TimeInForce),
            price = row.Price is { } p ? AmountText.Format(p) : null,
            stopPrice = row.StopPrice is { } s ? AmountText.Format(s) : null,
            quantity = AmountText.Format(row.Quantity),
            filledQuantity = AmountText.Format(row.FilledQuantity),
            avgFillPrice = row.FilledQuantity > 0m ? AmountText.Format(row.FilledNotional / row.FilledQuantity) : null,
            status = TradingEnumNames.Write(row.Status),
            reason = row.Status == OrderStatus.Rejected
                ? TradingEnumNames.Write(row.RejectReason)
                : TradingEnumNames.Write(row.CancelReason),
            createdAt = row.CreatedAt,
            updatedAt = row.UpdatedAt,
        };

    private static object MyTradePayload(TradeExecutionRecord row, bool isMaker)
    {
        var (role, orderId, fee, feeAsset) = isMaker
            ? ("maker", row.MakerOrderId, row.MakerFee, row.MakerFeeAsset)
            : ("taker", row.TakerOrderId, row.TakerFee, row.TakerFeeAsset);
        var side = row.AggressorSide == OrderSide.Buy ? (isMaker ? "sell" : "buy") : (isMaker ? "buy" : "sell");
        return new
        {
            tradeId = row.TradeId,
            pair = row.Pair,
            orderId,
            role,
            side,
            price = AmountText.Format(row.Price),
            quantity = AmountText.Format(row.Quantity),
            fee = AmountText.Format(fee),
            feeAsset,
            timestamp = row.ExecutedAt,
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Engine events for unknown pair {Pair} dropped by the projection"
    )]
    private static partial void LogUnknownPair(ILogger logger, string pair);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Circuit breaker tripped for {Pair} at price {Price}; pair halted and {OpenOrders} open order(s) canceled"
    )]
    private static partial void LogCircuitBreakerTripped(ILogger logger, string pair, decimal price, int openOrders);
}
