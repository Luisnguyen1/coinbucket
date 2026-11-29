using System.Security.Claims;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Application.Account;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Auth.External;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Identity.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Identity.Infrastructure.Endpoints;

/// <summary>Kicks off the Google redirect. The browser carries <c>mode</c>/<c>returnUrl</c> through the OAuth state.</summary>
internal sealed class ExternalChallengeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                ExternalAuthOptions.ChallengePath,
                async (string? mode, string? returnUrl, string? ticket, IAuthenticationSchemeProvider schemes) =>
                {
                    if (!await ExternalAuthSupport.IsProviderRegisteredAsync(schemes))
                    {
                        return IdentityErrors.ExternalLoginDisabled.ToProblem();
                    }

                    var loginMode = ParseMode(mode);
                    if (loginMode is null)
                    {
                        return Results.ValidationProblem(
                            new Dictionary<string, string[]> { ["mode"] = ["Mode must be 'login' or 'link'."] }
                        );
                    }

                    if (loginMode == ExternalLoginMode.Link && string.IsNullOrWhiteSpace(ticket))
                    {
                        return Results.ValidationProblem(
                            new Dictionary<string, string[]>
                            {
                                ["ticket"] = ["A link ticket is required when mode is 'link'."],
                            }
                        );
                    }

                    var properties = new AuthenticationProperties { RedirectUri = ExternalAuthOptions.CompletePath };
                    properties.Items["mode"] = loginMode == ExternalLoginMode.Link ? "link" : "login";
                    properties.Items["returnUrl"] = SafeReturnUrl(returnUrl);
                    if (loginMode == ExternalLoginMode.Link)
                    {
                        properties.Items["ticket"] = ticket;
                    }

                    return Results.Challenge(properties, [ExternalAuthOptions.Provider]);
                }
            )
            .WithName("StartGoogleLogin")
            .WithTags(Tags.Auth)
            .Produces(StatusCodes.Status302Found)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

    internal static ExternalLoginMode? ParseMode(string? mode) =>
        string.IsNullOrWhiteSpace(mode) || string.Equals(mode, "login", StringComparison.OrdinalIgnoreCase)
            ? ExternalLoginMode.Login
        : string.Equals(mode, "link", StringComparison.OrdinalIgnoreCase) ? ExternalLoginMode.Link
        : null;

    /// <summary>Only same-site absolute paths are allowed, so the redirect can never leave the SPA.</summary>
    internal static string SafeReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl) || returnUrl.Length > 512)
        {
            return "/";
        }

        if (!returnUrl.StartsWith('/') || returnUrl.StartsWith("//", StringComparison.Ordinal))
        {
            return "/";
        }

        // Backslashes are treated as slashes by some browsers, so reject them in the authority slot.
        return returnUrl.StartsWith("/\\", StringComparison.Ordinal) ? "/" : returnUrl;
    }
}

