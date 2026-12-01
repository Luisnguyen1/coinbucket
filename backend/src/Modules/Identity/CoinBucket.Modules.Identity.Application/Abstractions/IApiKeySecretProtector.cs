namespace CoinBucket.Modules.Identity.Application.Abstractions;

public interface IApiKeySecretProtector
{
    byte[] Protect(string plainSecret);
    string? Unprotect(byte[] secretCiphertext);
}
