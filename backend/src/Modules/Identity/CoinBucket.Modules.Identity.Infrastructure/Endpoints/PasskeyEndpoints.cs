using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Auth.Passkeys;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

internal sealed class CreatePasskeyOptionsEndpoint : IEndpoint
{
    public sealed record PasskeyRegisterOptionsRequest(string? Label);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/passkeys/register/options",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] PasskeyRegisterOptionsRequest request,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CreatePasskeyOptionsCommand, PasskeyCreationOptionsDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new CreatePasskeyOptionsCommand(userId.Value, request.Label),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("CreatePasskeyOptions")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<PasskeyCreationOptionsDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class VerifyPasskeyRegistrationEndpoint : IEndpoint
{
    public sealed record PasskeyRegisterVerifyRequest(PasskeyAttestationResponseDto AttestationResponse);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/passkeys/register/verify",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] PasskeyRegisterVerifyRequest request,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<VerifyPasskeyRegistrationCommand, PasskeyRegisteredDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new VerifyPasskeyRegistrationCommand(userId.Value, request.AttestationResponse),
                        cancellationToken
                    );
                    return result.Match(registered =>
                        Results.Created($"/api/auth/passkeys/{registered.Id}", registered)
                    );
                }
            )
            .WithName("VerifyPasskeyRegistration")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<PasskeyRegisteredDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class CreatePasskeyLoginOptionsEndpoint : IEndpoint
{
    public sealed record PasskeyLoginOptionsRequest(string Ticket);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/passkeys/login/options",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] PasskeyLoginOptionsRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CreatePasskeyLoginOptionsCommand, PasskeyAssertionOptionsDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new CreatePasskeyLoginOptionsCommand(request.Ticket),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("CreatePasskeyLoginOptions")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<PasskeyAssertionOptionsDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class VerifyPasskeyLoginEndpoint : IEndpoint
{
    public sealed record PasskeyLoginVerifyRequest(string Ticket, PasskeyAssertionResponseDto AssertionResponse);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/passkeys/login/verify",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] PasskeyLoginVerifyRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<VerifyPasskeyLoginCommand, AuthResult> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new VerifyPasskeyLoginCommand(
                            request.Ticket,
                            request.AssertionResponse,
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
            .WithName("VerifyPasskeyLogin")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<AuthResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class CreatePasskeyPasswordlessOptionsEndpoint : IEndpoint
{
    public sealed record PasskeyPasswordlessOptionsRequest(string? Email);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/passkeys/passwordless/options",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] PasskeyPasswordlessOptionsRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CreatePasskeyPasswordlessOptionsCommand, PasskeyAssertionOptionsDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new CreatePasskeyPasswordlessOptionsCommand(request.Email),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("CreatePasskeyPasswordlessOptions")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<PasskeyAssertionOptionsDto>()
            .ProducesValidationProblem();
}

internal sealed class VerifyPasskeyPasswordlessEndpoint : IEndpoint
{
    public sealed record PasskeyPasswordlessVerifyRequest(PasskeyAssertionResponseDto AssertionResponse);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/passkeys/passwordless/verify",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] PasskeyPasswordlessVerifyRequest request,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<VerifyPasskeyPasswordlessCommand, AuthResult> handler,
                    HttpContext http,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new VerifyPasskeyPasswordlessCommand(
                            request.AssertionResponse,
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
            .WithName("VerifyPasskeyPasswordless")
            .WithTags(Tags.Auth)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<AuthResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class ListPasskeysEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/passkeys",
                async (
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetPasskeysQuery, IReadOnlyList<PasskeyDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(new GetPasskeysQuery(userId.Value), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("ListPasskeys")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .Produces<IReadOnlyList<PasskeyDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class DeletePasskeyEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/auth/passkeys/{id:guid}",
                async (
                    Guid id,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<DeletePasskeyCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new DeletePasskeyCommand(
                            userId.Value,
                            id,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("DeletePasskey")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
