using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Account;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

public sealed record UpdateProfileRequest(string DisplayName);

public sealed record UpdatePreferencesRequest(string Currency, string Theme, string TimeZone);

internal sealed class GetProfileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/account/profile",
                async (
                    IUserContext user,
                    IQueryHandler<GetProfileQuery, ProfileDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetProfileQuery(user.UserId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetProfile")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .Produces<ProfileDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class UpdateProfileEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/account/profile",
                async (
                    UpdateProfileRequest request,
                    IUserContext user,
                    ICommandHandler<UpdateProfileCommand, ProfileDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new UpdateProfileCommand(user.UserId, request.DisplayName),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdateProfile")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .Produces<ProfileDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class UpdatePreferencesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/account/preferences",
                async (
                    UpdatePreferencesRequest request,
                    IUserContext user,
                    ICommandHandler<UpdatePreferencesCommand, UserPreferencesDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new UpdatePreferencesCommand(user.UserId, request.Currency, request.Theme, request.TimeZone),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdatePreferences")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .Produces<UserPreferencesDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
