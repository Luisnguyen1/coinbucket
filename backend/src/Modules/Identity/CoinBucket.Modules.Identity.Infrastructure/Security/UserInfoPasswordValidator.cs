using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using System.Collections.Generic;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// Rejects passwords that contain the user's email local part (4+ chars) or display name (SEC-006).
/// </summary>
internal sealed class UserInfoPasswordValidator : IPasswordValidator<User>
{
    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return Task.FromResult(IdentityResult.Success);
        }

        var errors = new List<IdentityError>();

        var email = user.Email;
        if (!string.IsNullOrWhiteSpace(email))
        {
            var at = email.IndexOf('@');
            var local = at > 0 ? email[..at] : email;
            if (local.Length >= 4 && password.Contains(local, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(
                    new IdentityError
                    {
                        Code = "PasswordContainsUserInfo",
                        Description = "Password must not contain your email address.",
                    }
                );
            }
        }

        if (!string.IsNullOrWhiteSpace(user.DisplayName) && password.Contains(user.DisplayName, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add(
                new IdentityError
                {
                    Code = "PasswordContainsUserInfo",
                    Description = "Password must not contain your name.",
                }
            );
        }

        return Task.FromResult(errors.Count == 0 ? IdentityResult.Success : IdentityResult.Failed(errors.ToArray()));
    }
}