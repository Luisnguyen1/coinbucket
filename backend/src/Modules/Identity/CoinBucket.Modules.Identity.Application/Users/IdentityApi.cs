using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Users;

/// <summary>
/// In-process read API for other modules (e.g. Market can personalize display currency later).
/// Values use the lowercase invariant API form ("usd", "vi", "system").
/// </summary>
internal sealed class IdentityApi(UserManager<User> userManager) : IIdentityApi
{
    public async Task<UserPreferencesDto?> GetUserPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is null
            ? null
            : new UserPreferencesDto(
                user.PreferredCurrency.ToString().ToLowerInvariant(),
                user.Language.ToString().ToLowerInvariant(),
                user.Theme.ToString().ToLowerInvariant(),
                user.TimeZone
            );
    }

    public async Task<EmailRecipientContract?> GetEmailRecipientAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is null || string.IsNullOrWhiteSpace(user.Email)
            ? null
            : new EmailRecipientContract(user.Email, user.DisplayName, user.AntiPhishingCode, user.TimeZone);
    }

    public async Task<bool> VerifyPasswordAsync(
        Guid userId,
        string password,
        CancellationToken cancellationToken = default
    )
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is not null && await userManager.CheckPasswordAsync(user, password);
    }

    public async Task<bool> IsEmailConfirmedAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        return user is not null && user.EmailConfirmed;
    }
}
