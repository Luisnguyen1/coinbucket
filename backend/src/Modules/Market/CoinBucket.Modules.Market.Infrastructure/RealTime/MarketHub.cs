using CoinBucket.Modules.Market.Application.Abstractions;
using Microsoft.AspNetCore.SignalR;

namespace CoinBucket.Modules.Market.Infrastructure.RealTime;

/// <summary>Methods the server invokes on connected clients. Method names are part of the public contract.</summary>
public interface IMarketClient
{
    Task TickerUpdated(IReadOnlyList<TickerDto> tickers);
}

/// <summary>Public, anonymous real-time market feed at <c>/hubs/market</c>.</summary>
public sealed class MarketHub : Hub<IMarketClient>
{
    public const string Path = "/hubs/market";
}

internal sealed class SignalRTickerPublisher(IHubContext<MarketHub, IMarketClient> hub) : ITickerPublisher
{
    public Task PublishAsync(IReadOnlyList<TickerDto> tickers, CancellationToken cancellationToken) =>
        hub.Clients.All.TickerUpdated(tickers);
}
