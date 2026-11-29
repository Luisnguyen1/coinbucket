using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Kyc.Application.Limits;
using CoinBucket.Modules.Kyc.Application.Reviews;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Kyc.Infrastructure.Endpoints;

internal sealed class GetKycLimitsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/kyc/admin/limits",
                async (
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetKycLimitsQuery, IReadOnlyList<KycLimitDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetKycLimitsQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetKycLimits")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<IReadOnlyList<KycLimitDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class UpdateKycLimitsEndpoint : IEndpoint
{
    public sealed record UpdateKycLimitsRequest(IReadOnlyList<KycLimitItem> Items);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/kyc/admin/limits",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] UpdateKycLimitsRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<UpdateKycLimitsCommand, IReadOnlyList<KycLimitDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new UpdateKycLimitsCommand(
                            user.UserId,
                            request.Items,
                            http.Connection.RemoteIpAddress?.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdateKycLimits")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<IReadOnlyList<KycLimitDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class GetKycReviewQueueEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/kyc/admin/reviews",
                async (
                    string? status,
                    int? page,
                    int? pageSize,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetKycReviewQueueQuery, PagedResult<KycReviewDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetKycReviewQueueQuery(status, page ?? 1, pageSize ?? 20),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetKycReviewQueue")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<PagedResult<KycReviewDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class DecideKycReviewEndpoint : IEndpoint
{
    public sealed record KycReviewDecisionRequest(string Decision, string? Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/kyc/admin/reviews/{reviewId:guid}/decision",
                async (
                    Guid reviewId,
                    [Microsoft.AspNetCore.Mvc.FromBody] KycReviewDecisionRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<DecideKycReviewCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new DecideKycReviewCommand(
                            reviewId,
                            user.UserId,
                            request.Decision,
                            request.Reason,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(() => Results.NoContent());
                }
            )
            .WithName("DecideKycReview")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}
