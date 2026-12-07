using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Kyc.Application.Expiry;
using CoinBucket.Modules.Kyc.Application.Reviews;
using CoinBucket.Modules.Kyc.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Kyc.Infrastructure.Endpoints;

/// <summary>
/// Manual-review API for compliance reviewers (KYC-004). Access is the staff <c>kyc-admin</c> role; a
/// user without it receives 403 on every route.
/// </summary>
internal sealed class GetReviewQueueEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/admin/kyc/reviews",
                async (
                    string? status,
                    bool? assignedToMe,
                    int? page,
                    int? pageSize,
                    IUserContext user,
                    [FromServices] IQueryHandler<GetReviewQueueQuery, PagedResult<ReviewQueueItemDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetReviewQueueQuery(status, assignedToMe ?? false, user.UserId, page ?? 1, pageSize ?? 25),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetAdminReviewQueue")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<PagedResult<ReviewQueueItemDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class GetReviewDetailEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/admin/kyc/reviews/{verificationId:guid}",
                async (
                    Guid verificationId,
                    [FromServices] IQueryHandler<GetReviewDetailQuery, ReviewDetailDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetReviewDetailQuery(verificationId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetAdminReviewDetail")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<ReviewDetailDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class ClaimReviewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/admin/kyc/reviews/{verificationId:guid}/claim",
                async (
                    Guid verificationId,
                    IUserContext user,
                    HttpContext http,
                    [FromServices] ICommandHandler<ClaimReviewCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ClaimReviewCommand(
                            verificationId,
                            user.UserId,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(() => Results.NoContent());
                }
            )
            .WithName("ClaimAdminReview")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class AddReviewNoteEndpoint : IEndpoint
{
    public sealed record AddReviewNoteRequest(string Note);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/admin/kyc/reviews/{verificationId:guid}/notes",
                async (
                    Guid verificationId,
                    [FromBody] AddReviewNoteRequest request,
                    IUserContext user,
                    HttpContext http,
                    [FromServices] ICommandHandler<AddReviewNoteCommand, ReviewNoteDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new AddReviewNoteCommand(
                            verificationId,
                            user.UserId,
                            request.Note,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(note =>
                        Results.Created($"/api/admin/kyc/reviews/{verificationId}/notes/{note.Id}", note)
                    );
                }
            )
            .WithName("AddAdminReviewNote")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<ReviewNoteDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class ApproveVerificationEndpoint : IEndpoint
{
    public sealed record ApproveVerificationRequest(string Reason, string? Note);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/admin/kyc/reviews/{verificationId:guid}/approve",
                async (
                    Guid verificationId,
                    [FromBody] ApproveVerificationRequest request,
                    IUserContext user,
                    HttpContext http,
                    [FromServices] ICommandHandler<ApproveVerificationCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ApproveVerificationCommand(
                            verificationId,
                            user.UserId,
                            request.Reason,
                            request.Note,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(() => Results.NoContent());
                }
            )
            .WithName("ApproveAdminVerification")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class RejectVerificationEndpoint : IEndpoint
{
    public sealed record RejectVerificationRequest(
        string Reason,
        bool AllowResubmission,
        string? Note
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/admin/kyc/reviews/{verificationId:guid}/reject",
                async (
                    Guid verificationId,
                    [FromBody] RejectVerificationRequest request,
                    IUserContext user,
                    HttpContext http,
                    [FromServices] ICommandHandler<RejectVerificationCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new RejectVerificationCommand(
                            verificationId,
                            user.UserId,
                            request.Reason,
                            request.AllowResubmission,
                            request.Note,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(() => Results.NoContent());
                }
            )
            .WithName("RejectAdminVerification")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class GetAdminUserKycEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/admin/kyc/users/{userId:guid}",
                async (
                    Guid userId,
                    [FromServices] IQueryHandler<GetUserKycSummaryQuery, UserKycSummaryDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetUserKycSummaryQuery(userId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetAdminUserKyc")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces<UserKycSummaryDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class RequestReverificationEndpoint : IEndpoint
{
    public sealed record RequestReverificationRequest(string Tier, string Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/admin/kyc/users/{userId:guid}/request-reverification",
                async (
                    Guid userId,
                    [FromBody] RequestReverificationRequest request,
                    IUserContext user,
                    HttpContext http,
                    [FromServices] ICommandHandler<RequestReverificationCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!Enum.TryParse<KycTier>(request.Tier, ignoreCase: true, out var tier))
                    {
                        return Results.ValidationProblem(new Dictionary<string, string[]>
                        {
                            ["tier"] = ["Unknown KYC tier."],
                        });
                    }

                    var result = await handler.Handle(
                        new RequestReverificationCommand(
                            userId,
                            tier,
                            request.Reason,
                            user.UserId,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(() => Results.NoContent());
                }
            )
            .WithName("RequestKycReverification")
            .WithTags(Tags.KycAdmin)
            .RequireAuthorization(KycAuthorizationPolicies.Admin)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}
