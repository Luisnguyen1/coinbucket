using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// A CoinBucket account. Built on ASP.NET Core Identity so we get password hashing, lockout,
/// email confirmation and TOTP two-factor support (Phase 2) without rolling our own crypto.
/// </summary>
public sealed class User : IdentityUser<Guid>
{
    // Required by EF Core.
    private User() { }

    public string DisplayName { get; private set; } = string.Empty;

    public UserPreferences Preferences { get; private set; } = UserPreferences.Default;

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Last time the profile or the preferences changed.</summary>
    public DateTimeOffset UpdatedAt { get; private set; }

    public static User Create(string email, string displayName, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Email = email,
            UserName = email,
            DisplayName = displayName,
            Preferences = UserPreferences.Default,
            CreatedAt = now,
            UpdatedAt = now,
        };

    /// <summary>
    /// Account created from an external provider. The provider already verified the email address,
    /// so the account is confirmed and has no password.
    /// </summary>
    public static User CreateExternal(string email, string displayName, DateTimeOffset now)
    {
        var user = Create(email, displayName, now);
        user.EmailConfirmed = true;
        return user;
    }

    /// <summary>Renames the account. The caller validates and trims the display name.</summary>
    public void UpdateProfile(string displayName, DateTimeOffset now)
    {
        DisplayName = displayName;
        UpdatedAt = now;
    }

    /// <summary>Replaces the stored preferences. The caller validates the values.</summary>
    public void UpdatePreferences(UserPreferences preferences, DateTimeOffset now)
    {
        Preferences = preferences;
        UpdatedAt = now;
    }
}