/// <summary>
/// Google's callback lands on the <c>cb-external</c> cookie scheme. This endpoint reads the identity,
/// clears the cookie and issues the real session (or the error redirect) without ever putting tokens
/// in the URL.
/// </summary>
internal sealed class ExternalCompleteEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                ExternalAuthOptions.CompletePath,
                async (
                    HttpContext http,
                    IAuthenticationSchemeProvider schemes,
                    EmailOptions appOptions,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ExternalLoginCommand, ExternalLoginResult> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var frontend = appOptions.FrontendBaseUrl.TrimEnd('/');
                    string ErrorRedirect(Error error) =>
                        $"{frontend}/auth/callback?error={Uri.EscapeDataString(error.Code)}";

                    if (!await ExternalAuthSupport.IsProviderRegisteredAsync(schemes))
                    {
                        return Results.Redirect(ErrorRedirect(IdentityErrors.ExternalLoginDisabled));
                    }

                    var external = await http.AuthenticateAsync(ExternalAuthOptions.CookieScheme);
                    await http.SignOutAsync(ExternalAuthOptions.CookieScheme);

                    if (!external.Succeeded || external.Principal is null)
                    {
                        return Results.Redirect(ErrorRedirect(IdentityErrors.ExternalLoginFailed));
                    }

                    var items = external.Properties?.Items ?? new Dictionary<string, string?>();
                    var mode = ExternalChallengeEndpoint.ParseMode(Item(items, "mode"));
                    if (mode is null)
                    {
                        return Results.Redirect(ErrorRedirect(IdentityErrors.ExternalLoginFailed));
                    }

                    var principal = external.Principal;
                    var providerKey =
                        principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");

                    if (string.IsNullOrWhiteSpace(providerKey))
                    {
                        return Results.Redirect(ErrorRedirect(IdentityErrors.ExternalLoginFailed));
                    }

                    var command = new ExternalLoginCommand(
                        ExternalAuthOptions.LoginProvider,
                        providerKey,
                        principal.FindFirstValue(ClaimTypes.Email) ?? principal.FindFirstValue("email"),
                        string.Equals(
                            principal.FindFirstValue("email_verified"),
                            "true",
                            StringComparison.OrdinalIgnoreCase
                        ),
                        principal.FindFirstValue(ClaimTypes.Name),
                        mode.Value,
                        Item(items, "ticket")
                    );

                    var result = await handler.Handle(command, cancellationToken);
                    if (result.IsFailure)
                    {
                        return Results.Redirect(ErrorRedirect(result.Error));
                    }

                    if (result.Value.Challenge is { } challenge)
                    {
                        // The account has 2FA: no cookie yet. The SPA collects the code and calls
                        // POST /api/auth/login/2fa with this challenge.
                        return Results.Redirect(
                            $"{frontend}/login/2fa?challenge={Uri.EscapeDataString(challenge.ChallengeToken)}"
                        );
                    }

                    if (result.Value.Session is { } session)
                    {
                        RefreshTokenCookie.Append(http, session);
                    }

                    var returnUrl = ExternalChallengeEndpoint.SafeReturnUrl(Item(items, "returnUrl"));
                    return Results.Redirect($"{frontend}/auth/callback?returnUrl={Uri.EscapeDataString(returnUrl)}");
                }
            )
            .WithName("CompleteGoogleLogin")
            .WithTags(Tags.Auth)
            .Produces(StatusCodes.Status302Found)
            .ProducesProblem(StatusCodes.Status404NotFound);

    private static string? Item(IDictionary<string, string?> items, string key) =>
        items.TryGetValue(key, out var value) ? value : null;
}

/// <summary>Tells the SPA which provider buttons to show.</summary>
internal sealed class AuthProvidersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/auth/providers",
                async (IAuthenticationSchemeProvider schemes) =>
                    await ExternalAuthSupport.IsProviderRegisteredAsync(schemes)
                        ? Results.Ok(new[] { "google" })
                        : Results.Ok(Array.Empty<string>())
            )
            .WithName("GetAuthProviders")
            .WithTags(Tags.Auth)
            .Produces<string[]>();
}

internal sealed class CreateExternalLinkTicketEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/account/external-logins/google/link-ticket",
                async (
                    IUserContext userContext,
                    IAuthenticationSchemeProvider schemes,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CreateExternalLinkTicketCommand, ExternalLinkTicketDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    if (!await ExternalAuthSupport.IsProviderRegisteredAsync(schemes))
                    {
                        return IdentityErrors.ExternalLoginDisabled.ToProblem();
                    }

                    var result = await handler.Handle(
                        new CreateExternalLinkTicketCommand(userContext.UserId, ExternalAuthOptions.LoginProvider),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("CreateExternalLinkTicket")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .Produces<ExternalLinkTicketDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class ExternalLoginsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/account/external-logins",
                async (
                    IUserContext userContext,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetExternalLoginsQuery, IReadOnlyList<ExternalLoginDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetExternalLoginsQuery(userContext.UserId),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetExternalLogins")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .Produces<ExternalLoginDto[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal static class ExternalAuthSupport
{
    /// <summary>The module only registers the Google scheme when the provider is enabled.</summary>
    public static async Task<bool> IsProviderRegisteredAsync(IAuthenticationSchemeProvider schemes) =>
        await schemes.GetSchemeAsync(ExternalAuthOptions.Provider) is not null;
}

internal sealed class RemoveExternalLoginEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/account/external-logins/google",
                async (
                    IUserContext userContext,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RemoveExternalLoginCommand> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new RemoveExternalLoginCommand(userContext.UserId, ExternalAuthOptions.LoginProvider),
                        cancellationToken
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("RemoveExternalLogin")
            .WithTags(Tags.Account)
            .RequireAuthorization()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}
