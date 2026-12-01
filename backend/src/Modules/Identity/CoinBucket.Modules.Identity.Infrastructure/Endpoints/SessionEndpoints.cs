using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;
using CoinBucket.Modules.Identity.Application.Auth.LoginHistory;
using CoinBucket.Modules.Identity.Application.Auth.NotMe;
using CoinBucket.Modules.Identity.Application.Auth.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

internal sealed class SessionsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/account/sessions",
                async (
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetSessionsQuery, IReadOnlyList<SessionDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new GetSessionsQuery(userId.Value, http.User.GetSessionId()),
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
                "api/account/sessions/{sessionId:guid}",
                async (
                    Guid sessionId,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RevokeSessionCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new RevokeSessionCommand(userId.Value, sessionId),
                        cancellationToken
                    );
                    return result.Match(() =>
                    {
                        // Revoking the current session also clears this client's refresh cookie.
                        if (http.User.GetSessionId() == sessionId)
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

/// <summary>
/// "Log out everywhere": revokes every session, optionally keeping the caller's current session.
/// When the current session is revoked, the refresh cookie is cleared as well.
/// </summary>
internal sealed class RevokeAllSessionsEndpoint : IEndpoint
{
    public sealed record RevokeAllSessionsRequest(bool IncludeCurrent);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/sessions/revoke-all",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] RevokeAllSessionsRequest request,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RevokeAllSessionsCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new RevokeAllSessionsCommand(userId.Value, http.User.GetSessionId(), request.IncludeCurrent),
                        cancellationToken
                    );
                    return result.Match(() =>
                    {
                        if (request.IncludeCurrent)
                        {
                            RefreshTokenCookie.Delete(http);
                        }

                        return Results.NoContent();
                    });
                }
            )
            .WithName("RevokeAllSessions")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class LoginHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/account/login-history",
                async (
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetLoginHistoryQuery, PagedResult<LoginAttemptDto>> handler,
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
                    [Microsoft.AspNetCore.Mvc.FromBody] AntiPhishingCodeRequest request,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<SetAntiPhishingCodeCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new SetAntiPhishingCodeCommand(userId.Value, request.Code, request.Password, null),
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
