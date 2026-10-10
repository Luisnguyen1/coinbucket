using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Market.Application.Coins;
using CoinBucket.Modules.Market.Application.Global;
using CoinBucket.Modules.Market.Domain.Coins;
using CoinBucket.Modules.Market.Infrastructure.RealTime;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Market.Infrastructure.Endpoints;

internal sealed class GetCoinsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/coins",
                async (
                    int? page,
                    int? pageSize,
                    string? sort,
                    string? search,
                    IQueryHandler<GetCoinsQuery, PagedResult<CoinSummaryDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetCoinsQuery(page ?? 1, pageSize ?? 50, sort, search),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetCoins")
            .WithTags(Tags.Market)
            .Produces<PagedResult<CoinSummaryDto>>()
            .ProducesValidationProblem();
}

internal sealed class GetCoinBySlugEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/coins/{slug}",
                async (
                    string slug,
                    IQueryHandler<GetCoinBySlugQuery, CoinDetailDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetCoinBySlugQuery(slug), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetCoinBySlug")
            .WithTags(Tags.Market)
            .Produces<CoinDetailDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class GetCandlesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/coins/{slug}/candles",
                async (
                    string slug,
                    string? interval,
                    int? limit,
                    IQueryHandler<GetCandlesQuery, IReadOnlyList<Candle>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetCandlesQuery(slug, interval ?? "1h", limit ?? 200),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetCandles")
            .WithTags(Tags.Market)
            .Produces<IReadOnlyList<Candle>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class GetGlobalStatsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/global",
                async (
                    IQueryHandler<GetGlobalStatsQuery, GlobalStatsDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetGlobalStatsQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetGlobalStats")
            .WithTags(Tags.Market)
            .Produces<GlobalStatsDto>();
}

internal sealed class MarketHubEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) => app.MapHub<MarketHub>(MarketHub.Path);
}

internal static class Tags
{
    public const string Market = "Market";
    public const string Watchlist = "Watchlist";
}
