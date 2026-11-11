namespace CoinBucket.Modules.Identity.Application.Abstractions;

/// <summary>
/// Purpose keys for <see cref="ISecretProtector"/> registrations. Distinct purposes keep ciphertexts
/// non-interchangeable: a secret protected for one feature cannot be substituted into another.
/// </summary>
public static class SecretPurposes
{
    public const string Totp = "totp";
    public const string ApiKey = "api-key";
}
