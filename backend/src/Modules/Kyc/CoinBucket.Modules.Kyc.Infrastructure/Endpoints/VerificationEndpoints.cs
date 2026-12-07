using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Verifications;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Kyc.Infrastructure.Endpoints;

/// <summary>KYC-002 endpoints: start verification and refresh SDK access token.</summary>
internal static class VerificationEndpoints
{
    public sealed record StartVerificationRequest(KycTier TargetTier);

    public sealed record StartVerificationResponse(
        Guid VerificationId,
        string Provider,
        string LevelName,
        string AccessToken,
        DateTimeOffset AccessTokenExpiresAt
    );

    public sealed record AccessTokenResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt);

    internal sealed class StartVerificationEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app) =>
            app.MapPost(
                    "api/kyc/verifications",
                    async (
                        [Microsoft.AspNetCore.Mvc.FromBody] StartVerificationRequest request,
                        IUserContext user,
                        HttpContext http,
                        [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<StartVerificationCommand, StartVerificationResult> handler,
                        CancellationToken cancellationToken
                    ) =>
                    {
                        var result = await handler.Handle(
                            new StartVerificationCommand(
                                user.UserId,
                                request.TargetTier,
                                http.Connection.RemoteIpAddress?.ToString(),
                                http.Request.Headers.UserAgent.ToString()
                            ),
                            cancellationToken
                        );
                        return result.Match(r =>
                            r.Created
                                ? Results.Created($"/api/kyc/verifications/{r.VerificationId}", new StartVerificationResponse(r.VerificationId, r.Provider, r.LevelName, r.AccessToken, r.AccessTokenExpiresAt))
                                : Results.Ok(new StartVerificationResponse(r.VerificationId, r.Provider, r.LevelName, r.AccessToken, r.AccessTokenExpiresAt))
                        );
                    }
                )
                .WithName("StartVerification")
                .WithTags(Tags.Kyc)
                .RequireAuthorization()
                .RequireRateLimiting(RateLimitPolicies.Sensitive)
                .Produces<StartVerificationResponse>(StatusCodes.Status201Created)
                .Produces<StartVerificationResponse>(StatusCodes.Status200OK)
                .ProducesValidationProblem()
                .ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status409Conflict)
                .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    internal sealed class RefreshAccessTokenEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app) =>
            app.MapPost(
                    "api/kyc/verifications/current/access-token",
                    async (
                        IUserContext user,
                        [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RefreshAccessTokenCommand, AccessTokenDto> handler,
                        CancellationToken cancellationToken
                    ) =>
                    {
                        var result = await handler.Handle(new RefreshAccessTokenCommand(user.UserId), cancellationToken);
                        return result.Match(dto => Results.Ok(new AccessTokenResponse(dto.AccessToken, dto.AccessTokenExpiresAt)));
                    }
                )
                .WithName("RefreshAccessToken")
                .WithTags(Tags.Kyc)
                .RequireAuthorization()
                .RequireRateLimiting(RateLimitPolicies.Sensitive)
                .Produces<AccessTokenResponse>()
                .ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }
}
