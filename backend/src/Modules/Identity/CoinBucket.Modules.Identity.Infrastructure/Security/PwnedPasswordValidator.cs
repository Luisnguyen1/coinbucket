using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// ASP.NET Core password validator that rejects passwords found in the HIBP corpus (SEC-006).
/// </summary>
internal sealed class PwnedPasswordValidator(IBreachedPasswordChecker breachedPasswords) : IPasswordValidator<User>
{
    public async Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return IdentityResult.Success;
        }

        if (await breachedPasswords.IsBreachedAsync(password, CancellationToken.None))
        {
            return IdentityResult.Failed(
                new IdentityError
                {
                    Code = "PasswordBreached",
                    Description = "This password has appeared in a data breach. Please choose a different one.",
                }
            );
        }

        return IdentityResult.Success;
    }
}