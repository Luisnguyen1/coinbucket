using CoinBucket.Modules.Identity.Application.Abstractions;
using Microsoft.AspNetCore.DataProtection;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

/// <summary>
/// Encrypts recoverable secrets (TOTP shared secrets, API key HMAC secrets) with AES-GCM via
/// ASP.NET Core Data Protection. Key material lives outside the database, so a database dump alone
/// cannot decrypt secrets. Registered per purpose (see <see cref="SecretPurposes"/>) with keyed services.
/// </summary>
internal sealed class DataProtectionSecretProtector(IDataProtectionProvider provider, string purpose) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector($"Identity.{purpose}.v1");

    public string Protect(string plain) => _protector.Protect(plain);

    public string? TryUnprotect(string cipher)
    {
        try
        {
            return _protector.Unprotect(cipher);
        }
        catch (Exception)
        {
            // Wrong key ring or corrupted payload: treat as unusable rather than failing the request.
            return null;
        }
    }
}
