using CoinBucket.BuildingBlocks.Infrastructure.Observability;
using CoinBucket.Modules.Market.Application.Abstractions;
using Microsoft.AspNetCore.SignalR;

namespace CoinBucket.Modules.Market.Infrastructure.RealTime;

/// <summary>Methods the server invokes on connected clients. Method names are part of the public contract.</summary>
public interface IMarketClient
{
    /// <summary>Batch of price updates for every tracked coin (market table). Existing global contract.</summary>
    Task TickerUpdated(IReadOnlyList<TickerDto> tickers);

    /// <summary>Single-coin tick for clients subscribed to that coin's group via <see cref="MarketHub.SubscribeCoin"/> (RT-002).</summary>
    Task CoinTickUpdated(TickerDto ticker);
}

/// <summary>
/// Public, anonymous real-time market feed at <c>/hubs/market</c>. Besides the global
/// <c>TickerUpdated</c> batch, clients can join per-coin groups to receive <c>CoinTickUpdated</c> pushes
/// sized for the coin-detail page.
/// </summary>
public sealed class MarketHub(HubConnectionMetrics metrics) : Hub<IMarketClient>
{
    public const string Path = "/hubs/market";

    public override async Task OnConnectedAsync()
    {
        metrics.Connected(nameof(MarketHub));
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        metrics.Disconnected(nameof(MarketHub));
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>Subscribes the calling connection to pushes for one coin (e.g. "bitcoin"). Case-insensitive.</summary>
    public Task SubscribeCoin(string slug) => Groups.AddToGroupAsync(Context.ConnectionId, CoinGroupName(slug));

    public Task UnsubscribeCoin(string slug) => Groups.RemoveFromGroupAsync(Context.ConnectionId, CoinGroupName(slug));

    public static string CoinGroupName(string slug) => $"coin:{slug.Trim().ToLowerInvariant()}";
}

internal sealed class SignalRTickerPublisher(IHubContext<MarketHub, IMarketClient> hub) : ITickerPublisher
{
    public async Task PublishAsync(IReadOnlyList<TickerDto> tickers, CancellationToken cancellationToken)
    {
        // Global batch first (market table contract), then per-coin pushes to subscribed groups (RT-002).
        await hub.Clients.All.TickerUpdated(tickers);

        foreach (var group in tickers.GroupBy(t => MarketHub.CoinGroupName(t.Slug)))
        {
            // Group keys collapse duplicates; each subscriber gets one tick per coin per sync.
            await hub.Clients.Group(group.Key).CoinTickUpdated(group.First());
        }
    }
}
