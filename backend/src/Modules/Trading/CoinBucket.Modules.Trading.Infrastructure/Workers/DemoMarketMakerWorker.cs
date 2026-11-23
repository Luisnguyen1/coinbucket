using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Market.Contracts;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Application.Orders;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain.Orders;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using CoinBucket.Modules.Trading.Infrastructure.Locking;
using CoinBucket.Modules.Trading.Infrastructure.MarketData;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using OrderCancelReason = CoinBucket.Modules.Trading.Domain.Orders.OrderCancelReason;
using OrderRejectReason = CoinBucket.Modules.Trading.Domain.Orders.OrderRejectReason;
using OrderSide = CoinBucket.Modules.Trading.Domain.Orders.OrderSide;
using OrderStatus = CoinBucket.Modules.Trading.Domain.Orders.OrderStatus;
using OrderType = CoinBucket.Modules.Trading.Domain.Orders.OrderType;
using PlacedOrderDto = CoinBucket.Modules.Trading.Application.Orders.PlacedOrderDto;
using SelfTradePreventionMode = CoinBucket.Modules.Trading.Domain.Orders.SelfTradePreventionMode;
using TimeInForce = CoinBucket.Modules.Trading.Domain.Orders.TimeInForce;

namespace CoinBucket.Modules.Trading.Infrastructure.Workers;

