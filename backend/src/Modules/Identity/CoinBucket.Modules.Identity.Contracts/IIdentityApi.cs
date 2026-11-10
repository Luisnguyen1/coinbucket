namespace CoinBucket.Modules.Identity.Contracts;

/// <summary>Preferences other modules need, for example Notifications formatting emails in the user's time zone.</summary>
public sealed record UserPreferencesContract(string Currency, string Theme, string TimeZone);

/// <summary>
/// In-process API other modules use to read identity data. Never reach into Identity's tables directly.
/// </summary>
public interface IIdentityApi
{
    /// <summary>Stored preferences of a user, or null when the user does not exist.</summary>
    Task<UserPreferencesContract?> GetUserPreferencesAsync(Guid userId, CancellationToken cancellationToken = default);
}
