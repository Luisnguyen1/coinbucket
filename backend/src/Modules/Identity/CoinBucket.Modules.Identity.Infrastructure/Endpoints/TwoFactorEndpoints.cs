using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Account.TwoFactor;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Auth.LoginTwoFactor;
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
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetTwoFactorStatusQuery, TwoFactorStatusDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(
                            statusCode: 403,
                            title: IdentityErrors.EmailNotVerified.Description,
                            extensions: new Dictionary<string, object?>
                            {
                                ["code"] = IdentityErrors.EmailNotVerified.Code,
                            }
                        );
                    }

                    var result = await handler.Handle(
                        new GetTwoFactorStatusQuery(userContext.UserId),
                        cancellationToken
                    );
                    return result.Match(status =>
                        Results.Ok(new TwoFactorStatusResponse(status.Enabled, status.RecoveryCodesLeft))
                    );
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
                    [Microsoft.AspNetCore.Mvc.FromBody] TwoFactorSetupRequest request,
                    IUserContext userContext,
                    UserManager<User> userManager,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<BeginTwoFactorSetupCommand, TwoFactorSetupDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(
                            statusCode: 403,
                            title: IdentityErrors.EmailNotVerified.Description,
                            extensions: new Dictionary<string, object?>
                            {
                                ["code"] = IdentityErrors.EmailNotVerified.Code,
                            }
                        );
                    }

                    var result = await handler.Handle(
                        new BeginTwoFactorSetupCommand(userContext.UserId, request.Password),
                        cancellationToken
                    );
                    return result.Match(setup =>
                        Results.Ok(new TwoFactorSetupResponse(setup.SharedKey, setup.AuthenticatorUri))
                    );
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
                    [Microsoft.AspNetCore.Mvc.FromBody] TwoFactorEnableRequest request,
                    IUserContext userContext,
                    UserManager<User> userManager,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<EnableTwoFactorCommand, TwoFactorEnabledDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(
                            statusCode: 403,
                            title: IdentityErrors.EmailNotVerified.Description,
                            extensions: new Dictionary<string, object?>
                            {
                                ["code"] = IdentityErrors.EmailNotVerified.Code,
                            }
                        );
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
                    [Microsoft.AspNetCore.Mvc.FromBody] TwoFactorDisableRequest request,
                    IUserContext userContext,
                    UserManager<User> userManager,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<DisableTwoFactorCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(
                            statusCode: 403,
                            title: IdentityErrors.EmailNotVerified.Description,
                            extensions: new Dictionary<string, object?>
                            {
                                ["code"] = IdentityErrors.EmailNotVerified.Code,
                            }
                        );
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
                    [Microsoft.AspNetCore.Mvc.FromBody] RegenerateRecoveryCodesRequest request,
                    IUserContext userContext,
                    UserManager<User> userManager,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RegenerateRecoveryCodesCommand, TwoFactorEnabledDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await TwoFactorEndpointHelpers.IsEmailVerifiedAsync(userManager, userContext.UserId))
                    {
                        return Results.Problem(
                            statusCode: 403,
                            title: IdentityErrors.EmailNotVerified.Description,
                            extensions: new Dictionary<string, object?>
                            {
                                ["code"] = IdentityErrors.EmailNotVerified.Code,
                            }
                        );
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

/// <summary>Full session returned by step 2 of sign-in; <see cref="RecoveryCodesLeft"/> is set when a recovery code was used.</summary>
public sealed record TwoFactorLoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    UserDto User,
    int? RecoveryCodesLeft
);

internal sealed class TwoFactorLoginEndpoint : IEndpoint
{
    /// <summary>
    /// Accepts both the current <c>challengeToken</c> and the legacy <c>ticket</c> field, and a TOTP code
    /// or a recovery code in either <c>code</c> (legacy clients) or <c>recoveryCode</c>.
    /// </summary>
    public sealed record TwoFactorLoginRequest(
        string? ChallengeToken,
        string? Ticket,
        string? Code,
        string? RecoveryCode
    )
    {
        public string Token => ChallengeToken ?? Ticket ?? string.Empty;
    }

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        Map(app, "api/auth/login/2fa", "LoginTwoFactor");
        Map(app, "api/auth/login-2fa", "LoginTwoFactorLegacy");
    }

    private static void Map(IEndpointRouteBuilder app, string path, string name) =>
        app.MapPost(path, HandleAsync)
            .WithName(name)
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.AuthLogin)
            .Produces<TwoFactorLoginResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

    private static async Task<IResult> HandleAsync(
        [Microsoft.AspNetCore.Mvc.FromBody] TwoFactorLoginRequest request,
        [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CompleteTwoFactorLoginCommand, TwoFactorLoginResult> handler,
        HttpContext http,
        CancellationToken cancellationToken
    )
    {
        // A legacy client sends either kind of code in `code`; anything that is not a 6-digit TOTP value
        // after removing spaces/dashes is treated as a recovery code.
        var code = request.Code;
        var recoveryCode = request.RecoveryCode;
        if (recoveryCode is null && code is not null)
        {
            var compact = code.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
            if (compact.Length != 6 || !compact.All(char.IsDigit))
            {
                recoveryCode = code;
                code = null;
            }
        }

        var result = await handler.Handle(
            new CompleteTwoFactorLoginCommand(
                request.Token,
                code,
                recoveryCode,
                http.Connection.RemoteIpAddress?.ToString(),
                http.Request.Headers.UserAgent.ToString()
            ),
            cancellationToken
        );

        return result.Match(login =>
        {
            RefreshTokenCookie.Append(http, login.Session);
            return Results.Ok(
                new TwoFactorLoginResponse(
                    login.Session.AccessToken,
                    login.Session.AccessTokenExpiresAt,
                    login.Session.User,
                    login.RecoveryCodesLeft
                )
            );
        });
    }
}
