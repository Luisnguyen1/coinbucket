using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Kyc.Application.Limits;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Kyc.Infrastructure.Endpoints;

internal sealed class GetTierLimitsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/admin/kyc/limits",
                async (
                    [Microsoft.AspNetCore.Mvc.FromServices]
                        IQueryHandler<GetTierLimitsQuery, IReadOnlyList<TierLimitDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetTierLimitsQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTierLimits")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<IReadOnlyList<TierLimitDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class UpdateTierLimitsEndpoint : IEndpoint
{
    public sealed record UpdateTierLimitsRequest(IReadOnlyList<TierLimitItem> Limits, string Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/admin/kyc/limits",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] UpdateTierLimitsRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices]
                        ICommandHandler<UpdateTierLimitsCommand, IReadOnlyList<TierLimitDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new UpdateTierLimitsCommand(
                            user.UserId,
                            request.Limits,
                            request.Reason,
                            http.Connection.RemoteIpAddress?.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdateTierLimits")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<IReadOnlyList<TierLimitDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}
