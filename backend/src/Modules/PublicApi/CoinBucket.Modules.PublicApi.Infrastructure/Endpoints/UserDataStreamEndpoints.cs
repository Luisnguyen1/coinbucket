using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.Modules.PublicApi.Application.ListenKeys;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.PublicApi.Infrastructure.Endpoints;

/// <summary>
/// Listen-key lifecycle (API-002), Binance-convention: POST creates a key bound to the API key's user
/// (24h sliding expiry, shown once), PUT keeps it alive, DELETE invalidates it. Each call costs weight 1.
/// The user-data re-broadcast over these keys is on the roadmap (docs/public-api.md) — today the
/// authenticated SignalR hub /hubs/exchange already carries the same user events for JWT sessions.
/// </summary>
internal sealed class V1UserDataStreamEndpoints(IListenKeyService listenKeys) : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(
                "api/v1/userDataStream",
                async (IUserContext user, CancellationToken ct) =>
                    (await listenKeys.IssueAsync(user.UserId, ct)).Match(key => Results.Ok(new ListenKeyDto(key)))
            )
            .WithName("V1CreateListenKey")
            .WithTags(Tags.UserDataStream)
            .RequireAuthorization(AuthorizationPolicies.ApiKeyRead)
            .Produces<ListenKeyDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapPut(
                "api/v1/userDataStream",
                async (string? listenKey, CancellationToken ct) =>
                    (await listenKeys.ExtendAsync(listenKey, ct)).Match(() => Results.Ok(new { }))
            )
            .WithName("V1KeepaliveListenKey")
            .WithTags(Tags.UserDataStream)
            .Produces<object>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete(
                "api/v1/userDataStream",
                async (string? listenKey, CancellationToken ct) =>
                    (await listenKeys.RevokeAsync(listenKey, ct)).Match(() => Results.Ok(new { }))
            )
            .WithName("V1CloseListenKey")
            .WithTags(Tags.UserDataStream)
            .Produces<object>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
