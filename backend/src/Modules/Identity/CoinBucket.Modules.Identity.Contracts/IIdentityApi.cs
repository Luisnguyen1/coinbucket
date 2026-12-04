namespace CoinBucket.Modules.Identity.Contracts;

/// <summary>
/// A user's personalization preferences for cross-module reads. Values use the lowercase invariant
/// API form: PreferredCurrency "usd"/"vnd"/"eur", Language "vi"/"en", Theme "system"/"light"/"dark".
/// </summary>
public sealed record UserPreferencesDto(string PreferredCurrency, string Language, string Theme, string TimeZone);

/// <summary>Recipient details for transactional emails (NTF/SEC-004).</summary>
public sealed record EmailRecipientContract(string Email, string DisplayName, string? AntiPhishingCode, string TimeZone);

/// <summary>
/// In-process API other modules use to read Identity data (e.g. Market personalizing the display
/// currency for a signed-in user). Never reach into Identity's tables directly.
/// </summary>
public interface IIdentityApi
{
    /// <summary>The user's preferences, or null when the user does not exist.</summary>
    Task<UserPreferencesDto?> GetUserPreferencesAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Recipient info for transactional emails, or null when the user does not exist.</summary>
    Task<EmailRecipientContract?> GetEmailRecipientAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Verifies a password against the stored hash. False for unknown users or invalid passwords.</summary>
    Task<bool> VerifyPasswordAsync(Guid userId, string password, CancellationToken cancellationToken = default);

    /// <summary>True when the user exists and has confirmed their email.</summary>
    Task<bool> IsEmailConfirmedAsync(Guid userId, CancellationToken cancellationToken = default);
}
