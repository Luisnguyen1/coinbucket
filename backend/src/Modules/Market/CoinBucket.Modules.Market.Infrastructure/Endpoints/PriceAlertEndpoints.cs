using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Market.Application.Alerts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Market.Infrastructure.Endpoints;

/// <summary>
/// Price alerts (GRW-001, PINNED FE CONTRACT). POST /api/market/alerts {slug, kind, value?|percent?} with
/// kind above|below|percentUp|percentDown; GET /api/market/alerts?status=active|triggered|canceled;
/// DELETE /api/market/alerts/{id} cancels. Alerts are evaluated on every market data sync batch and
/// delivered as in-app notifications of type "price.alert".
/// </summary>
internal sealed class GetPriceAlertsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/alerts",
                async (
                    string? status,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetPriceAlertsQuery, IReadOnlyList<PriceAlertDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetPriceAlertsQuery(user.UserId, status), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetPriceAlerts")
            .WithTags(Tags.Alerts)
            .RequireAuthorization()
            .Produces<IReadOnlyList<PriceAlertDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class CreatePriceAlertEndpoint : IEndpoint
{
    public sealed record CreatePriceAlertRequest(string Slug, string Kind, decimal? Value, decimal? Percent);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/market/alerts",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] CreatePriceAlertRequest request,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CreatePriceAlertCommand, PriceAlertDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new CreatePriceAlertCommand(
                            user.UserId,
                            request.Slug,
                            request.Kind,
                            request.Value,
                            request.Percent
                        ),
                        cancellationToken
                    );
                    return result.Match(dto => Results.Created($"/api/market/alerts/{dto.Id}", dto));
                }
            )
            .WithName("CreatePriceAlert")
            .WithTags(Tags.Alerts)
            .RequireAuthorization()
            .Produces<PriceAlertDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class DeletePriceAlertEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/market/alerts/{id:guid}",
                async (
                    Guid id,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<DeletePriceAlertCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new DeletePriceAlertCommand(user.UserId, id), cancellationToken);
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("DeletePriceAlert")
            .WithTags(Tags.Alerts)
            .RequireAuthorization()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
