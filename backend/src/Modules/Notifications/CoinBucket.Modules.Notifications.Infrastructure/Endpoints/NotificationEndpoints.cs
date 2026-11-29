using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Application.Notifications;
using CoinBucket.Modules.Notifications.Infrastructure.RealTime;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Notifications.Infrastructure.Endpoints;

internal sealed class GetNotificationsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/notifications",
                async (
                    int? page,
                    int? pageSize,
                    bool? unreadOnly,
                    bool? unreadFirst,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetNotificationsQuery, PagedResult<NotificationDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    // Nulls mean "use the default"; explicit invalid values (page=0) are the validator's to reject.
                    var query = new GetNotificationsQuery(
                        user.UserId,
                        page ?? 1,
                        pageSize ?? 20,
                        unreadOnly ?? false,
                        unreadFirst ?? true
                    );
                    var result = await handler.Handle(query, cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetNotifications")
            .WithTags(Tags.Notifications)
            .RequireAuthorization()
            .Produces<PagedResult<NotificationDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesValidationProblem();
}

internal sealed class MarkNotificationReadEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/notifications/{id:guid}/read",
                async (
                    Guid id,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<MarkNotificationReadCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = new MarkNotificationReadCommand(user.UserId, id);
                    var result = await handler.Handle(command, cancellationToken);
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("MarkNotificationRead")
            .WithTags(Tags.Notifications)
            .RequireAuthorization()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class MarkAllNotificationsReadEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/notifications/read-all",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<MarkAllNotificationsReadCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = new MarkAllNotificationsReadCommand(user.UserId);
                    var result = await handler.Handle(command, cancellationToken);
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("MarkAllNotificationsRead")
            .WithTags(Tags.Notifications)
            .RequireAuthorization()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class GetUnreadCountEndpoint : IEndpoint
{
    public sealed record UnreadCountResponse(int Count);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/notifications/unread-count",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetUnreadCountQuery, int> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var query = new GetUnreadCountQuery(user.UserId);
                    var result = await handler.Handle(query, cancellationToken);
                    return result.Match(count => Results.Ok(new UnreadCountResponse(count)));
                }
            )
            .WithName("GetUnreadNotificationsCount")
            .WithTags(Tags.Notifications)
            .RequireAuthorization()
            .Produces<UnreadCountResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>Maps the authenticated per-user notification hub at <c>/hubs/notifications</c> (NTF-002).</summary>
internal sealed class NotificationsHubEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapHub<NotificationsHub>(NotificationsHub.Path).RequireAuthorization();
}

internal static class Tags
{
    public const string Notifications = "Notifications";
    public const string Preferences = "Notification Preferences";
}
