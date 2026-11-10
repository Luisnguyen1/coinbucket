using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Identity.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Identity.Infrastructure;

/// <summary>Read-only façade over the Identity schema for other modules.</summary>
internal sealed class IdentityApi(IdentityModuleDbContext db) : IIdentityApi
{
    public async Task<UserPreferencesContract?> GetUserPreferencesAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var preferences = await db
            .Users.AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new
            {
                user.Preferences.Currency,
                user.Preferences.Theme,
                user.Preferences.TimeZone,
            })
            .FirstOrDefaultAsync(cancellationToken);

        return preferences is null
            ? null
            : new UserPreferencesContract(
                preferences.Currency,
                UserPreferences.ToWireValue(preferences.Theme),
                preferences.TimeZone
            );
    }
}