/// <summary>
/// Demo market maker (MDX demo data): keeps two-sided quotes alive around the pair's price (re-quoting when
/// trades consume levels or the reference drifts) and periodically crosses the spread with small market
/// orders so the exchange has live depth/trades/tickers for the terminal demo. Enabled when
/// <c>TradingEngine:DemoMarketMaker</c> is set, defaulting to enabled only in Development; leader-gated on
/// Redis. Trades through the REAL placement path (locks, filters, settlement) with STP "none" so it may
/// trade against its own resting quotes. Funds itself once per asset via a system adjustment entry.
/// </summary>
internal sealed partial class DemoMarketMakerWorker(
    IServiceScopeFactory scopeFactory,
    IDbContextFactory<TradingDbContext> dbFactory,
    ExchangeMarketState marketState,
    ICommandGateway gateway,
    IConnectionMultiplexer redis,
    IOptions<TradingEngineOptions> options,
    IWebHostEnvironment environment,
    ILogger<DemoMarketMakerWorker> logger
) : BackgroundService
{
    /// <summary>Deterministic identity so restarts reuse the same account and open orders.</summary>
    internal static readonly Guid BotUserId = new("6a5e0000-0000-7000-8000-00000000b077");

    private const string LockKey = "coinbucket:trading:demo-market-maker";
    private static readonly TimeSpan LoopInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ReladderInterval = TimeSpan.FromSeconds(30);

    private static readonly Dictionary<string, decimal> FallbackSeedPrices = new()
    {
        ["BTCUSDT"] = 65_000m,
        ["ETHUSDT"] = 3_200m,
        ["BNBUSDT"] = 600m,
    };

    private readonly Dictionary<string, (DateTimeOffset At, decimal Reference)> _ladders = new();
    private readonly Dictionary<string, DateTimeOffset> _nextMarketOrderAt = new();
    private readonly Random _random = Random.Shared;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = options.Value.DemoMarketMaker ?? environment.IsDevelopment();
        if (!enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(LoopInterval);
        var lease = LoopInterval * 5;
        do
        {
            try
            {
                var handle = await TradingLeaderLock.TryAcquireAsync(
                    redis.GetDatabase(),
                    LockKey,
                    lease,
                    stoppingToken
                );
                if (handle is null)
                {
                    continue;
                }

                await using (handle)
                {
                    await RunCycleAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogCycleFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunCycleAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var pairs = await db
            .Pairs.AsNoTracking()
            .Where(p => p.Status == PairStatus.Trading)
            .OrderBy(p => p.Symbol)
            .ToListAsync(ct);
        if (pairs.Count == 0)
        {
            return;
        }

        await EnsureFundedAsync(pairs, ct);
        var references = await ResolveReferencesAsync(pairs, ct);

        foreach (var pair in pairs)
        {
            var reference = references[pair.Symbol];
            var state = marketState.EnsurePair(pair.Symbol);
            var liveReference = state.LastTradePrice ?? reference;

            var openOrders = await db
                .Orders.AsNoTracking()
                .Where(o => o.UserId == BotUserId && o.Pair == pair.Symbol)
                .Where(o =>
                    o.Status == OrderStatus.New
                    || o.Status == OrderStatus.PartiallyFilled
                    || o.Status == OrderStatus.SuspendedPendingTrigger
                )
                .Select(o => o.OrderId)
                .ToListAsync(ct);

            var ladder = _ladders.GetValueOrDefault(pair.Symbol);
            var drift =
                ladder.At != default && ladder.Reference != 0m
                    ? Math.Abs(liveReference - ladder.Reference) / ladder.Reference
                    : 1m;
            if (openOrders.Count < 6 || drift > 0.005m || DateTimeOffset.UtcNow - ladder.At > ReladderInterval)
            {
                await CancelAllAsync(pair.Symbol, openOrders, ct);
                await PlaceLadderAsync(pair, liveReference, ct);
                _ladders[pair.Symbol] = (DateTimeOffset.UtcNow, liveReference);
            }

            var nextMarket = _nextMarketOrderAt.GetValueOrDefault(pair.Symbol);
            if (nextMarket == default || DateTimeOffset.UtcNow >= nextMarket)
            {
                await PlaceMarketOrderAsync(pair, liveReference, ct);
                _nextMarketOrderAt[pair.Symbol] = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(_random.Next(2, 7));
            }
        }
    }

    /// <summary>One-time credit of the bot's trading funds from the system Adjustment account, per asset.</summary>
    private async Task EnsureFundedAsync(IReadOnlyList<TradingPair> pairs, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        await ledger.EnsureAccountsAsync(BotUserId, ct);

        var assets = pairs
            .SelectMany(p =>
                new[] { (p.BaseAsset, options.Value.DemoBotBaseFunds), (p.QuoteAsset, options.Value.DemoBotQuoteFunds) }
            )
            .GroupBy(a => a.Item1)
            .ToDictionary(g => g.Key, g => g.Sum(a => a.Item2));

        foreach (var (asset, amount) in assets)
        {
            var credit = await ledger.PostAsync(
                new JournalEntryRequest(
                    "Adjustment",
                    BotUserId,
                    [
                        new LedgerPostingRequest(BotUserId, LedgerAccountPurpose.Available, asset, amount),
                        new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, asset, -amount),
                    ],
                    LedgerActorType.System,
                    Memo: "demo market maker funding",
                    IdempotencyKey: $"demobot:fund:{asset}"
                ),
                ct
            );
            if (credit.IsSuccess && !credit.Value.Replayed)
            {
                LogBotFunded(logger, asset, amount);
            }
        }
    }

    private async Task<Dictionary<string, decimal>> ResolveReferencesAsync(
        IReadOnlyList<TradingPair> pairs,
        CancellationToken ct
    )
    {
        var references = new Dictionary<string, decimal>();
        foreach (var pair in pairs)
        {
            references[pair.Symbol] = FallbackSeedPrices.GetValueOrDefault(pair.Symbol, 100m);
        }

        foreach (var entry in options.Value.DemoSeedPrices)
        {
            var parts = entry.Split('=', 2);
            if (parts.Length == 2 && AmountText.TryParse(parts[1], out var configured))
            {
                references[parts[0].Trim().ToUpperInvariant()] = configured;
            }
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var market = scope.ServiceProvider.GetRequiredService<IMarketApi>();
            var live = await market.GetPricesBySymbolUsdAsync([.. pairs.Select(p => p.BaseAsset)], ct);
            foreach (var pair in pairs)
            {
                if (live.TryGetValue(pair.BaseAsset, out var price) && price > 0m)
                {
                    references[pair.Symbol] = price; // realistic anchor from the Market module when available
                }
            }
        }
        catch (Exception ex)
        {
            LogReferenceLookupFailed(logger, ex);
        }

        return references;
    }

    private async Task CancelAllAsync(string symbol, IReadOnlyList<Guid> orderIds, CancellationToken ct)
    {
        foreach (var orderId in orderIds)
        {
            _ = await gateway.SubmitCancelAsync(new CancelOrderCommandDto(symbol, orderId), ct);
        }
    }

    private async Task PlaceLadderAsync(TradingPair pair, decimal reference, CancellationToken ct)
    {
        var levels = _random.Next(3, 9); // 3–8 levels per side
        var spreadPct = (decimal)(_random.Next(5, 21)) / 100m / 10m; // 0.05%–0.2%
        for (var i = 1; i <= levels; i++)
        {
            var offsetPercent = spreadPct * i + spreadPct / 2m; // e.g. level 1 at ~0.075%, level 8 at ~0.8%
            var bid = RoundToTick(reference * (1m - offsetPercent / 100m), pair.TickSize);
            var ask = RoundToTick(reference * (1m + offsetPercent / 100m), pair.TickSize);
            var quantity = QuantityForNotional(pair, reference);

            _ = await PlaceAsync(pair.Symbol, "sell", "limit", quantity, ask, ct);
            _ = await PlaceAsync(pair.Symbol, "buy", "limit", quantity, bid, ct);
        }
    }

    private async Task PlaceMarketOrderAsync(TradingPair pair, decimal reference, CancellationToken ct)
    {
        var side = _random.Next(0, 2) == 0 ? "buy" : "sell";
        var quantity = QuantityForNotional(pair, reference);
        var placed = await PlaceAsync(pair.Symbol, side, "market", quantity, null, ct);
        if (placed is { IsSuccess: true })
        {
            LogBotTraded(logger, pair.Symbol, side, quantity);
        }
    }

    /// <summary>Places through the real handler so filters, locks, bands and settlement all apply.</summary>
    private async Task<Result<PlacedOrderDto>?> PlaceAsync(
        string symbol,
        string side,
        string type,
        decimal quantity,
        decimal? price,
        CancellationToken ct
    )
    {
        using var scope = scopeFactory.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<PlaceOrderCommand, PlacedOrderDto>>();
        try
        {
            return await handler.Handle(
                new PlaceOrderCommand(
                    BotUserId,
                    symbol,
                    side,
                    type,
                    TimeInForce: null,
                    AmountText.Format(quantity),
                    price is null ? null : AmountText.Format(price.Value),
                    StopPrice: null,
                    Stp: "none",
                    ClientOrderId: null,
                    IdempotencyKey: null
                ),
                ct
            );
        }
        catch (Exception ex)
        {
            LogBotOrderFailed(logger, symbol, side, ex.Message);
            return null;
        }
    }

    private decimal QuantityForNotional(TradingPair pair, decimal price)
    {
        // Enough to clear minNotional, sized randomly within the step filter.
        var minQuantity = pair.MinNotional / Math.Max(price, 0.00000001m) * 1.2m;
        var steps = Math.Max(2m, Math.Ceiling(minQuantity / pair.StepSize));
        steps *= _random.Next(2, 11); // up to ~10x the minimum
        var raw = steps * pair.StepSize;
        return raw < pair.StepSize ? pair.StepSize : raw;
    }

    private static decimal RoundToTick(decimal price, decimal tick)
    {
        if (tick <= 0m)
        {
            return price;
        }

        return Math.Floor(price / tick) * tick;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo market maker funded with {Amount} {Asset}")]
    private static partial void LogBotFunded(ILogger logger, string asset, decimal amount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo bot traded {Quantity} {Pair} ({Side})")]
    private static partial void LogBotTraded(ILogger logger, string pair, string side, decimal quantity);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo bot order failed on {Pair} ({Side}): {Reason}")]
    private static partial void LogBotOrderFailed(ILogger logger, string pair, string side, string reason);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Demo market maker reference price lookup failed; using fallbacks"
    )]
    private static partial void LogReferenceLookupFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo market maker cycle failed; retrying on next tick")]
    private static partial void LogCycleFailed(ILogger logger, Exception exception);
}
