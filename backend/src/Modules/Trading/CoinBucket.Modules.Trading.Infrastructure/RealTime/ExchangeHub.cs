using CoinBucket.BuildingBlocks.Infrastructure.Observability;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Infrastructure.MarketData;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Trading.Infrastructure.RealTime;

// ---------------------------------------------------------------------------------------------
// PUBLIC CONTRACT (MDX-001/002/003): hub /hubs/exchange, JSON. Amounts are STRINGS (ADR-0005).
// Client → server: Subscribe(pair), Unsubscribe(pair). Pair group pushes (public):
//   DepthUpdated  { pair, lastSequence, bids: [[price,qty]...desc], asks: [[price,qty]...asc] }   — top 20 full
//                                                                                 snapshot; on lastSequence gap > 1
//                                                                                 refetch REST depth to resync.
//   TradesUpdated { pair, trade: { id, price, quantity, side, timestamp } }                      — immediate
//   TickerUpdated { pair, stats: { lastPrice, changePercent, highPrice, lowPrice, volumeBase,
//                                   volumeQuote, bestBid, bestAsk } }                            — ~250ms cadence
// User events (JWT-authenticated connections only, targeted per user id):
//   OrderUpdated     { orderId, clientOrderId, pair, side, type, timeInForce, price, stopPrice,
//                      quantity, filledQuantity, avgFillPrice, status, reason, createdAt, updatedAt }
//   MyTradeExecuted  { tradeId, pair, orderId, role: "maker"|"taker", side, price, quantity, fee, feeAsset, timestamp }
//   BalancesChanged  { balances: [{ assetCode, available, locked }] }
// ---------------------------------------------------------------------------------------------

/// <summary>Methods the server invokes on connected clients. Method names and payload shapes are public contract.</summary>
public interface IExchangeClient
{
    /// <summary>Top-of-book snapshot for subscribers of the pair group; replace and compare lastSequence.</summary>
    Task DepthUpdated(DepthPushDto depth);

    /// <summary>One freshly executed trade for subscribers of the pair group (aggressor side).</summary>
    Task TradesUpdated(TradePushDto payload);

    /// <summary>Throttled rolling 24h stats for subscribers of the pair group.</summary>
    Task TickerUpdated(TickerPushDto payload);

    /// <summary>Order state change for the owning user (authenticated connections).</summary>
    Task OrderUpdated(object order);

    /// <summary>Fill from the user's perspective (authenticated connections).</summary>
    Task MyTradeExecuted(object trade);

    /// <summary>Balance snapshot after settlement touched the user's accounts (authenticated connections).</summary>
    Task BalancesChanged(object balances);
}

/// <summary>Depth hub payload: [price, quantity] string pairs, bids descending, asks ascending.</summary>
public sealed record DepthPushDto(string Pair, long LastSequence, string[][] Bids, string[][] Asks);

public sealed record TradePushDto(string Pair, TradeItemPushDto Trade);

public sealed record TradeItemPushDto(string Id, string Price, string Quantity, string Side, DateTimeOffset Timestamp);

public sealed record TickerPushDto(string Pair, TickerStatsPushDto Stats);

public sealed record TickerStatsPushDto(
    string? LastPrice,
    string? ChangePercent,
    string? HighPrice,
    string? LowPrice,
    string VolumeBase,
    string VolumeQuote,
    string? BestBid,
    string? BestAsk
);

/// <summary>
/// The exchange real-time feed at <c>/hubs/exchange</c> (public — anonymous market data; user events are
/// addressed with <c>Clients.User(userId)</c> and only reach JWT-authenticated connections, which
/// authenticate with the same query-string token as the other hubs). Subscribe/Unsubscribe join per-pair
/// groups so pushes are scoped to what each client renders.
/// </summary>
public sealed class ExchangeHub(HubConnectionMetrics metrics) : Hub<IExchangeClient>
{
    public const string Path = "/hubs/exchange";

    public override async Task OnConnectedAsync()
    {
        metrics.Connected(nameof(ExchangeHub));
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        metrics.Disconnected(nameof(ExchangeHub));
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>Subscribes the calling connection to depth/trades/ticker pushes for one pair (e.g. "BTCUSDT").</summary>
    public Task Subscribe(string pair) =>
        Groups.AddToGroupAsync(Context.ConnectionId, ExchangeMarketState.GroupName(pair));

    public Task Unsubscribe(string pair) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, ExchangeMarketState.GroupName(pair));
}

/// <summary>
/// Thin fan-out wrapper the projection service and workers use to push to the hub. The hub context is
/// resolved lazily (SignalR is registered by the API host; engine-only test hosts run without it — pushes
/// degrade to no-ops there). All amounts are formatted via <see cref="AmountText"/> so every wire payload
/// carries exact strings.
/// </summary>
public sealed class ExchangePushService(IServiceProvider services)
{
    private IHubContext<ExchangeHub, IExchangeClient>? _hub;

    private IHubContext<ExchangeHub, IExchangeClient>? Hub =>
        _hub ??= services.GetService<IHubContext<ExchangeHub, IExchangeClient>>();

    public Task TradesUpdatedAsync(
        string pair,
        string tradeId,
        decimal price,
        decimal quantity,
        string side,
        DateTimeOffset timestamp
    )
    {
        if (Hub is not { } hub)
        {
            return Task.CompletedTask;
        }

        var payload = new TradePushDto(
            pair,
            new TradeItemPushDto(tradeId, AmountText.Format(price), AmountText.Format(quantity), side, timestamp)
        );
        return hub.Clients.Group(ExchangeMarketState.GroupName(pair)).TradesUpdated(payload);
    }

    public Task DepthUpdatedAsync(DepthPushDto depth) =>
        Hub is { } hub
            ? hub.Clients.Group(ExchangeMarketState.GroupName(depth.Pair)).DepthUpdated(depth)
            : Task.CompletedTask;

    public Task TickerUpdatedAsync(string pair, TickerStatsPushDto stats) =>
        Hub is { } hub
            ? hub.Clients.Group(ExchangeMarketState.GroupName(pair)).TickerUpdated(new TickerPushDto(pair, stats))
            : Task.CompletedTask;

    public Task OrderUpdatedAsync(Guid userId, object order) =>
        Hub is { } hub ? hub.Clients.User(userId.ToString()).OrderUpdated(order) : Task.CompletedTask;

    public Task MyTradeExecutedAsync(Guid userId, object trade) =>
        Hub is { } hub ? hub.Clients.User(userId.ToString()).MyTradeExecuted(trade) : Task.CompletedTask;

    public Task BalancesChangedAsync(Guid userId, object balances) =>
        Hub is { } hub ? hub.Clients.User(userId.ToString()).BalancesChanged(balances) : Task.CompletedTask;
}
