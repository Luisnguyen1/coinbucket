using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Auth.ForgotPassword;
using CoinBucket.Modules.Identity.Application.Auth.Login;
using CoinBucket.Modules.Identity.Application.Auth.Logout;
using CoinBucket.Modules.Identity.Application.Auth.NotMe;
using CoinBucket.Modules.Identity.Application.Auth.Refresh;
using CoinBucket.Modules.Identity.Application.Auth.Register;
using CoinBucket.Modules.Identity.Application.Auth.ResendVerification;
using CoinBucket.Modules.Identity.Application.Auth.ResetPassword;
using CoinBucket.Modules.Identity.Application.Auth.VerifyEmail;
using CoinBucket.Modules.Identity.Application.Users;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserDto User)
{
    public static AuthResponse From(AuthResult result) =>
        new(result.AccessToken, result.AccessTokenExpiresAt, result.User);
}

internal static class RefreshTokenCookie
{
    public const string Name = "cb_refresh";
    private const string Path = "/api/auth";

    public static void Append(HttpContext http, AuthResult result) =>
        http.Response.Cookies.Append(
            Name,
            result.RefreshToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true, // browsers accept Secure cookies on http://localhost
                SameSite = SameSiteMode.Strict,
                Path = Path,
                Expires = result.RefreshTokenExpiresAt,
            }
        );

    public static string? Read(HttpContext http) => http.Request.Cookies[Name];

    public static void Delete(HttpContext http) =>
        http.Response.Cookies.Delete(
            Name,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = Path,
            }
        );
}

internal sealed class RegisterEndpoint : IEndpoint
{
    public sealed record RegisterRequest(string Email, string Password, string DisplayName);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/register",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] RegisterRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RegisterUserCommand, RegisterResponse> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new RegisterUserCommand(request.Email, request.Password, request.DisplayName),
                        cancellationToken
                    );
                    return result.Match(response => Results.Accepted(value: response));
                }
            )
            .WithName("Register")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.AuthRegister)
            .Produces<RegisterResponse>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}

/// <summary>The methods the account can use to complete the second factor.</summary>
public sealed record TwoFactorChallengeDto(
    string ChallengeToken,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<string> Methods
);

/// <summary>
/// Step 1 of sign-in. When <see cref="RequiresTwoFactor"/> is true no tokens are issued and the client
/// must redeem <see cref="Challenge"/> at POST /api/auth/login/2fa. The legacy <see cref="TwoFactorRequired"/>
/// and <see cref="Ticket"/> aliases keep pre-SEC-001-BE2 clients working during the rollout.
/// </summary>
public sealed record LoginResponse(
    bool RequiresTwoFactor,
    string? AccessToken,
    DateTimeOffset? ExpiresAt,
    UserDto? User,
    TwoFactorChallengeDto? Challenge
)
{
    public bool TwoFactorRequired => RequiresTwoFactor;

    public string? Ticket => Challenge?.ChallengeToken;
}

internal sealed class LoginEndpoint : IEndpoint
{
    public sealed record LoginRequest(string Email, string Password);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/login",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] LoginRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<LoginCommand, LoginOutcome> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new LoginCommand(
                            request.Email,
                            request.Password,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(outcome =>
                    {
                        if (outcome.TwoFactor is { } challenge)
                        {
                            return Results.Ok(
                                new LoginResponse(
                                    true,
                                    null,
                                    null,
                                    null,
                                    new TwoFactorChallengeDto(
                                        challenge.ChallengeToken,
                                        challenge.ExpiresAt,
                                        challenge.Methods
                                    )
                                )
                            );
                        }

                        var session = outcome.Session!;
                        RefreshTokenCookie.Append(http, session);
                        return Results.Ok(
                            new LoginResponse(
                                false,
                                session.AccessToken,
                                session.AccessTokenExpiresAt,
                                session.User,
                                null
                            )
                        );
                    });
                }
            )
            .WithName("Login")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.AuthLogin)
            .Produces<LoginResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}

