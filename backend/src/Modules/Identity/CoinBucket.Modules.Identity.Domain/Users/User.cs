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

    public const int DisplayNameMaxLength = 64;

    public string DisplayName { get; private set; } = string.Empty;

    public PreferredCurrency PreferredCurrency { get; private set; } = PreferredCurrency.Usd;

    public UiLanguage Language { get; private set; } = UiLanguage.Vi;

    public UiTheme Theme { get; private set; } = UiTheme.System;

    /// <summary>IANA time zone id, e.g. "Asia/Ho_Chi_Minh".</summary>
    public string TimeZone { get; private set; } = "UTC";

    public DateTimeOffset CreatedAt { get; private set; }

    public static User Create(string email, string displayName, DateTimeOffset now) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Email = email,
            UserName = email,
            DisplayName = displayName,
            CreatedAt = now,
        };

    /// <summary>Replaces display name and preferences in one step. Callers validate inputs first.</summary>
    public void UpdateProfile(
        string displayName,
        PreferredCurrency preferredCurrency,
        UiLanguage language,
        UiTheme theme,
        string timeZone
    )
    {
        DisplayName = displayName;
        PreferredCurrency = preferredCurrency;
        Language = language;
        Theme = theme;
        TimeZone = timeZone;
    }
}
