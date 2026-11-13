using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using Contracts = CoinBucket.Modules.Trading.Contracts;

namespace CoinBucket.Modules.Trading.Application.Facades;

/// <summary>
/// <see cref="Contracts.ITradingMarketDataApi"/> implementation: the pair/candle query handlers for the
/// projected reads and the in-memory exchange market state for the engine's synchronous snapshots.
/// Field-for-field DTO translation only — no logic of its own.
/// </summary>
public sealed class TradingMarketDataApi(
    IQueryHandler<MarketData.GetPublicPairsQuery, IReadOnlyList<MarketData.PublicPairDto>> pairs,
    IQueryHandler<MarketData.GetCandlesQuery, IReadOnlyList<MarketData.CandleDto>> candles,
    Abstractions.IExchangeMarketData marketData
) : Contracts.ITradingMarketDataApi
{
    public async Task<Result<IReadOnlyList<Contracts.PublicPairDto>>> GetPairsAsync(
        CancellationToken cancellationToken = default
    )
    {
        var result = await pairs.Handle(new MarketData.GetPublicPairsQuery(), cancellationToken);
        return result.IsSuccess
            ? Result.Success((IReadOnlyList<Contracts.PublicPairDto>)[.. result.Value.Select(p => ToContract(p))])
            : Result.Failure<IReadOnlyList<Contracts.PublicPairDto>>(result.Error);
    }

    public async Task<Result<IReadOnlyList<Contracts.CandleDto>>> GetCandlesAsync(
        string pair,
        string interval,
        int limit,
        CancellationToken cancellationToken = default
    )
    {
        var result = await candles.Handle(new MarketData.GetCandlesQuery(pair, interval, limit), cancellationToken);
        return result.IsSuccess
            ? Result.Success((IReadOnlyList<Contracts.CandleDto>)[.. result.Value.Select(c => ToContract(c))])
            : Result.Failure<IReadOnlyList<Contracts.CandleDto>>(result.Error);
    }

    public Contracts.DepthSnapshot GetDepth(string pair, int levels)
    {
        var (bids, asks) = marketData.GetDepth(pair, levels);
        return new Contracts.DepthSnapshot(
            marketData.GetLastSequence(pair),
            [.. bids.Select(l => new Contracts.DepthLevel(l.Price, l.Quantity))],
            [.. asks.Select(l => new Contracts.DepthLevel(l.Price, l.Quantity))]
        );
    }

    public long GetLastSequence(string pair) => marketData.GetLastSequence(pair);

    public IReadOnlyList<Contracts.PublicTrade> GetRecentTrades(string pair, int limit) =>
        [
            .. marketData
                .GetRecentTrades(pair, limit)
                .Select(t => new Contracts.PublicTrade(t.Pair, t.TradeId, t.Price, t.Quantity, t.Side, t.Timestamp)),
        ];

    public Contracts.TickerStats? GetTicker(string pair) =>
        marketData.GetTicker(pair) is { } stats
            ? new Contracts.TickerStats(
                stats.Pair,
                stats.LastPrice,
                stats.ChangePercent,
                stats.HighPrice,
                stats.LowPrice,
                stats.VolumeBase,
                stats.VolumeQuote,
                stats.BestBid,
                stats.BestAsk
            )
            : null;

    private static Contracts.PublicPairDto ToContract(MarketData.PublicPairDto dto) =>
        new(dto.Symbol, dto.BaseAsset, dto.QuoteAsset, dto.Status, dto.TickSize, dto.StepSize, dto.MinNotional);

    private static Contracts.CandleDto ToContract(MarketData.CandleDto dto) =>
        new(dto.OpenTime, dto.Open, dto.High, dto.Low, dto.Close, dto.VolumeBase);
}
