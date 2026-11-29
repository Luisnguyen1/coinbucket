using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Trading.Application.Assets;
using CoinBucket.Modules.Trading.Application.Fees;
using CoinBucket.Modules.Trading.Application.Trades;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Trading.Infrastructure.Endpoints;

/// <summary>The caller's fee tier and rates (TRD-008).</summary>
internal sealed class GetMyFeesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/fees",
                async (IUserContext user, IQueryHandler<GetMyFeesQuery, MyFeesDto> handler, CancellationToken ct) =>
                {
                    var result = await handler.Handle(new GetMyFeesQuery(user.UserId), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetMyFees")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<MyFeesDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>Assets page (TUI-004-BE): balances plus USD estimates via the Market module.</summary>
internal sealed class GetMyAssetsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/my/assets",
                async (IUserContext user, IQueryHandler<GetMyAssetsQuery, MyAssetsDto> handler, CancellationToken ct) =>
                {
                    var result = await handler.Handle(new GetMyAssetsQuery(user.UserId), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetMyTradingAssets")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<MyAssetsDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>The caller's trade history (TRD-005/006): role, fee and timestamps per fill.</summary>
internal sealed class GetMyTradesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/trades/history",
                async (
                    string? pair,
                    int? page,
                    int? pageSize,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetMyTradesQuery, PagedResult<MyTradeDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(
                        new GetMyTradesQuery(user.UserId, pair, page ?? 1, pageSize ?? 20),
                        ct
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetMyTrades")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<PagedResult<MyTradeDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}
