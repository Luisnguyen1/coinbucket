using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;

namespace CoinBucket.Modules.Trading.Application.MarketData;

/// <summary>Aggregated depth (MDX-001): bids descend, asks ascend; entries are [price, qty] strings.</summary>
public sealed record DepthDto(
    string Pair,
    long LastSequence,
    IReadOnlyList<string[]> Bids,
    IReadOnlyList<string[]> Asks
);

public sealed record GetDepthQuery(string Pair, int Levels) : IQuery<DepthDto>;

internal sealed class GetDepthHandler(IExchangeMarketData marketData) : IQueryHandler<GetDepthQuery, DepthDto>
{
    private static readonly int[] AllowedLevels = [5, 20, 100];

    public Task<Result<DepthDto>> Handle(GetDepthQuery query, CancellationToken cancellationToken)
    {
        var pair = query.Pair.Trim().ToUpperInvariant();
        var levels = AllowedLevels.Contains(query.Levels) ? query.Levels : 20;
        var (bids, asks) = marketData.GetDepth(pair, levels);
        return Task.FromResult(
            Result.Success(
                new DepthDto(
                    pair,
                    marketData.GetLastSequence(pair),
                    [.. bids.Select(FormatLevel)],
                    [.. asks.Select(FormatLevel)]
                )
            )
        );
    }

    private static string[] FormatLevel(DepthLevel level) =>
        [AmountText.Format(level.Price), AmountText.Format(level.Quantity)];
}

/// <summary>One trade of the public feed (MDX-002); side is the aggressor side.</summary>
public sealed record PublicTradeItemDto(
    string Id,
    string Price,
    string Quantity,
    string Side,
    DateTimeOffset Timestamp
);

public sealed record GetPublicTradesQuery(string Pair, int Limit) : IQuery<IReadOnlyList<PublicTradeItemDto>>;

internal sealed class GetPublicTradesHandler(IExchangeMarketData marketData)
    : IQueryHandler<GetPublicTradesQuery, IReadOnlyList<PublicTradeItemDto>>
{
    public Task<Result<IReadOnlyList<PublicTradeItemDto>>> Handle(
        GetPublicTradesQuery query,
        CancellationToken cancellationToken
    )
    {
        var pair = query.Pair.Trim().ToUpperInvariant();
        var limit = Math.Clamp(query.Limit, 1, 500);
        var trades = marketData.GetRecentTrades(pair, limit);
        return Task.FromResult(
            Result.Success(
                (IReadOnlyList<PublicTradeItemDto>)
                    [
                        .. trades.Select(t => new PublicTradeItemDto(
                            t.TradeId.ToString(),
                            AmountText.Format(t.Price),
                            AmountText.Format(t.Quantity),
                            t.Side,
                            t.Timestamp
                        )),
                    ]
            )
        );
    }
}

/// <summary>24h rolling stats (MDX-003); null before the pair's first trade.</summary>
public sealed record TickerDto(
    string Pair,
    string? LastPrice,
    string? ChangePercent,
    string? HighPrice,
    string? LowPrice,
    string VolumeBase,
    string VolumeQuote,
    string? BestBid,
    string? BestAsk
);

public sealed record GetTickerQuery(string Pair) : IQuery<TickerDto?>;

internal sealed class GetTickerHandler(IExchangeMarketData marketData) : IQueryHandler<GetTickerQuery, TickerDto?>
{
    public Task<Result<TickerDto?>> Handle(GetTickerQuery query, CancellationToken cancellationToken)
    {
        var stats = marketData.GetTicker(query.Pair.Trim().ToUpperInvariant());
        if (stats is null)
        {
            return Task.FromResult(Result.Success<TickerDto?>(null));
        }

        return Task.FromResult(
            Result.Success<TickerDto?>(
                new TickerDto(
                    stats.Pair,
                    stats.LastPrice is { } last ? AmountText.Format(last) : null,
                    stats.ChangePercent is { } change ? AmountText.Format(change) : null,
                    stats.HighPrice is { } high ? AmountText.Format(high) : null,
                    stats.LowPrice is { } low ? AmountText.Format(low) : null,
                    AmountText.Format(stats.VolumeBase),
                    AmountText.Format(stats.VolumeQuote),
                    stats.BestBid is { } bid ? AmountText.Format(bid) : null,
                    stats.BestAsk is { } ask ? AmountText.Format(ask) : null
                )
            )
        );
    }
}
