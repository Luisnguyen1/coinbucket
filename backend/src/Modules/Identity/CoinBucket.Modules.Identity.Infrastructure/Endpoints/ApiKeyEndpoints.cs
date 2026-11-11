using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth.ApiKeys;
using CoinBucket.Modules.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

internal sealed class CreateApiKeyEndpoint : IEndpoint
{
    public sealed record ApiKeyCreateRequest(
        string Label,
        IReadOnlyList<string> Scopes,
        IReadOnlyList<string>? IpWhitelist,
        bool? Requires2Fa
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/api-keys",
                async (
                    ApiKeyCreateRequest request,
                    HttpContext http,
                    ICommandHandler<CreateApiKeyCommand, ApiKeyCreatedDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new CreateApiKeyCommand(
                            userId.Value,
                            request.Label,
                            request.Scopes,
                            request.IpWhitelist ?? [],
                            request.Requires2Fa ?? false
                        ),
                        cancellationToken
                    );
                    // The plaintext secret appears in this response exactly once.
                    return result.Match(created => Results.Created($"/api/auth/api-keys/{created.Id}", created));
                }
            )
            .WithName("CreateApiKey")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<ApiKeyCreatedDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>
/// Lists the caller's API keys. Accepts either a bearer session or a valid ApiKey-signed request
/// (api_read scope), which doubles as the reference endpoint for HMAC-authenticated access.
/// </summary>
internal sealed class ListApiKeysEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/api-keys",
                async (
                    HttpContext http,
                    IQueryHandler<GetApiKeysQuery, IReadOnlyList<ApiKeyDto>> handler,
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
            .WithTags(Tags.Auth)
            .RequireAuthorization(ApiKeyPolicyNames.UserOrApiKey)
            .Produces<IReadOnlyList<ApiKeyDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class RevokeApiKeyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/auth/api-keys/{id:guid}",
                async (
                    Guid id,
                    HttpContext http,
                    ICommandHandler<RevokeApiKeyCommand> handler,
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
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

/// <summary>Authorization policy names registered by the Identity module for API-key access.</summary>
public static class ApiKeyPolicyNames
{
    /// <summary>Any valid API key, regardless of scopes.</summary>
    public const string ApiKey = ApiKeyAuthDefaults.Policy;

    /// <summary>Key with the read scope ("api_read").</summary>
    public const string ApiRead = ApiKeyScopes.Read;

    /// <summary>Key with the trade scope ("api_trade").</summary>
    public const string ApiTrade = ApiKeyScopes.Trade;

    /// <summary>Key with the withdraw scope ("api_withdraw").</summary>
    public const string ApiWithdraw = ApiKeyScopes.Withdraw;

    /// <summary>Either a user bearer session or any valid API key (used by the key management list).</summary>
    public const string UserOrApiKey = "UserOrApiKey";
}
