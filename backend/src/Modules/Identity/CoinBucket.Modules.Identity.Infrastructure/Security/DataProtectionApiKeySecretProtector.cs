using System.Text;
using CoinBucket.Modules.Identity.Application.Abstractions;
using Microsoft.AspNetCore.DataProtection;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

internal sealed class DataProtectionApiKeySecretProtector(IDataProtectionProvider provider) : IApiKeySecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("Identity.ApiKeySecret.v1");

    public byte[] Protect(string plainSecret) => _protector.Protect(Encoding.UTF8.GetBytes(plainSecret));

    public string? Unprotect(byte[] secretCiphertext)
    {
        try
        {
            return Encoding.UTF8.GetString(_protector.Unprotect(secretCiphertext));
        }
        catch
        {
            return null;
        }
    }
}
