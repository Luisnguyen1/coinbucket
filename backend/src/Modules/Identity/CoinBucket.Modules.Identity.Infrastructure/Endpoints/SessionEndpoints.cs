using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;
using CoinBucket.Modules.Identity.Application.Auth.LoginHistory;
using CoinBucket.Modules.Identity.Application.Auth.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

internal sealed class SessionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/sessions",
                async (
                    HttpContext http,
                    IQueryHandler<GetSessionsQuery, IReadOnlyList<SessionDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new GetSessionsQuery(userId.Value, RefreshTokenCookie.Read(http)),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("ListSessions")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .Produces<IReadOnlyList<SessionDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class RevokeSessionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/auth/sessions/{id:guid}",
                async (
                    Guid id,
                    HttpContext http,
                    ICommandHandler<RevokeSessionCommand, RevokeSessionOutcome> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new RevokeSessionCommand(userId.Value, id, RefreshTokenCookie.Read(http)),
                        cancellationToken
                    );
                    return result.Match(outcome =>
                    {
                        // Revoking the current session also clears this client's refresh cookie.
                        if (outcome.WasCurrent)
                        {
                            RefreshTokenCookie.Delete(http);
                        }

                        return Results.NoContent();
                    });
                }
            )
            .WithName("RevokeSession")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

/// <summary>"Log out everywhere": revokes every session including the current one, then clears the cookie.</summary>
internal sealed class RevokeAllSessionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/auth/sessions",
                async (
                    HttpContext http,
                    ICommandHandler<RevokeAllSessionsCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(new RevokeAllSessionsCommand(userId.Value), cancellationToken);
                    RefreshTokenCookie.Delete(http);
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("RevokeAllSessions")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class LoginHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/login-history",
                async (
                    HttpContext http,
                    IQueryHandler<GetLoginHistoryQuery, PagedResult<LoginAttemptDto>> handler,
                    int page = 1,
                    int pageSize = 20,
                    CancellationToken cancellationToken = default
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new GetLoginHistoryQuery(userId.Value, page, pageSize),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetLoginHistory")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .Produces<PagedResult<LoginAttemptDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class SetAntiPhishingCodeEndpoint : IEndpoint
{
    public sealed record AntiPhishingCodeRequest(string Code, string Password);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/auth/anti-phishing",
                async (
                    AntiPhishingCodeRequest request,
                    HttpContext http,
                    ICommandHandler<SetAntiPhishingCodeCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new SetAntiPhishingCodeCommand(userId.Value, request.Password, request.Code),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("SetAntiPhishingCode")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}
