using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Account;
using CoinBucket.Modules.Identity.Application.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

internal sealed class ChangePasswordEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/password",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] ChangePasswordRequest request,
                    IUserContext userContext,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ChangePasswordCommand, AuthResult> handler,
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
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
