using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CoinBucket.Modules.Market.Application.Abstractions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Market.Infrastructure.RealTime;

/// <summary>Methods the server invokes on connected clients. Method names are part of the public contract.</summary>
public interface IMarketClient
{
    /// <summary>Batch of price updates for every tracked coin (market table). Existing global contract.</summary>
    Task TickerUpdated(IReadOnlyList<TickerDto> tickers);

    /// <summary>Single-coin tick for clients subscribed to that coin's group via <see cref="MarketHub.SubscribeCoin"/> (RT-002).</summary>
    Task CoinTickUpdated(TickerDto ticker);
}

/// <summary>Latest known ticker per coin, so a new subscriber gets a price immediately (RT-002).</summary>
public interface ITickerSnapshotStore
{
    IReadOnlyList<TickerDto> GetSnapshot(IEnumerable<string> slugs);
}

public sealed record SubscribeTickersResult(IReadOnlyList<string> Accepted, IReadOnlyList<string> Rejected);

/// <summary>
/// Public, anonymous real-time market feed at <c>/hubs/market</c>. Besides the global
/// <c>TickerUpdated</c> batch, clients can join per-coin groups to receive <c>CoinTickUpdated</c> pushes
/// sized for the coin-detail page.
/// </summary>
public sealed partial class MarketHub(ITickerSnapshotStore snapshots, ILogger<MarketHub> logger) : Hub<IMarketClient>
{
    private const string SubsKey = "cb:subs";
    private const string RateKey = "cb:rate";
    private const int MaxSlugsPerCall = 50;
    private const int MaxSlugsPerConnection = 200;
    private const int MaxSubscribeCalls = 20;
    private static readonly TimeSpan RateWindow = TimeSpan.FromSeconds(10);

    [GeneratedRegex("^[a-z0-9-]{1,100}$")]
    private static partial Regex SlugPattern();

    public const string Path = "/hubs/market";

    /// <summary>Subscribes the calling connection to pushes for one coin (e.g. "bitcoin"). Case-insensitive.</summary>
    public Task SubscribeCoin(string slug) => Groups.AddToGroupAsync(Context.ConnectionId, CoinGroupName(slug));

    public Task UnsubscribeCoin(string slug) => Groups.RemoveFromGroupAsync(Context.ConnectionId, CoinGroupName(slug));

    public static string CoinGroupName(string slug) => $"coin:{slug.Trim().ToLowerInvariant()}";

    public override async Task OnConnectedAsync()
    {
        var mode = Context.GetHttpContext()?.Request.Query["subscribe"].ToString();
        if (!string.Equals(mode, "manual", StringComparison.OrdinalIgnoreCase))
        {
            // Legacy clients (no ?subscribe=manual) keep receiving the full batch.
            await Groups.AddToGroupAsync(Context.ConnectionId, MarketHubGroups.AllTickers);
        }

        await base.OnConnectedAsync();
    }