internal sealed class RefreshEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/refresh",
                async (
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RefreshSessionCommand, AuthResult> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new RefreshSessionCommand(RefreshTokenCookie.Read(http) ?? string.Empty),
                        cancellationToken
                    );

                    if (result.IsFailure)
                    {
                        RefreshTokenCookie.Delete(http);
                    }

                    return result.Match(auth =>
                    {
                        RefreshTokenCookie.Append(http, auth);
                        return Results.Ok(AuthResponse.From(auth));
                    });
                }
            )
            .WithName("RefreshSession")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<AuthResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class LogoutEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/logout",
                async (ICommandHandler<LogoutCommand> handler, HttpContext http, CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(
                        new LogoutCommand(RefreshTokenCookie.Read(http)),
                        cancellationToken
                    );
                    RefreshTokenCookie.Delete(http);
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("Logout")
            .WithTags(Tags.Auth)
            .Produces(StatusCodes.Status204NoContent);
}

internal sealed class MeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/me",
                async (
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetCurrentUserQuery, UserDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(new GetCurrentUserQuery(userId.Value), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetCurrentUser")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .Produces<UserDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>Generic acknowledgement used by email-triggering endpoints; identical for known and unknown addresses.</summary>
public sealed record AuthMessageResponse(string Message);

internal sealed class VerifyEmailEndpoint : IEndpoint
{
    public sealed record VerifyEmailRequest(Guid UserId, string Token);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/verify-email",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] VerifyEmailRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<VerifyEmailCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new VerifyEmailCommand(request.UserId, request.Token),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("VerifyEmail")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class ResendVerificationEndpoint : IEndpoint
{
    public sealed record ResendVerificationRequest(string Email);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/resend-verification",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] ResendVerificationRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ResendVerificationCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new ResendVerificationCommand(request.Email), cancellationToken);
                    return result.Match(() =>
                        Results.Accepted(
                            "/api/auth/me",
                            new AuthMessageResponse(
                                "If an account exists for this email, a verification email has been sent."
                            )
                        )
                    );
                }
            )
            .WithName("ResendEmailVerification")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.AuthMail)
            .Produces<AuthMessageResponse>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem();
}

internal sealed class ForgotPasswordEndpoint : IEndpoint
{
    public sealed record ForgotPasswordRequest(string Email);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/forgot-password",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] ForgotPasswordRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ForgotPasswordCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new ForgotPasswordCommand(request.Email), cancellationToken);
                    // Same 202 response whether or not the email is registered (no account enumeration).
                    return result.Match(() =>
                        Results.Accepted(
                            null,
                            new AuthMessageResponse(
                                "If an account exists for this email, password reset instructions have been sent."
                            )
                        )
                    );
                }
            )
            .WithName("ForgotPassword")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.AuthMail)
            .Produces<AuthMessageResponse>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem();
}

internal sealed class ReportUnrecognizedLoginEndpoint : IEndpoint
{
    public sealed record NotMeRequest(string Token);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/not-me",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] NotMeRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ReportUnrecognizedLoginCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    await handler.Handle(new ReportUnrecognizedLoginCommand(request.Token), cancellationToken);
                    return Results.NoContent();
                }
            )
            .WithName("ReportUnrecognizedLogin")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}

internal sealed class ResetPasswordEndpoint : IEndpoint
{
    public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/reset-password",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] ResetPasswordRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ResetPasswordCommand> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ResetPasswordCommand(request.UserId, request.Token, request.NewPassword),
                        cancellationToken
                    );

                    // The reset revoked every session: drop the refresh cookie so the client starts clean.
                    if (result.IsSuccess)
                    {
                        RefreshTokenCookie.Delete(http);
                    }

                    // No tokens are returned; the client must sign in again with the new password.
                    return result.Match(() =>
                        Results.Ok(new AuthMessageResponse("Password reset. Please sign in with your new password."))
                    );
                }
            )
            .WithName("ResetPassword")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<AuthMessageResponse>()
            .ProducesValidationProblem();
}

internal static class Tags
{
    public const string Auth = "Auth";
    public const string AuthAdmin = "Auth Admin";
    public const string Account = "Account";
}
