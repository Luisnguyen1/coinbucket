using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Account;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Auth.PasswordReset;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

internal sealed class ForgotPasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/forgot-password",
                async (
                    ForgotPasswordRequest request,
                    ICommandHandler<ForgotPasswordCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new ForgotPasswordCommand(request.Email), cancellationToken);
                    return result.Match(() => Results.Accepted());
                }
            )
            .WithName("ForgotPassword")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.AuthReset)
            .Produces(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}

internal sealed class ResetPasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/reset-password",
                async (
                    ResetPasswordRequest request,
                    ICommandHandler<ResetPasswordCommand> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ResetPasswordCommand(request.UserId, request.Token, request.NewPassword),
                        cancellationToken
                    );

                    // A reset makes every existing session invalid, including the one this browser holds.
                    if (result.IsSuccess)
                    {
                        RefreshTokenCookie.Delete(http);
                    }

                    return result.Match(Results.NoContent);
                }
            )
            .WithName("ResetPassword")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.AuthReset)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}

internal sealed class ChangePasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/password",
                async (
                    ChangePasswordRequest request,
                    IUserContext userContext,
                    ICommandHandler<ChangePasswordCommand, AuthResult> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ChangePasswordCommand(userContext.UserId, request.CurrentPassword, request.NewPassword),
                        cancellationToken
                    );

                    return result.Match(auth =>
                    {
                        RefreshTokenCookie.Append(http, auth);
                        return Results.Ok(AuthResponse.From(auth));
                    });
                }
            )
            .WithName("ChangePassword")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .Produces<AuthResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
