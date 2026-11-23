using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Auth.Login2Fa;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using QRCoder;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

/// <summary>Setup response: the otpauth URI for manual entry plus a ready-to-render QR code PNG (base64).</summary>
public sealed record TwoFactorSetupResponse(string OtpauthUri, string QrCodePngBase64)
{
    public static TwoFactorSetupResponse From(TwoFactorSetupDto setup) =>
        new(setup.OtpauthUri, Convert.ToBase64String(RenderQrPng(setup.OtpauthUri)));

    private static byte[] RenderQrPng(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        using var qr = new PngByteQRCode(data);
        return qr.GetGraphic(pixelsPerModule: 4);
    }
}

internal sealed class TwoFactorSetupEndpoint : IEndpoint
{
    public sealed record TwoFactorSetupRequest(string Password);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/2fa/setup",
                async (
                    TwoFactorSetupRequest request,
                    HttpContext http,
                    ICommandHandler<SetupTwoFactorCommand, TwoFactorSetupDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new SetupTwoFactorCommand(userId.Value, request.Password),
                        cancellationToken
                    );
                    return result.Match(setup => Results.Ok(TwoFactorSetupResponse.From(setup)));
                }
            )
            .WithName("SetupTwoFactor")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<TwoFactorSetupResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

/// <summary>Enable response: the ten recovery codes in plain text, shown exactly once.</summary>
public sealed record TwoFactorEnabledResponse(IReadOnlyList<string> RecoveryCodes);

internal sealed class TwoFactorEnableEndpoint : IEndpoint
{
    public sealed record TwoFactorEnableRequest(string Password, string Code);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/2fa/enable",
                async (
                    TwoFactorEnableRequest request,
                    HttpContext http,
                    ICommandHandler<EnableTwoFactorCommand, TwoFactorEnabledDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new EnableTwoFactorCommand(userId.Value, request.Password, request.Code),
                        cancellationToken
                    );
                    return result.Match(enabled => Results.Ok(new TwoFactorEnabledResponse(enabled.RecoveryCodes)));
                }
            )
            .WithName("EnableTwoFactor")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces<TwoFactorEnabledResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class TwoFactorDisableEndpoint : IEndpoint
{
    public sealed record TwoFactorDisableRequest(string Password, string Code);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/auth/2fa/disable",
                async (
                    TwoFactorDisableRequest request,
                    HttpContext http,
                    ICommandHandler<DisableTwoFactorCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var userId = http.User.GetUserId();
                    if (userId is null)
                    {
                        return Results.Unauthorized();
                    }

                    var result = await handler.Handle(
                        new DisableTwoFactorCommand(userId.Value, request.Password, request.Code),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("DisableTwoFactor")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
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

internal sealed class GetTwoFactorStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/2fa/status",
                async (
                    IUserContext user,
                    IQueryHandler<GetTwoFactorStatusQuery, TwoFactorStatusDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetTwoFactorStatusQuery(user.UserId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTwoFactorStatus")
            .WithTags(Tags.Auth)
            .RequireAuthorization()
            .Produces<TwoFactorStatusDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}
