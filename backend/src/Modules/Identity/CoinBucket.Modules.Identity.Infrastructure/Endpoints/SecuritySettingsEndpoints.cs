using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;
using CoinBucket.Modules.Identity.Infrastructure;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

internal sealed class SecuritySettingsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/account/security",
                async (
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetSecuritySummaryQuery, SecuritySummaryDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(new GetSecuritySummaryQuery(userId.Value), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetSecuritySummary")
            .WithTags(Tags.Auth)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .Produces<SecuritySummaryDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class SetAntiPhishingCodeSettingsEndpoint : IEndpoint
{
    public sealed record Request(string Code, string Password, string? TwoFactorCode);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPut(
                "api/account/security/anti-phishing-code",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] Request request,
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
                        new SetAntiPhishingCodeCommand(userId.Value, request.Code, request.Password, request.TwoFactorCode),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("SetAntiPhishingCodeV2")
            .WithTags(Tags.Auth)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class RemoveAntiPhishingCodeSettingsEndpoint : IEndpoint
{
    public sealed record Request(string Password, string? TwoFactorCode);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/account/security/anti-phishing-code",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] Request request,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RemoveAntiPhishingCodeCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new RemoveAntiPhishingCodeCommand(userId.Value, request.Password, request.TwoFactorCode),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("RemoveAntiPhishingCode")
            .WithTags(Tags.Auth)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}
