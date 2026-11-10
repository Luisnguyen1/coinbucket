using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Auth.Login;
using CoinBucket.Modules.Identity.Application.Auth.Logout;
using CoinBucket.Modules.Identity.Application.Auth.Refresh;
using CoinBucket.Modules.Identity.Application.Auth.Register;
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
                    RegisterRequest request,
                    ICommandHandler<RegisterUserCommand, RegisterResponse> handler,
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

internal sealed class LoginEndpoint : IEndpoint
{
    public sealed record LoginRequest(string Email, string Password);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/login",
                async (
                    LoginRequest request,
                    ICommandHandler<LoginCommand, AuthResult> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new LoginCommand(request.Email, request.Password),
                        cancellationToken
                    );
                    return result.Match(auth =>
                    {
                        RefreshTokenCookie.Append(http, auth);
                        return Results.Ok(AuthResponse.From(auth));
                    });
                }
            )
            .WithName("Login")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.AuthLogin)
            .Produces<AuthResponse>()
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
                    ICommandHandler<RefreshSessionCommand, AuthResult> handler,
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
                    IQueryHandler<GetCurrentUserQuery, UserDto> handler,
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

internal static class Tags
{
    public const string Auth = "Auth";
    public const string Account = "Account";
}
