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
    public const int AntiPhishingCodeMinLength = 4;
    public const int AntiPhishingCodeMaxLength = 20;

    public string DisplayName { get; private set; } = string.Empty;

    public PreferredCurrency PreferredCurrency { get; private set; } = PreferredCurrency.Usd;

    public UiLanguage Language { get; private set; } = UiLanguage.Vi;

    public UiTheme Theme { get; private set; } = UiTheme.System;

    /// <summary>IANA time zone id, e.g. "Asia/Ho_Chi_Minh".</summary>
    public string TimeZone { get; private set; } = "UTC";

    /// <summary>
    /// TOTP shared secret for authenticator apps, stored encrypted (never in clear text). Null while
    /// 2FA has never been set up; the unconfirmed state is TwoFactorEnabled = false + non-null secret.
    /// </summary>
    public string? TwoFactorSecret { get; private set; }

    /// <summary>User-chosen anti-phishing code shown in every Identity email (SEC-004). Null when unset.</summary>
    public string? AntiPhishingCode { get; private set; }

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

    /// <summary>Stores a candidate TOTP secret (already encrypted by the caller) in the unconfirmed state.</summary>
    public void SetTwoFactorSecret(string encryptedSecret) => TwoFactorSecret = encryptedSecret;

    /// <summary>Confirms 2FA after a valid TOTP code was verified against the stored secret.</summary>
    public void EnableTwoFactor() => TwoFactorEnabled = true;

    /// <summary>Turns 2FA off and forgets the shared secret. Recovery codes are invalidated separately.</summary>
    public void DisableTwoFactor()
    {
        TwoFactorEnabled = false;
        TwoFactorSecret = null;
    }

    /// <summary>Sets or replaces the anti-phishing code (trimmed) rendered in every account email.</summary>
    public void SetAntiPhishingCode(string code, DateTimeOffset _now) => AntiPhishingCode = code.Trim();

    /// <summary>Clears the anti-phishing code (SEC-004).</summary>
    public void ClearAntiPhishingCode(DateTimeOffset _now) => AntiPhishingCode = null;

    /// <summary>
    /// Admin freeze (ADM-002): sets the lockout end far in the future so sign-in is blocked until an
    /// explicit unfreeze. Existing sessions are revoked separately by the calling use case.
    /// </summary>
    public void Freeze(DateTimeOffset until) => LockoutEnd = until;

    /// <summary>Lifts an admin freeze (or any residual lockout) so the account can sign in again.</summary>
    public void Unfreeze() => LockoutEnd = null;
}
