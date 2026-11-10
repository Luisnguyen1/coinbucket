using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Account;

/// <summary>Preferences exactly as stored; wire values are lowercase (e.g. <c>theme: "dark"</c>).</summary>
public sealed record UserPreferencesDto(string Currency, string Theme, string TimeZone)
{
    public static UserPreferencesDto From(UserPreferences preferences) =>
        new(preferences.Currency, UserPreferences.ToWireValue(preferences.Theme), preferences.TimeZone);
}

/// <summary>The current account, including preferences. Returned by the profile endpoints.</summary>
public sealed record ProfileDto(
    Guid Id,
    string Email,
    string DisplayName,
    bool EmailVerified,
    DateTimeOffset CreatedAt,
    UserPreferencesDto Preferences
)
{
    public static ProfileDto From(User user) =>
        new(
            user.Id,
            user.Email!,
            user.DisplayName,
            user.EmailConfirmed,
            user.CreatedAt,
            UserPreferencesDto.From(user.Preferences)
        );
}
