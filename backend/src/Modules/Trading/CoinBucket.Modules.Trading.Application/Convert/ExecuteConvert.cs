using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Application.Orders;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Trading.Application.Convert;

public sealed record ExecuteConvertCommand(Guid UserId, Guid QuoteId) : ICommand<ConvertResultDto>;

/// <summary>
/// Executes a quote (PRD-001) inside its validity window:
/// (1) slippage re-check — the route is re-walked against the CURRENT book and refused with
/// <see cref="TradingErrors.ConvertSlippageExceeded"/> beyond tolerance BEFORE any order is submitted;
/// (2) the quote is atomically claimed (single-use);
/// (3) each leg is a MARKET order placed as the user through the real placement handler (filters, funds
/// locks, settlement all apply — invoked directly like the demo bot does), so a convert is an ordinary
/// trade pair and fees/locks/release behave identically. Market orders never rest, so legs always reach a
/// terminal state; leftover locked funds are released by the existing settlement path.
/// Retrying a completed execution replays the stored result.
/// </summary>
internal sealed partial class ExecuteConvertHandler(
    IConvertQuoteStore store,
    ITradingDbContext db,
    IExchangeMarketData marketData,
    IServiceScopeFactory scopeFactory,
    IOptions<ConvertQuoteOptions> options,
    TimeProvider timeProvider,
    ILogger<ExecuteConvertHandler> logger
) : ICommandHandler<ExecuteConvertCommand, ConvertResultDto>
{
    private static readonly TimeSpan LegSettleTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(200);

    public async Task<Result<ConvertResultDto>> Handle(
        ExecuteConvertCommand command,
        CancellationToken cancellationToken
    )
    {
        var quote = store.Find(command.QuoteId);
        if (quote is null || quote.UserId != command.UserId)
        {
            return TradingErrors.ConvertQuoteNotFound(command.QuoteId);
        }

        // Replay of a finished execution: same numbers, no new orders.
        if (quote.Result is { } finished)
        {
            return finished;
        }

        if (quote.IsConsumed)
        {
            return TradingErrors.ConvertQuoteInProgress(command.QuoteId);
        }

        if (timeProvider.GetUtcNow() > quote.ExpiresAt)
        {
            return TradingErrors.ConvertQuoteExpired(command.QuoteId);
        }

        var settings = options.Value;
        var legPairs = new List<TradingPair>(quote.Legs.Count);
        foreach (var leg in quote.Legs)
        {
            var pair = await db.Pairs.AsNoTracking().SingleOrDefaultAsync(p => p.Symbol == leg.Pair, cancellationToken);
            if (pair is null || pair.Status != PairStatus.Trading)
            {
                return TradingErrors.ConvertIncomplete($"pair '{leg.Pair}' is no longer trading.");
            }

            legPairs.Add(pair);
        }

        // --- Slippage protection: re-walk the route identically and compare against the stored quote.
        var currentOutput = quote.FromAmount;
        for (var i = 0; i < quote.Legs.Count; i++)
        {
            var walk = ConvertPricing.WalkLeg(
                marketData,
                legPairs[i],
                quote.Legs[i],
                currentOutput,
                applyBuyBufferScaling: true
            );
            if (walk.IsFailure)
            {
                return walk.Error;
            }

            currentOutput = walk.Value;
        }

        if (currentOutput <= 0m || quote.ToAmount <= 0m)
        {
            return TradingErrors.ConvertBookUnavailable(quote.Legs[0].Pair);
        }

        var deviationPct = Math.Abs(currentOutput - quote.ToAmount) / quote.ToAmount * 100m;
        if (deviationPct > settings.SlippageTolerancePercent)
        {
            return TradingErrors.ConvertSlippageExceeded(settings.SlippageTolerancePercent);
        }

        if (!quote.TryConsume())
        {
            return TradingErrors.ConvertQuoteInProgress(command.QuoteId);
        }

        // --- Execute the legs sequentially; each leg's ACTUAL output prices the next one.
        //
        // Every leg runs in its OWN DI scope: a leg's funds lock reads the touched ledger accounts
        // under FOR UPDATE, but EF identity resolution inside a shared scope would serve the account
        // entity tracked by the PREVIOUS leg's placement (with its pre-settlement balance) instead of
        // the committed row — a guaranteed InsufficientFunds on the second leg. Fresh scope per leg
        // = fresh DbContext = committed balances (the demo bot uses the same pattern).
        var deadline = timeProvider.GetUtcNow() + LegSettleTimeout * quote.Legs.Count;

        var legInput = quote.FromAmount;
        OrderRecord? firstRow = null;
        OrderRecord? lastRow = null;
        for (var i = 0; i < quote.Legs.Count; i++)
        {
            var leg = quote.Legs[i];
            var pair = legPairs[i];

            await using var legScope = scopeFactory.CreateAsyncScope();
            var legLedger = legScope.ServiceProvider.GetRequiredService<ILedgerApi>();
            var legPlacer = legScope.ServiceProvider.GetRequiredService<
                ICommandHandler<PlaceOrderCommand, PlacedOrderDto>
            >();
            await legLedger.EnsureAccountsAsync(command.UserId, cancellationToken);

            // SELL legs lock the exact base quantity, so market orders are race-free. BUY legs lock
            // qty × limit price, so they go out as IOC LIMIT orders at a price capped just above the
            // walked book — deterministic to lock, and if the book thins the IOC simply fills less
            // instead of the placement estimate ballooning past the balance.
            ConvertPricing.LegOrder order;
            if (leg.SellBase)
            {
                var quantity = ConvertBook.RoundDownToStep(legInput, pair.StepSize);
                if (quantity <= 0m)
                {
                    return FailAndRelease(
                        quote,
                        i == 0,
                        TradingErrors.ConvertAmountNotStepAligned(legInput, pair.StepSize)
                    );
                }

                order = new ConvertPricing.LegOrder("sell", "market", null, quantity, null);
            }
            else
            {
                var balances = await legLedger.GetBalancesAsync(command.UserId, cancellationToken);
                var available = balances.FirstOrDefault(b => b.AssetCode == leg.InputAsset)?.Available ?? 0m;
                if (available <= 0m)
                {
                    return FailAndRelease(
                        quote,
                        i == 0,
                        new InsufficientFundsError(leg.InputAsset, legInput, available)
                    );
                }

                // Clamped to the actually available input: the previous leg's proceeds net of fees may
                // differ from the quote-time walk.
                order = ConvertPricing.BuildBuyLimitIoc(marketData, pair, leg, Math.Min(legInput, available));
                if (order.Quantity <= 0m)
                {
                    return FailAndRelease(quote, i == 0, TradingErrors.ConvertBelowMinimum());
                }
            }

            var placed = await legPlacer.Handle(
                new PlaceOrderCommand(
                    command.UserId,
                    leg.Pair,
                    order.Side,
                    order.Type,
                    order.TimeInForce,
                    Quantity: AmountText.Format(order.Quantity),
                    Price: order.Price is { } p ? AmountText.Format(p) : null,
                    StopPrice: null,
                    Stp: "none", // a convert must always cross, even against the user's own resting orders
                    ClientOrderId: null,
                    IdempotencyKey: null
                ),
                cancellationToken
            );

            if (placed.IsFailure)
            {
                return FailAndRelease(
                    quote,
                    i == 0,
                    i == 0
                        ? placed.Error
                        : TradingErrors.ConvertIncomplete(
                            $"the {leg.Pair} leg failed ({placed.Error.Code}: {placed.Error.Description})"
                        )
                );
            }

            if (placed.Value.Status == "rejected")
            {
                var rejection = TradingErrors.ConvertIncomplete(
                    $"the {leg.Pair} leg was rejected ({placed.Value.Reason ?? "unknown reason"})."
                );
                return FailAndRelease(quote, i == 0, rejection);
            }

            var row = await WaitForTerminalAsync(placed.Value.OrderId, deadline, cancellationToken);
            if (row is null)
            {
                // The command is durable in the engine; fills/outcome arrive asynchronously. Report
                // incomplete — funds never disappear: unfilled remainder unlocks at terminal.
                return TradingErrors.ConvertIncomplete($"the {leg.Pair} leg did not settle in time.");
            }

            firstRow ??= row;
            lastRow = row;

            // Actual output of this leg prices the next: sell → quote received (notional); buy → base filled.
            legInput = leg.SellBase ? row.FilledNotional : row.FilledQuantity;
        }

        var fromSpent = quote.Legs[0].SellBase ? quote.FromAmount : firstRow!.FilledNotional;
        var toReceived = quote.Legs[^1].SellBase ? lastRow!.FilledNotional : lastRow!.FilledQuantity;
        if (fromSpent <= 0m || toReceived <= 0m)
        {
            return TradingErrors.ConvertIncomplete(
                $"the conversion filled {AmountText.Format(toReceived)} {quote.ToAsset}; no further action was taken."
            );
        }

        var result = new ConvertResultDto(
            quote.QuoteId,
            quote.FromAsset,
            quote.ToAsset,
            AmountText.Format(fromSpent),
            AmountText.Format(toReceived),
            AmountText.Format(toReceived / fromSpent)
        );

        var actualDeviationPct = Math.Abs(toReceived - quote.ToAmount) / quote.ToAmount * 100m;
        if (actualDeviationPct > settings.SlippageTolerancePercent)
        {
            // The pre-trade check passed but the fills drifted (race with other traders). The conversion
            // happened at market; report actuals and log for monitoring.
            LogDrifted(logger, quote.QuoteId, actualDeviationPct);
        }

        store.SetResult(quote, result);
        return result;
    }

    /// <summary>
    /// A failure before any order was submitted releases the claim so the user can retry within the quote's
    /// validity; after a leg executed the conversion state is real, so the quote stays consumed.
    /// </summary>
    private static Result<ConvertResultDto> FailAndRelease(ConvertQuote quote, bool firstLeg, Error error)
    {
        if (firstLeg)
        {
            quote.Release();
        }

        return Result.Failure<ConvertResultDto>(error);
    }

    private async Task<OrderRecord?> WaitForTerminalAsync(Guid orderId, DateTimeOffset deadline, CancellationToken ct)
    {
        while (timeProvider.GetUtcNow() < deadline)
        {
            var row = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.OrderId == orderId, ct);
            if (row is { IsTerminal: true })
            {
                return row;
            }

            await Task.Delay(PollInterval, timeProvider, ct);
        }

        return null;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Convert {QuoteId} filled beyond the slippage tolerance ({Deviation:F2}%); reported actual amounts"
    )]
    private static partial void LogDrifted(ILogger logger, Guid quoteId, decimal deviation);
}
