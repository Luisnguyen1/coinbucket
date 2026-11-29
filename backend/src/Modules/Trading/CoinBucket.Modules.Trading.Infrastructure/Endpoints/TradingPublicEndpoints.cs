using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.MarketData;
using CoinBucket.Modules.Trading.Application.Orders;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Infrastructure.RealTime;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Trading.Infrastructure.Endpoints;

internal static class Tags
{
    public const string Trading = "Trading";

    public const string TradingMarketData = "Trading Market Data";

    public const string TradingAdmin = "Trading Admin";
}

/// <summary>Maps <see cref="Error"/> to RFC 7807, enriching placement's insufficient-funds detail (TRD-002).</summary>
internal static class TradingProblem
{
    public static IResult ToProblem(Error error) =>
        error is InsufficientFundsError insufficient
            ? Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: insufficient.Description,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = insufficient.Code,
                    ["asset"] = insufficient.Asset,
                    ["required"] = AmountText.Format(insufficient.Required),
                    ["available"] = AmountText.Format(insufficient.Available),
                }
            )
            : error.ToProblem();
}

/// <summary>Public market data of our own exchange (MDX): pairs, depth, trades feed, ticker, candles.</summary>
internal sealed class GetTradingPairsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/pairs",
                async (
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(new GetPublicPairsQuery(), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingPairs")
            .WithTags(Tags.TradingMarketData)
            .Produces<IReadOnlyList<PublicPairDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}

internal sealed class GetTradingDepthEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/pairs/{symbol}/depth",
                async (
                    string symbol,
                    int? level,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetDepthQuery, DepthDto> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(new GetDepthQuery(symbol, level ?? 20), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingDepth")
            .WithTags(Tags.TradingMarketData)
            .Produces<DepthDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}

internal sealed class GetTradingPublicTradesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/pairs/{symbol}/trades",
                async (
                    string symbol,
                    int? limit,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetPublicTradesQuery, IReadOnlyList<PublicTradeItemDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(new GetPublicTradesQuery(symbol, limit ?? 100), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingPublicTrades")
            .WithTags(Tags.TradingMarketData)
            .Produces<IReadOnlyList<PublicTradeItemDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}

internal sealed class GetTradingTickerEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/pairs/{symbol}/ticker",
                async (string symbol, IQueryHandler<GetTickerQuery, TickerDto?> handler, CancellationToken ct) =>
                {
                    var result = await handler.Handle(new GetTickerQuery(symbol), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingTicker")
            .WithTags(Tags.TradingMarketData)
            .Produces<TickerDto?>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}

internal sealed class GetTradingCandlesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/pairs/{symbol}/candles",
                async (
                    string symbol,
                    string interval,
                    int? limit,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetCandlesQuery, IReadOnlyList<CandleDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(new GetCandlesQuery(symbol, interval, limit ?? 300), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingCandles")
            .WithTags(Tags.TradingMarketData)
            .Produces<IReadOnlyList<CandleDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}

/// <summary>The public exchange hub (MDX-001/002/003): anonymous market data groups; user events reach only
/// JWT-authenticated connections via Clients.User.</summary>
internal sealed class ExchangeHubEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app.MapHub<ExchangeHub>(ExchangeHub.Path);
}
