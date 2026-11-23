using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// WebAuthn relying-party configuration (SEC-007). Defaults target local development
/// (Vite dev server on 5173); production overrides via "Identity:Passkeys" in config.
/// </summary>
public sealed class PasskeyOptions
{
    public const string SectionName = "Identity:Passkeys";

    /// <summary>The relying party id: the registrable domain passkeys are scoped to (no scheme, no port).</summary>
    [Required]
    public string Rpid { get; init; } = "localhost";

    /// <summary>Display name shown by the browser/OS prompt when creating or using a passkey.</summary>
    [Required]
    public string RpName { get; init; } = "CoinBucket";

    /// <summary>Exact origins allowed in clientDataJSON (scheme + host + port). At least one required.</summary>
    [Required, MinLength(1)]
    public string[] Origins { get; init; } = ["http://localhost:5173"];

    /// <summary>How long a challenge stays valid, in minutes. Also the options timeout advertised to the browser.</summary>
    [Range(1, 15)]
    public int ChallengeTtlMinutes { get; init; } = 3;
}
