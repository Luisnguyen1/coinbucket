using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Admin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

/// <summary>Admin user-search console (ADM-002). Every endpoint requires the "users-admin" role.</summary>
internal sealed class GetAdminUsersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/admin/users",
                async (
                    string? search,
                    int? page,
                    int? pageSize,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetAdminUsersQuery, PagedResult<AdminUserSummaryDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetAdminUsersQuery(search, page ?? 1, pageSize ?? 20),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("SearchAdminUsers")
            .WithTags(Tags.AuthAdmin)
            .RequireAuthorization(IdentityAuthorizationPolicies.UsersAdmin)
            .Produces<PagedResult<AdminUserSummaryDto>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class GetAdminUserEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/admin/users/{id:guid}",
                async (
                    Guid id,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetAdminUserDetailQuery, AdminUserDetailDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetAdminUserDetailQuery(id), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetAdminUser")
            .WithTags(Tags.AuthAdmin)
            .RequireAuthorization(IdentityAuthorizationPolicies.UsersAdmin)
            .Produces<AdminUserDetailDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class FreezeUserEndpoint : IEndpoint
{
    public sealed record FreezeUserRequest(string Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/admin/users/{id:guid}/freeze",
                async (
                    Guid id,
                    [Microsoft.AspNetCore.Mvc.FromBody] FreezeUserRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<FreezeUserCommand, AdminUserSummaryDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new FreezeUserCommand(
                            user.UserId,
                            id,
                            request.Reason,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("FreezeUser")
            .WithTags(Tags.AuthAdmin)
            .RequireAuthorization(IdentityAuthorizationPolicies.UsersAdmin)
            .Produces<AdminUserSummaryDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class UnfreezeUserEndpoint : IEndpoint
{
    public sealed record UnfreezeUserRequest(string Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/admin/users/{id:guid}/unfreeze",
                async (
                    Guid id,
                    [Microsoft.AspNetCore.Mvc.FromBody] UnfreezeUserRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<UnfreezeUserCommand, AdminUserSummaryDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new UnfreezeUserCommand(
                            user.UserId,
                            id,
                            request.Reason,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UnfreezeUser")
            .WithTags(Tags.AuthAdmin)
            .RequireAuthorization(IdentityAuthorizationPolicies.UsersAdmin)
            .Produces<AdminUserSummaryDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class ForceLogoutUserEndpoint : IEndpoint
{
    public sealed record ForceLogoutUserRequest(string? Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/admin/users/{id:guid}/force-logout",
                async (
                    Guid id,
                    [Microsoft.AspNetCore.Mvc.FromBody] ForceLogoutUserRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ForceLogoutUserCommand, AdminUserSummaryDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ForceLogoutUserCommand(
                            user.UserId,
                            id,
                            request.Reason,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("ForceLogoutUser")
            .WithTags(Tags.AuthAdmin)
            .RequireAuthorization(IdentityAuthorizationPolicies.UsersAdmin)
            .Produces<AdminUserSummaryDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
