using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.PublicApi.Application;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Application.MarketData;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.PublicApi.Infrastructure.Endpoints;

/// <summary>
/// GET /api/v1/exchangeInfo (API-001): every tradable symbol with its filters. Status maps Trading's
/// "trading"/"halted" to Binance's TRADING/HALT; permissions is always ["SPOT"] (weight 10).
/// </summary>
internal sealed class V1ExchangeInfoEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/exchangeInfo",
                async (
                    IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(new GetPublicPairsQuery(), ct);
                    return result.Match(pairs =>
                        Results.Ok(
                            new ExchangeInfoDto([
                                .. pairs.Select(p => new ExchangeInfoSymbolDto(
                                    p.Symbol,
                                    p.Status == "trading" ? "TRADING" : "HALT",
                                    p.BaseAsset,
                                    p.QuoteAsset,
                                    p.TickSize,
                                    p.StepSize,
                                    p.MinNotional,
                                    ["SPOT"]
                                )),
                            ])
                        )
                    );
                }
            )
            .WithName("V1ExchangeInfo")
            .WithTags(Tags.MarketData)
            .Produces<ExchangeInfoDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}

/// <summary>GET /api/v1/depth?symbol=&amp;limit=5|10|20|50|100 (weight 10 up to 50 levels, 25 at 100).</summary>
internal sealed class V1DepthEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/depth",
                async (
                    string? symbol,
                    int? limit,
                    IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>> pairs,
                    IExchangeMarketData market,
                    CancellationToken ct
                ) =>
                {
                    var levels = limit ?? 100;
                    if (!V1Requests.DepthLimits.Contains(levels))
                    {
                        return V1Requests.ToProblem(PublicApiErrors.InvalidDepthLimit(levels));
                    }

                    var normalized = await V1Requests.NormalizeSymbolAsync(symbol, pairs, ct);
                    if (!normalized.IsSuccess)
                    {
                        return V1Requests.ToProblem(normalized.Error);
                    }

                    var (bids, asks) = market.GetDepth(normalized.Value, levels);
                    return Results.Ok(
                        new DepthV1Dto(
                            market.GetLastSequence(normalized.Value),
                            [.. bids.Select(Level)],
                            [.. asks.Select(Level)]
                        )
                    );
                }
            )
            .WithName("V1Depth")
            .WithTags(Tags.MarketData)
            .Produces<DepthV1Dto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

    private static string[] Level(DepthLevel level) =>
        [AmountText.Format(level.Price), AmountText.Format(level.Quantity)];
}

/// <summary>GET /api/v1/trades?symbol=&amp;limit= (default 100, max 500; weight 10). id is the engine trade id (GUID).</summary>
internal sealed class V1TradesEndpoint : IEndpoint
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 500;

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/trades",
                async (
                    string? symbol,
                    int? limit,
                    IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>> pairs,
                    IExchangeMarketData market,
                    CancellationToken ct
                ) =>
                {
                    var take = limit ?? DefaultLimit;
                    if (take is < 1 or > MaxLimit)
                    {
                        return V1Requests.ToProblem(
                            PublicApiErrors.InvalidParameter("limit", $"limit must be between 1 and {MaxLimit}.")
                        );
                    }

                    var normalized = await V1Requests.NormalizeSymbolAsync(symbol, pairs, ct);
                    if (!normalized.IsSuccess)
                    {
                        return V1Requests.ToProblem(normalized.Error);
                    }

                    return Results.Ok(
                        (IReadOnlyList<TradeV1Dto>)
                            [
                                .. market
                                    .GetRecentTrades(normalized.Value, take)
                                    .Select(t => new TradeV1Dto(
                                        t.TradeId.ToString(),
                                        AmountText.Format(t.Price),
                                        AmountText.Format(t.Quantity),
                                        V1Mapping.IsBuyerMaker(t.Side),
                                        t.Timestamp.ToUnixTimeMilliseconds()
                                    )),
                            ]
                    );
                }
            )
            .WithName("V1Trades")
            .WithTags(Tags.MarketData)
            .Produces<IReadOnlyList<TradeV1Dto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}

