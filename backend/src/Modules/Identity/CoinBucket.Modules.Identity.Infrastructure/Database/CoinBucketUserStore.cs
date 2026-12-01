using System.Security.Cryptography;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Identity.Infrastructure.Database;

/// <summary>
/// Identity user store that encrypts the TOTP authenticator key at rest and stores recovery codes
/// only as SHA-256 hashes (SEC-001). Plugged in instead of the default EF store.
/// </summary>
public sealed class CoinBucketUserStore(IdentityModuleDbContext context, IDataProtectionProvider dataProtection)
    : UserStore<User, Microsoft.AspNetCore.Identity.IdentityRole<Guid>, IdentityModuleDbContext, Guid>(context)
{
    private const string AuthenticatorLoginProvider = "[AspNetUserStore]";
    private const string AuthenticatorKeyName = "AuthenticatorKey";
    private const string RecoveryCodeLoginProvider = "RecoveryCode";

    private readonly IDataProtector _protector = dataProtection.CreateProtector(
        "CoinBucket.Identity.AuthenticatorKey.v1"
    );

    public override async Task<string?> GetAuthenticatorKeyAsync(
        User user,
        CancellationToken cancellationToken = default
    )
    {
        var protectedKey = await base.GetAuthenticatorKeyAsync(user, cancellationToken);
        if (string.IsNullOrEmpty(protectedKey))
        {
            return null;
        }

        try
        {
            return _protector.Unprotect(protectedKey);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public override async Task SetAuthenticatorKeyAsync(
        User user,
        string key,
        CancellationToken cancellationToken = default
    )
    {
        await base.SetAuthenticatorKeyAsync(user, _protector.Protect(key), cancellationToken);
    }

    public override async Task ReplaceCodesAsync(
        User user,
        IEnumerable<string> recoveryCodes,
        CancellationToken cancellationToken = default
    )
    {
        var existing = await Context
            .UserTokens.Where(t => t.UserId.Equals(user.Id) && t.LoginProvider == RecoveryCodeLoginProvider)
            .ToListAsync(cancellationToken);
        Context.UserTokens.RemoveRange(existing);

        foreach (var code in recoveryCodes)
        {
            var normalized = TwoFactorCodes.NormalizeRecoveryCode(code);
            var hash = TwoFactorCodes.HashRecoveryCode(normalized);
            Context.UserTokens.Add(
                new IdentityUserToken<Guid>
                {
                    UserId = user.Id,
                    LoginProvider = RecoveryCodeLoginProvider,
                    Name = hash,
                    Value = string.Empty,
                }
            );
        }

        await Context.SaveChangesAsync(cancellationToken);
    }

    public override async Task<bool> RedeemCodeAsync(
        User user,
        string code,
        CancellationToken cancellationToken = default
    )
    {
        var normalized = TwoFactorCodes.NormalizeRecoveryCode(code);
        var hash = TwoFactorCodes.HashRecoveryCode(normalized);

        var tokens = await Context
            .UserTokens.Where(t => t.UserId.Equals(user.Id) && t.LoginProvider == RecoveryCodeLoginProvider)
            .ToListAsync(cancellationToken);

        var hashBytes = Convert.FromHexString(hash);
        IdentityUserToken<Guid>? token = null;
        foreach (var t in tokens)
        {
            if (t.Name is null)
            {
                continue;
            }
            try
            {
                var candidate = Convert.FromHexString(t.Name);
                if (
                    candidate.Length == hashBytes.Length
                    && CryptographicOperations.FixedTimeEquals(candidate, hashBytes)
                )
                {
                    token = t;
                    break;
                }
            }
            catch (FormatException) { }
        }

        if (token is null)
        {
            return false;
        }

        Context.UserTokens.Remove(token);
        await Context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public override async Task<int> CountCodesAsync(User user, CancellationToken cancellationToken = default) =>
        await Context.UserTokens.CountAsync(
            t => t.UserId.Equals(user.Id) && t.LoginProvider == RecoveryCodeLoginProvider,
            cancellationToken
        );
}
