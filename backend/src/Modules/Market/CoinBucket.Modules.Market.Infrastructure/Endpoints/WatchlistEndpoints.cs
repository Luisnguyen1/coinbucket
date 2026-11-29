using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Market.Application.Coins;
using CoinBucket.Modules.Market.Application.Watchlists;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Market.Infrastructure.Endpoints;

internal sealed class GetWatchlistEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/watchlist",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetWatchlistQuery, IReadOnlyList<CoinSummaryDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetWatchlistQuery(user.UserId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetWatchlist")
            .WithTags(Tags.Watchlist)
            .RequireAuthorization()
            .Produces<IReadOnlyList<CoinSummaryDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class AddToWatchlistEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/market/watchlist/{slug}",
                async (
                    string slug,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<AddToWatchlistCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new AddToWatchlistCommand(user.UserId, slug), cancellationToken);
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("AddToWatchlist")
            .WithTags(Tags.Watchlist)
            .RequireAuthorization()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class RemoveFromWatchlistEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/market/watchlist/{slug}",
                async (
                    string slug,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RemoveFromWatchlistCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new RemoveFromWatchlistCommand(user.UserId, slug),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("RemoveFromWatchlist")
            .WithTags(Tags.Watchlist)
            .RequireAuthorization()
            .Produces(StatusCodes.Status204NoContent);
}
