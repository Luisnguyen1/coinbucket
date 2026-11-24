using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Account.TwoFactor;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Auth.Login2Fa;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

public sealed record TwoFactorStatusResponse(bool Enabled, int RecoveryCodesLeft);

public sealed record TwoFactorSetupRequest(string Password);

public sealed record TwoFactorSetupResponse(string SharedKey, string AuthenticatorUri);

public sealed record TwoFactorEnableRequest(string Code);

public sealed record TwoFactorEnabledResponse(IReadOnlyList<string> RecoveryCodes);

public sealed record TwoFactorDisableRequest(string Password, string Code);

public sealed record RegenerateRecoveryCodesRequest(string Password, string Code);

internal sealed class GetTwoFactorStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/account/2fa",
                async (
                    IUserContext userContext,
                    UserManager<User> userManager,
                    IQueryHandler<GetTwoFactorStatusQuery, TwoFactorStatusDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(statusCode: 403, title: IdentityErrors.EmailNotVerified.Description, extensions: new Dictionary<string, object?> { ["code"] = IdentityErrors.EmailNotVerified.Code });
                    }

                    var result = await handler.Handle(new GetTwoFactorStatusQuery(userContext.UserId), cancellationToken);
                    return result.Match(status => Results.Ok(new TwoFactorStatusResponse(status.Enabled, status.RecoveryCodesLeft)));
                }
            )
            .WithName("GetTwoFactorStatus")
            .WithTags(Tags.Auth)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .RequireRateLimiting(RateLimitPolicies.Sensitive)
            .Produces<TwoFactorStatusResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class TwoFactorSetupEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/2fa/setup",
                async (
                    TwoFactorSetupRequest request,
                    IUserContext userContext,
                    UserManager<User> userManager,
                    ICommandHandler<BeginTwoFactorSetupCommand, TwoFactorSetupDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(statusCode: 403, title: IdentityErrors.EmailNotVerified.Description, extensions: new Dictionary<string, object?> { ["code"] = IdentityErrors.EmailNotVerified.Code });
                    }

                    var result = await handler.Handle(
                        new BeginTwoFactorSetupCommand(userContext.UserId, request.Password),
                        cancellationToken
                    );
                    return result.Match(setup => Results.Ok(new TwoFactorSetupResponse(setup.SharedKey, setup.AuthenticatorUri)));
                }
            )
            .WithName("SetupTwoFactor")
            .WithTags(Tags.Auth)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .RequireRateLimiting(RateLimitPolicies.Sensitive)
            .Produces<TwoFactorSetupResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class TwoFactorEnableEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/2fa/enable",
                async (
                    TwoFactorEnableRequest request,
                    IUserContext userContext,
                    UserManager<User> userManager,
                    ICommandHandler<EnableTwoFactorCommand, TwoFactorEnabledDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(statusCode: 403, title: IdentityErrors.EmailNotVerified.Description, extensions: new Dictionary<string, object?> { ["code"] = IdentityErrors.EmailNotVerified.Code });
                    }

                    var result = await handler.Handle(
                        new EnableTwoFactorCommand(userContext.UserId, request.Code),
                        cancellationToken
                    );
                    return result.Match(enabled => Results.Ok(new TwoFactorEnabledResponse(enabled.RecoveryCodes)));
                }
            )
            .WithName("EnableTwoFactor")
            .WithTags(Tags.Auth)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .RequireRateLimiting(RateLimitPolicies.Sensitive)
            .Produces<TwoFactorEnabledResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class TwoFactorDisableEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/2fa/disable",
                async (
                    TwoFactorDisableRequest request,
                    IUserContext userContext,
                    UserManager<User> userManager,
                    ICommandHandler<DisableTwoFactorCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(statusCode: 403, title: IdentityErrors.EmailNotVerified.Description, extensions: new Dictionary<string, object?> { ["code"] = IdentityErrors.EmailNotVerified.Code });
                    }

                    var result = await handler.Handle(
                        new DisableTwoFactorCommand(userContext.UserId, request.Password, request.Code),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("DisableTwoFactor")
            .WithTags(Tags.Auth)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .RequireRateLimiting(RateLimitPolicies.Sensitive)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class RegenerateRecoveryCodesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/2fa/recovery-codes",
                async (
                    RegenerateRecoveryCodesRequest request,
                    IUserContext userContext,
                    UserManager<User> userManager,
                    ICommandHandler<RegenerateRecoveryCodesCommand, TwoFactorEnabledDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(statusCode: 403, title: IdentityErrors.EmailNotVerified.Description, extensions: new Dictionary<string, object?> { ["code"] = IdentityErrors.EmailNotVerified.Code });
                    }

                    var result = await handler.Handle(
                        new RegenerateRecoveryCodesCommand(userContext.UserId, request.Password, request.Code),
                        cancellationToken
                    );
                    return result.Match(enabled => Results.Ok(new TwoFactorEnabledResponse(enabled.RecoveryCodes)));
                }
            )
            .WithName("RegenerateRecoveryCodes")
            .WithTags(Tags.Auth)
            .RequireAuthorization(IdentityAuthorizationPolicies.EmailVerified)
            .RequireRateLimiting(RateLimitPolicies.Sensitive)
            .Produces<TwoFactorEnabledResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal static class TwoFactorEndpointHelpers
{
    internal static async Task<bool> IsEmailVerifiedAsync(UserManager<User> userManager, Guid userId)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user?.EmailConfirmed == true;
    }
}


internal sealed class TwoFactorLoginEndpoint : IEndpoint
{
    public sealed record TwoFactorLoginRequest(string Ticket, string Code);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/login-2fa",
                async (
                    TwoFactorLoginRequest request,
                    ICommandHandler<Login2FaCommand, AuthResult> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new Login2FaCommand(
                            request.Ticket,
                            request.Code,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(auth =>
                    {
                        RefreshTokenCookie.Append(http, auth);
                        return Results.Ok(AuthResponse.From(auth));
                    });
                }
            )
            .WithName("LoginTwoFactor")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<AuthResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}
