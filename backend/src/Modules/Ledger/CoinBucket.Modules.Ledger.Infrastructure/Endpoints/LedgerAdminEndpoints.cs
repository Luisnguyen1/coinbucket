using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Ledger.Application.Admin;
using CoinBucket.Modules.Ledger.Application.Integrity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Ledger.Infrastructure.Endpoints;

/// <summary>Adjustment creation + queue listing (maker side of LED-004). Amount is a string per ADR-0005.</summary>
internal sealed class CreateAdjustmentEndpoint : IEndpoint
{
    public sealed record CreateAdjustmentRequest(
        Guid TargetUserId,
        string AssetCode,
        string Amount,
        string Reason,
        string TicketRef
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/ledger/admin/adjustments",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] CreateAdjustmentRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CreateAdjustmentCommand, AdjustmentDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new CreateAdjustmentCommand(
                            user.UserId,
                            request.TargetUserId,
                            request.AssetCode,
                            request.Amount,
                            request.Reason,
                            request.TicketRef,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(dto => Results.CreatedAtRoute("GetLedgerAdjustments", null, dto));
                }
            )
            .WithName("CreateLedgerAdjustment")
            .WithTags(Tags.LedgerAdmin)
            .RequireAuthorization(LedgerAuthorizationPolicies.Admin)
            .Produces<AdjustmentDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class GetAdjustmentsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/ledger/admin/adjustments",
                async (
                    string? status,
                    int? page,
                    int? pageSize,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetAdjustmentsQuery, PagedResult<AdjustmentDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetAdjustmentsQuery(status, page ?? 1, pageSize ?? 20),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetLedgerAdjustments")
            .WithTags(Tags.LedgerAdmin)
            .RequireAuthorization(LedgerAuthorizationPolicies.Admin)
            .Produces<PagedResult<AdjustmentDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class ApproveAdjustmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/ledger/admin/adjustments/{adjustmentId:guid}/approve",
                async (
                    Guid adjustmentId,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ApproveAdjustmentCommand, AdjustmentDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ApproveAdjustmentCommand(
                            adjustmentId,
                            user.UserId,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("ApproveLedgerAdjustment")
            .WithTags(Tags.LedgerAdmin)
            .RequireAuthorization(LedgerAuthorizationPolicies.Admin)
            .Produces<AdjustmentDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class RejectAdjustmentEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/ledger/admin/adjustments/{adjustmentId:guid}/reject",
                async (
                    Guid adjustmentId,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RejectAdjustmentCommand, AdjustmentDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new RejectAdjustmentCommand(
                            adjustmentId,
                            user.UserId,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("RejectLedgerAdjustment")
            .WithTags(Tags.LedgerAdmin)
            .RequireAuthorization(LedgerAuthorizationPolicies.Admin)
            .Produces<AdjustmentDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

/// <summary>Last integrity-check outcome (LED-005) for ops dashboards.</summary>
internal sealed class GetIntegrityEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/ledger/admin/integrity",
                async (
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetIntegrityQuery, IntegrityCheckDto?> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetIntegrityQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetLedgerIntegrity")
            .WithTags(Tags.LedgerAdmin)
            .RequireAuthorization(LedgerAuthorizationPolicies.Admin)
            .Produces<IntegrityCheckDto?>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}
