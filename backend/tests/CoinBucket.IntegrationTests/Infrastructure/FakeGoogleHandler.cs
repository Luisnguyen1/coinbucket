using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.IntegrationTests.Infrastructure;

/// <summary>
/// Stands in for Google: instead of redirecting to Google, it writes the provider identity (taken from
/// test request headers) into the external cookie and jumps straight to the completion endpoint.
/// </summary>
internal sealed class FakeGoogleHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SubHeader = "X-Test-External-Sub";
    public const string EmailHeader = "X-Test-External-Email";
    public const string NameHeader = "X-Test-External-Name";
    public const string VerifiedHeader = "X-Test-Email-Verified";
    public const string ExternalCookieScheme = "cb-external";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var email = Request.Headers[EmailHeader].ToString();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Request.Headers[SubHeader].ToString()),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Name, NameOrEmail()),
            new(
                "email_verified",
                string.Equals(Request.Headers[VerifiedHeader].ToString(), "false", StringComparison.OrdinalIgnoreCase)
                    ? "false"
                    : "true"
            ),
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        await Context.SignInAsync(ExternalCookieScheme, new ClaimsPrincipal(identity), properties);
        Response.Redirect(properties.RedirectUri ?? "/");
    }

    private string NameOrEmail()
    {
        var name = Request.Headers[NameHeader].ToString();
        return string.IsNullOrWhiteSpace(name) ? Request.Headers[EmailHeader].ToString() : name;
    }
}
