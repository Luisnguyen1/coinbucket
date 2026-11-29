using System.Text.Encodings.Web;
using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

internal sealed class ApiKeyAuthenticationOptions : AuthenticationSchemeOptions;

internal sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<ApiKeyAuthenticationOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder
) : AuthenticationHandler<ApiKeyAuthenticationOptions>(options, loggerFactory, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var keyId = Request.Headers[ApiKeyDefaults.ApiKeyHeader].ToString();
        return string.IsNullOrWhiteSpace(keyId)
            ? Task.FromResult(AuthenticateResult.NoResult())
            : Task.FromResult(AuthenticateResult.Fail("API key authentication not configured."));
    }
}
