namespace CoinBucket.Api.Extensions;

/// <summary>
/// One setting for the public address of the web app, <c>App:FrontendBaseUrl</c> (env <c>App__FrontendBaseUrl</c>).
/// Several modules need it under their own keys: links in emails (verify, reset password, "not me"), the redirect
/// after Google sign-in, and the WebAuthn relying party for passkeys. Rather than asking operators to repeat the
/// URL in every section, the host fills those keys from it when they are not set explicitly.
/// </summary>
internal static class PublicUrlConfiguration
{
    internal const string FrontendBaseUrlKey = "App:FrontendBaseUrl";
    private const string EmailLinksKey = "Email:FrontendBaseUrl";
    private const string PasskeyRpIdKey = "Identity:Passkeys:Rpid";
    private const string PasskeyOriginKey = "Identity:Passkeys:Origins:0";

    public static WebApplicationBuilder AddPublicUrlDefaults(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        var publicUrl = configuration[FrontendBaseUrlKey]?.Trim().TrimEnd('/');
        if (!string.IsNullOrEmpty(publicUrl) && Uri.TryCreate(publicUrl, UriKind.Absolute, out var uri))
        {
            var derived = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            void Default(string key, string value)
            {
                // Explicit per-module settings always win.
                if (string.IsNullOrWhiteSpace(configuration[key]))
                {
                    derived[key] = value;
                }
            }

            Default(EmailLinksKey, publicUrl);
            Default(PasskeyOriginKey, uri.GetLeftPart(UriPartial.Authority));
            Default(PasskeyRpIdKey, uri.Host);
            if (derived.Count > 0)
            {
                configuration.AddInMemoryCollection(derived);
            }
        }

        if (!builder.Environment.IsDevelopment())
        {
            EnsurePublicUrl(configuration[EmailLinksKey], EmailLinksKey);
        }

        return builder;
    }

    /// <summary>
    /// Outside development a missing or loopback URL means every emailed link (password reset, email verification)
    /// would point at localhost and be useless to users: refuse to start instead of failing silently.
    /// </summary>
    internal static void EnsurePublicUrl(string? value, string key)
    {
        if (
            string.IsNullOrWhiteSpace(value)
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || uri.IsLoopback
        )
        {
            throw new InvalidOperationException(
                $"{key} is '{value}'. Set {FrontendBaseUrlKey} (env App__FrontendBaseUrl, or PUBLIC_ORIGIN in "
                    + "docker-compose.prod.yml) to the public URL of the web app, e.g. https://coinbucket.example.com. "
                    + "Emailed links (password reset, email verification) and Google sign-in redirects use it."
            );
        }
    }
}