/// <summary>
/// GET /api/v1/ticker/24hr?symbol= — Binance shape for one symbol, or an array over all symbols when
/// omitted (weight 2 / 40). Amounts are strings; a pair without trades yet reports null prices and zero
/// volumes.
/// </summary>
internal sealed class V1Ticker24hEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/ticker/24hr",
                async (
                    string? symbol,
                    IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>> pairs,
                    IExchangeMarketData market,
                    CancellationToken ct
                ) =>
                {
                    var pairList = await pairs.Handle(new GetPublicPairsQuery(), ct);
                    if (!pairList.IsSuccess)
                    {
                        return V1Requests.ToProblem(pairList.Error);
                    }

                    if (string.IsNullOrWhiteSpace(symbol))
                    {
                        return Results.Ok(
                            (IReadOnlyList<Ticker24hV1Dto>)[.. pairList.Value.Select(p => Build(p, market))]
                        );
                    }

                    var normalized = symbol.Trim().ToUpperInvariant();
                    var pair = pairList.Value.FirstOrDefault(p => p.Symbol == normalized);
                    if (pair is null)
                    {
                        return V1Requests.ToProblem(PublicApiErrors.InvalidSymbol(normalized));
                    }

                    return Results.Ok(Build(pair, market));
                }
            )
            .WithName("V1Ticker24h")
            .WithTags(Tags.MarketData)
            .Produces<Ticker24hV1Dto>()
            .Produces<IReadOnlyList<Ticker24hV1Dto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

    private static Ticker24hV1Dto Build(PublicPairDto pair, IExchangeMarketData market)
    {
        var stats = market.GetTicker(pair.Symbol);
        return new Ticker24hV1Dto(
            pair.Symbol,
            stats?.LastPrice is { } last ? AmountText.Format(last) : null,
            stats?.ChangePercent is { } change ? AmountText.Format(change) : null,
            stats?.HighPrice is { } high ? AmountText.Format(high) : null,
            stats?.LowPrice is { } low ? AmountText.Format(low) : null,
            stats is null ? "0" : AmountText.Format(stats.VolumeBase),
            stats is null ? "0" : AmountText.Format(stats.VolumeQuote),
            stats?.BestBid is { } bid ? AmountText.Format(bid) : null,
            stats?.BestAsk is { } ask ? AmountText.Format(ask) : null
        );
    }
}

/// <summary>
/// GET /api/v1/klines?symbol=&amp;interval=1m|5m|15m|1h|4h|1d&amp;limit= (default 100, max 500; weight 2).
/// Binance array-of-arrays: [openTime, open, high, low, close, volume, closeTime] — prices and volume as
/// strings, timestamps as epoch milliseconds; buckets with no trades are simply absent (sparse), and
/// quote-volume columns of the full Binance shape are not emitted (not tracked yet — see docs).
/// </summary>
internal sealed class V1KlinesEndpoint : IEndpoint
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 500;

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/klines",
                async (
                    string? symbol,
                    string? interval,
                    int? limit,
                    IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>> pairs,
                    IQueryHandler<GetCandlesQuery, IReadOnlyList<CandleDto>> candles,
                    CancellationToken ct
                ) =>
                {
                    if (string.IsNullOrWhiteSpace(interval) || !V1Requests.IntervalMilliseconds.ContainsKey(interval))
                    {
                        return V1Requests.ToProblem(PublicApiErrors.InvalidInterval(interval ?? ""));
                    }

                    var take = limit is null ? DefaultLimit : Math.Clamp(limit.Value, 1, MaxLimit);
                    var normalized = await V1Requests.NormalizeSymbolAsync(symbol, pairs, ct);
                    if (!normalized.IsSuccess)
                    {
                        return V1Requests.ToProblem(normalized.Error);
                    }

                    var result = await candles.Handle(new GetCandlesQuery(normalized.Value, interval!, take), ct);
                    return result.Match(rows =>
                        Results.Ok(
                            (IReadOnlyList<object[]>)
                                [
                                    .. rows.Select(c =>
                                        new object[]
                                        {
                                            c.OpenTime,
                                            c.Open,
                                            c.High,
                                            c.Low,
                                            c.Close,
                                            c.VolumeBase,
                                            c.OpenTime + V1Requests.IntervalMilliseconds[interval!] - 1,
                                        }
                                    ),
                                ]
                        )
                    );
                }
            )
            .WithName("V1Klines")
            .WithTags(Tags.MarketData)
            .Produces<IReadOnlyList<object[]>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}
