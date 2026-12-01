using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

internal sealed class GetProfileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/profile",
                async (
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetUserProfileQuery, UserProfileDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(new GetUserProfileQuery(userId.Value), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetUserProfile")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .Produces<UserProfileDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class UpdateProfileEndpoint : IEndpoint
{
    public sealed record UpdateProfileRequest(
        string DisplayName,
        string PreferredCurrency,
        string Language,
        string Theme,
        string TimeZone
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/auth/profile",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] UpdateProfileRequest request,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<UpdateProfileCommand, UserProfileDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    // The caller's identity comes from the token, never from the body.
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var command = new UpdateProfileCommand(
                        userId.Value,
                        request.DisplayName,
                        request.PreferredCurrency,
                        request.Language,
                        request.Theme,
                        request.TimeZone
                    );
                    var result = await handler.Handle(command, cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdateUserProfile")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .Produces<UserProfileDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
