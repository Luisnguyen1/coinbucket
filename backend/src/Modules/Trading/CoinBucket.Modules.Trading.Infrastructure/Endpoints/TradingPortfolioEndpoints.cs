using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Trading.Application.Portfolio;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Trading.Infrastructure.Endpoints;

/// <summary>
/// Portfolio tracker reads (GRW-003, PINNED FE CONTRACT). GET /api/trading/portfolio →
/// { currentValueUsd, change24hPct?, snapshotsAvailable } (amounts as strings per ADR-0005);
/// GET /api/trading/portfolio/history?days=30 → [{ takenAt, totalUsd }] downsampled to one point per UTC day.
/// Snapshots are captured hourly by the background worker for users with trading activity.
/// </summary>
internal sealed class GetPortfolioEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/portfolio",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetPortfolioQuery, PortfolioDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetPortfolioQuery(user.UserId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetPortfolio")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<PortfolioDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class GetPortfolioHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/portfolio/history",
                async (
                    int? days,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetPortfolioHistoryQuery, IReadOnlyList<PortfolioHistoryPointDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetPortfolioHistoryQuery(user.UserId, days ?? 30),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetPortfolioHistory")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<IReadOnlyList<PortfolioHistoryPointDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesValidationProblem();
}
