using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Audit.Application.Accounts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Audit.Infrastructure.Endpoints;

internal sealed class GetUserDataExportEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/account/data-export",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetUserDataExportQuery, UserDataExportDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetUserDataExportQuery(user.UserId), cancellationToken);
                    return result.Match(export => Results.Json(export, contentType: "application/json"));
                }
            )
            .WithName("GetUserDataExport")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .Produces<UserDataExportDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class CloseAccountEndpoint : IEndpoint
{
    public sealed record CloseAccountRequest(string Password, string Confirmation);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/close",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] CloseAccountRequest request,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CloseAccountCommand, Guid> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new CloseAccountCommand(user.UserId, request.Password, request.Confirmation),
                        cancellationToken
                    );
                    return result.Match(anonymizedId => Results.Ok(new ClosedAccountResponse(anonymizedId)));
                }
            )
            .WithName("CloseAccount")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<ClosedAccountResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

public sealed record ClosedAccountResponse(Guid AnonymousId);
