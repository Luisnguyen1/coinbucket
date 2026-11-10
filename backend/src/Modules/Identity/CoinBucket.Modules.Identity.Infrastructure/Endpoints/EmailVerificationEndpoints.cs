using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth.VerifyEmail;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

public sealed record VerifyEmailRequest(Guid UserId, string Token);

internal sealed class VerifyEmailEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/verify-email",
                async (
                    VerifyEmailRequest request,
                    ICommandHandler<VerifyEmailCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new VerifyEmailCommand(request.UserId, request.Token),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("VerifyEmail")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}

internal sealed class ResendVerificationEmailEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/verify-email/resend",
                async (
                    IUserContext userContext,
                    ICommandHandler<ResendVerificationEmailCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ResendVerificationEmailCommand(userContext.UserId),
                        cancellationToken
                    );
                    return result.Match(() => Results.Accepted());
                }
            )
            .WithName("ResendVerificationEmail")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}
