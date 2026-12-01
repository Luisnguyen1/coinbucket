using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.ApiKeys;
using CoinBucket.Modules.Identity.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

internal sealed class ApiKeyEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/account/api-keys")
            .WithTags(Tags.Account)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .RequireRateLimiting(RateLimitPolicies.Auth);

        group.MapGet(
                string.Empty,
                async (
                    HttpContext http,
                    [FromServices] IQueryHandler<GetApiKeysQuery, IReadOnlyList<ApiKeyDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(new GetApiKeysQuery(userId.Value), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("ListApiKeys")
            .Produces<IReadOnlyList<ApiKeyDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost(
                string.Empty,
                async (
                    [FromBody] CreateApiKeyRequest request,
                    HttpContext http,
                    [FromServices] ICommandHandler<CreateApiKeyCommand, ApiKeyCreatedDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new CreateApiKeyCommand(userId.Value, request.Label, request.Scopes, request.IpWhitelist, request.TwoFactorCode),
                        cancellationToken
                    );
                    return result.Match(created => Results.Created($"/api/account/api-keys/{created.Id}", created));
                }
            )
            .WithName("CreateApiKey")
            .Produces<ApiKeyCreatedDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPatch(
                "{id:guid}",
                async (
                    Guid id,
                    [FromBody] UpdateApiKeyRequest request,
                    HttpContext http,
                    [FromServices] ICommandHandler<UpdateApiKeyCommand, ApiKeyDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new UpdateApiKeyCommand(userId.Value, id, request.Label, request.Scopes, request.IpWhitelist, request.TwoFactorCode),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("UpdateApiKey")
            .Produces<ApiKeyDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete(
                "{id:guid}",
                async (
                    Guid id,
                    HttpContext http,
                    [FromServices] ICommandHandler<RevokeApiKeyCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(new RevokeApiKeyCommand(userId.Value, id), cancellationToken);
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("RevokeApiKey")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(
                "api/v1/account/api-key",
                async (
                    HttpContext http,
                    [FromServices] IQueryHandler<GetApiKeysQuery, IReadOnlyList<ApiKeyDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    var keyId = http.User.FindFirst(CoinBucket.BuildingBlocks.Infrastructure.Authentication.ApiKeyDefaults.ApiKeyIdClaimType)?.Value;
                    if (userId is null || keyId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(new GetApiKeysQuery(userId.Value), cancellationToken);
                    return result.Match(keys =>
                    {
                        var key = keys.FirstOrDefault(k => k.ApiKey == keyId);
                        if (key is null)
                        {
                            return Results.Unauthorized();
                        }

                        return Results.Ok(new { apiKey = key.ApiKey, scopes = key.Scopes, ipWhitelistEnabled = key.IpWhitelist.Length > 0 });
                    });
                }
            )
            .WithTags(Tags.Account)
            .RequireAuthorization(CoinBucket.BuildingBlocks.Infrastructure.Authentication.AuthorizationPolicies.ApiKeyRead)
            .WithName("GetMyApiKey")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }

    public sealed record CreateApiKeyRequest(
        string Label,
        IReadOnlyList<string> Scopes,
        IReadOnlyList<string>? IpWhitelist,
        string TwoFactorCode
    );

    public sealed record UpdateApiKeyRequest(
        string? Label,
        IReadOnlyList<string>? Scopes,
        IReadOnlyList<string>? IpWhitelist,
        string TwoFactorCode
    );
}
