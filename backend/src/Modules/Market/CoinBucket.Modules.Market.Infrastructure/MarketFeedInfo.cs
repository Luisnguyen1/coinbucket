using CoinBucket.Modules.Market.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Market.Infrastructure;

internal sealed class MarketFeedInfo(IOptions<MarketDataOptions> options) : IMarketFeedInfo
{
    public int SyncIntervalSeconds => options.Value.SyncIntervalSeconds;

    // ToString() works whether Provider is an enum or a string.
    public string ProviderName => options.Value.Provider.ToString();
}