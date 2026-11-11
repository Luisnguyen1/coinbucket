using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;
using CoinBucket.Modules.Trading.Domain.Orders;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using CoinBucket.Modules.Trading.Infrastructure.MarketData;
using CoinBucket.Modules.Trading.Infrastructure.RealTime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Trading.Infrastructure.Workers;

/// <summary>
/// Depth/ticker fan-out (MDX-001/003): whenever a pair's book changed (the projection marks it dirty), the
/// next tick — at most every <c>TradingEngine:MarketDataPushIntervalMs</c> (250 ms default) per pair —
/// captures the pair's engine state, aggregates the full depth cache (top 100) and pushes a top-20 full
/// snapshot plus the rolling 24h ticker to the pair's hub group. Trades push immediately from the
/// projection, never throttled here.
/// </summary>
internal sealed partial class MarketDataPublisherWorker(
    IServiceScopeFactory scopeFactory,
    ExchangeMarketState marketState,
    ExchangePushService push,
    IOptions<TradingEngineOptions> options,
    ILogger<MarketDataPublisherWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMilliseconds(Math.Max(50, options.Value.MarketDataPushIntervalMs));
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await PublishOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogPublishFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task PublishOnceAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var host = scope.ServiceProvider.GetRequiredService<TradingEngineHost>();

        foreach (var state in marketState.AllPairs)
        {
            if (!state.IsDepthDirty)
            {
                continue;
            }

            var captured = host.CaptureState(state.Symbol);
            if (captured.IsFailure || !host.TryGetPairConfig(state.Symbol, out var config))
            {
                state.MarkDepthDirty(); // retry next tick (pair loop not up yet)
                continue;
            }

            var snapshot = captured.Value;
            var (bids, asks) = AggregateDepth(snapshot, config);
            state.UpdateDepth(snapshot.Sequence, bids, asks);

            var pushLevels = Math.Min(options.Value.DepthPushLevels, options.Value.DepthCacheLevels);
            await push.DepthUpdatedAsync(
                new DepthPushDto(
                    state.Symbol,
                    snapshot.Sequence,
                    [.. state.GetBids(pushLevels).Select(FormatLevel)],
                    [.. state.GetAsks(pushLevels).Select(FormatLevel)]
                )
            );

            var ticker = state.BuildTicker();
            await push.TickerUpdatedAsync(
                state.Symbol,
                new TickerStatsPushDto(
                    ticker.LastPrice is { } last ? AmountText.Format(last) : null,
                    ticker.ChangePercent is { } change ? AmountText.Format(change) : null,
                    ticker.HighPrice is { } high ? AmountText.Format(high) : null,
                    ticker.LowPrice is { } low ? AmountText.Format(low) : null,
                    AmountText.Format(ticker.VolumeBase),
                    AmountText.Format(ticker.VolumeQuote),
                    ticker.BestBid is { } bid ? AmountText.Format(bid) : null,
                    ticker.BestAsk is { } ask ? AmountText.Format(ask) : null
                )
            );
        }
    }

    /// <summary>Price-level aggregation of the resting book: bids (buy) descend, asks (sell) ascend; parked
    /// stops don't quote. Scaled engine units convert to decimals exactly once, here.</summary>
    internal static (List<DepthLevel> Bids, List<DepthLevel> Asks) AggregateDepth(
        EngineSnapshotState snapshot,
        PairConfig config
    )
    {
        var bids = new Dictionary<long, long>();
        var asks = new Dictionary<long, long>();
        foreach (var order in snapshot.Orders)
        {
            if (order.Status is not (OrderStatus.New or OrderStatus.PartiallyFilled) || order.Price == 0)
            {
                continue;
            }

            var remaining = order.Quantity - order.FilledQuantity;
            if (remaining <= 0)
            {
                continue;
            }

            var book = order.Side == OrderSide.Buy ? bids : asks;
            book[order.Price] = book.GetValueOrDefault(order.Price) + remaining;
        }

        return (
            [.. bids.OrderByDescending(b => b.Key).Select(ToLevel(config))],
            [.. asks.OrderBy(a => a.Key).Select(ToLevel(config))]
        );

        static Func<KeyValuePair<long, long>, DepthLevel> ToLevel(PairConfig config) =>
            level => new DepthLevel(config.PriceToDecimal(level.Key), config.QuantityToDecimal(level.Value));
    }

    private static string[] FormatLevel(DepthLevel level) =>
        [AmountText.Format(level.Price), AmountText.Format(level.Quantity)];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Market data publish pass failed; retrying on next tick")]
    private static partial void LogPublishFailed(ILogger logger, Exception exception);
}
