using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Trading.Application.Admin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Trading.Infrastructure.Endpoints;

internal sealed class GetAdminPairsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/admin/pairs",
                async (IQueryHandler<GetAdminPairsQuery, IReadOnlyList<AdminPairDto>> handler, CancellationToken ct) =>
                {
                    var result = await handler.Handle(new GetAdminPairsQuery(), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingAdminPairs")
            .WithTags(Tags.TradingAdmin)
            .RequireAuthorization(TradingAuthorizationPolicies.Admin)
            .Produces<IReadOnlyList<AdminPairDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class CreateTradingPairEndpoint : IEndpoint
{
    public sealed record CreatePairRequest(
        string Symbol,
        string BaseAsset,
        string QuoteAsset,
        string TickSize,
        string StepSize,
        string MinNotional,
        string? BandPercent
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/trading/admin/pairs",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] CreatePairRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CreatePairCommand, AdminPairDto> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(
                        new CreatePairCommand(
                            user.UserId,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString(),
                            request.Symbol,
                            request.BaseAsset,
                            request.QuoteAsset,
                            request.TickSize,
                            request.StepSize,
                            request.MinNotional,
                            request.BandPercent
                        ),
                        ct
                    );
                    return result.Match(dto => Results.CreatedAtRoute("GetTradingAdminPairs", null, dto));
                }
            )
            .WithName("CreateTradingPair")
            .WithTags(Tags.TradingAdmin)
            .RequireAuthorization(TradingAuthorizationPolicies.Admin)
            .Produces<AdminPairDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class UpdateTradingPairEndpoint : IEndpoint
{
    public sealed record UpdatePairRequest(
        string? TickSize,
        string? StepSize,
        string? MinNotional,
        string? BandPercent,
        string? Status
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/trading/admin/pairs/{symbol}",
                async (
                    string symbol,
                    [Microsoft.AspNetCore.Mvc.FromBody] UpdatePairRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<UpdatePairCommand, AdminPairDto> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(
                        new UpdatePairCommand(
                            user.UserId,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString(),
                            symbol,
                            request.TickSize,
                            request.StepSize,
                            request.MinNotional,
                            request.BandPercent,
                            request.Status
                        ),
                        ct
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdateTradingPair")
            .WithTags(Tags.TradingAdmin)
            .RequireAuthorization(TradingAuthorizationPolicies.Admin)
            .Produces<AdminPairDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class GetFeeScheduleEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/admin/fees",
                async (IQueryHandler<GetFeeScheduleQuery, IReadOnlyList<FeeTierDto>> handler, CancellationToken ct) =>
                {
                    var result = await handler.Handle(new GetFeeScheduleQuery(), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingFeeSchedule")
            .WithTags(Tags.TradingAdmin)
            .RequireAuthorization(TradingAuthorizationPolicies.Admin)
            .Produces<IReadOnlyList<FeeTierDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class UpdateFeeScheduleEndpoint : IEndpoint
{
    public sealed record UpdateFeeScheduleRequest(IReadOnlyList<Application.Admin.UpdateFeeTierItem> Tiers);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/trading/admin/fees",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] UpdateFeeScheduleRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<UpdateFeeScheduleCommand, IReadOnlyList<FeeTierDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(
                        new UpdateFeeScheduleCommand(
                            user.UserId,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString(),
                            request.Tiers
                        ),
                        ct
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdateTradingFeeSchedule")
            .WithTags(Tags.TradingAdmin)
            .RequireAuthorization(TradingAuthorizationPolicies.Admin)
            .Produces<IReadOnlyList<FeeTierDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}
