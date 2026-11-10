using Microsoft.AspNetCore.Authentication.Google;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

/// <summary>Google sign-in settings. Keep the secret in user-secrets or an environment variable.</summary>
public sealed class ExternalAuthOptions
{
    public const string SectionName = "Authentication:Google";

    public bool Enabled { get; init; }

    public string ClientId { get; init; } = string.Empty;

    public string ClientSecret { get; init; } = string.Empty;

    /// <summary>Scheme that holds the provider identity between Google's callback and our own completion step.</summary>
    public static string CookieScheme => "cb-external";

    public static string Provider => GoogleDefaults.AuthenticationScheme;

    public static string CallbackPath => "/api/auth/external/google/callback";

    public static string CompletePath => "/api/auth/external/google/complete";

    public static string ChallengePath => "/api/auth/external/google";

    /// <summary>Provider key in the Identity login table; also the wire value used by the API.</summary>
    public static string LoginProvider => "Google";
}