    public async Task<SubscribeTickersResult> SubscribeTickers(string[] slugs)
    {
        EnforceRateLimit();
        var (accepted, rejected) = Normalize(slugs, MaxSlugsPerCall);
        var subs = GetSubs();

        lock (subs)
        {
            var newCount = accepted.Count(s => !subs.Contains(s));
            if (subs.Count + newCount > MaxSlugsPerConnection)
            {
                throw new HubException("Market.SubscriptionLimitExceeded");
            }

            foreach (var slug in accepted)
            {
                subs.Add(slug);
            }
        }

        foreach (var slug in accepted)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, MarketHubGroups.Ticker(slug));
        }

        LogSubscribed(accepted.Count, rejected.Count);
        return new SubscribeTickersResult(accepted, rejected);
    }

    public async Task UnsubscribeTickers(string[] slugs)
    {
        var (valid, _) = Normalize(slugs, MaxSlugsPerCall);
        var subs = GetSubs();

        lock (subs)
        {
            foreach (var slug in valid)
            {
                subs.Remove(slug);
            }
        }

        foreach (var slug in valid)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, MarketHubGroups.Ticker(slug));
        }
        LogUnsubscribed(valid.Count);
    }

    public Task SubscribeAllTickers()
    {
        EnforceRateLimit();
        LogSubscribedAll();
        return Groups.AddToGroupAsync(Context.ConnectionId, MarketHubGroups.AllTickers);
    }

    public Task UnsubscribeAllTickers()
    {
        LogUnsubscribedAll();
        return Groups.RemoveFromGroupAsync(Context.ConnectionId, MarketHubGroups.AllTickers);
    }

    public Task<IReadOnlyList<TickerDto>> GetTickerSnapshot(string[] slugs)
    {
        var (valid, _) = Normalize(slugs, MaxSlugsPerConnection);
        return Task.FromResult(snapshots.GetSnapshot(valid));
    }

    /// <summary>Trims, lowercases and de-duplicates. Malformed slugs go to the rejected list.</summary>
    private static (List<string> Valid, List<string> Rejected) Normalize(string[]? slugs, int maxPerCall)
    {
        if (slugs is null || slugs.Length == 0)
        {
            throw new HubException("Market.InvalidSubscription");
        }

        if (slugs.Length > maxPerCall)
        {
            throw new HubException("Market.SubscriptionLimitExceeded");
        }

        var valid = new List<string>();
        var rejected = new List<string>();
        var seen = new HashSet<string>();

        foreach (var raw in slugs)
        {
            var slug = raw?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!SlugPattern().IsMatch(slug))
            {
                rejected.Add(raw ?? string.Empty);
            }
            else if (seen.Add(slug))
            {
                valid.Add(slug);
            }
        }

        return (valid, rejected);
    }

    private HashSet<string> GetSubs()
    {
        if (Context.Items[SubsKey] is HashSet<string> existing)
        {
            return existing;
        }

        var created = new HashSet<string>();
        Context.Items[SubsKey] = created;
        return created;
    }

    /// <summary>At most 20 subscribe calls per 10 seconds per connection.</summary>
    private void EnforceRateLimit()
    {
        if (Context.Items[RateKey] is not Queue<DateTime> calls)
        {
            calls = new Queue<DateTime>();
            Context.Items[RateKey] = calls;
        }

        lock (calls)
        {
            var now = DateTime.UtcNow;
            while (calls.Count > 0 && now - calls.Peek() > RateWindow)
            {
                calls.Dequeue();
            }

            if (calls.Count >= MaxSubscribeCalls)
            {
                throw new HubException("Market.SubscriptionLimitExceeded");
            }

            calls.Enqueue(now);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Ticker subscribe: {Accepted} accepted, {Rejected} rejected")]
    private partial void LogSubscribed(int accepted, int rejected);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Ticker unsubscribe: {Count} slug(s)")]
    private partial void LogUnsubscribed(int count);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Subscribed to all tickers")]
    private partial void LogSubscribedAll();

    [LoggerMessage(Level = LogLevel.Debug, Message = "Unsubscribed from all tickers")]
    private partial void LogUnsubscribedAll();
}

internal sealed class SignalRTickerPublisher(IHubContext<MarketHub, IMarketClient> hub)
    : ITickerPublisher,
        ITickerSnapshotStore
{
    private const int MaxSnapshot = 200;

    // Latest ticker per normalized slug (RT-002). Empty on instances that do not run the sync worker.
    private readonly ConcurrentDictionary<string, TickerDto> _latest = new();

    public async Task PublishAsync(IReadOnlyList<TickerDto> tickers, CancellationToken cancellationToken)
    {
        foreach (var ticker in tickers)
        {
            _latest[Normalize(ticker.Slug)] = ticker;
        }

        // Full batch to "tickers:all" + a one-element array to each "ticker:{slug}" group, in parallel.
        var sends = new List<Task>(tickers.Count + 1)
        {
            hub.Clients.Group(MarketHubGroups.AllTickers).TickerUpdated(tickers),
        };
        foreach (var ticker in tickers)
        {
            sends.Add(hub.Clients.Group(MarketHubGroups.Ticker(Normalize(ticker.Slug))).TickerUpdated([ticker]));
        }

        await Task.WhenAll(sends);

        // Existing per-coin pushes (SubscribeCoin / CoinTickUpdated), unchanged.
        foreach (var group in tickers.GroupBy(t => MarketHub.CoinGroupName(t.Slug)))
        {
            // Group keys collapse duplicates; each subscriber gets one tick per coin per sync.
            await hub.Clients.Group(group.Key).CoinTickUpdated(group.First());
        }
    }

    public IReadOnlyList<TickerDto> GetSnapshot(IEnumerable<string> slugs) =>
        slugs
            .Take(MaxSnapshot)
            .Select(s => _latest.TryGetValue(s, out var ticker) ? ticker : null)
            .OfType<TickerDto>()
            .ToList();

    private static string Normalize(string slug) => slug.Trim().ToLowerInvariant();
}
