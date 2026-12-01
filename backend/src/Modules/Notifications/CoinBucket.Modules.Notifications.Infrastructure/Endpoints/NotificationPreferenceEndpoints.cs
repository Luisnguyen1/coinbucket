using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Application.Preferences;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Notifications.Infrastructure.Endpoints;

internal sealed class GetNotificationPreferencesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/notifications/preferences",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetNotificationPreferencesQuery, NotificationPreferencesDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var query = new GetNotificationPreferencesQuery(user.UserId);
                    var result = await handler.Handle(query, cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetNotificationPreferences")
            .WithTags(Tags.Preferences)
            .RequireAuthorization()
            .Produces<NotificationPreferencesDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class UpdateNotificationPreferencesEndpoint : IEndpoint
{
    public sealed record UpdateNotificationPreferencesRequest(IReadOnlyList<NotificationPreferenceItem> Items);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/notifications/preferences",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] UpdateNotificationPreferencesRequest request,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<UpdateNotificationPreferencesCommand, NotificationPreferencesDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    // The caller's identity comes from the token, never from the body.
                    var command = new UpdateNotificationPreferencesCommand(user.UserId, request.Items);
                    var result = await handler.Handle(command, cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdateNotificationPreferences")
            .WithTags(Tags.Preferences)
            .RequireAuthorization()
            .Produces<NotificationPreferencesDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}
