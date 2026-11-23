using System.Text.RegularExpressions;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>Fiat currency used to display prices across the app (ACC-006 / LST-007).</summary>
public enum PreferredCurrency
{
    Usd = 0,
    Vnd = 1,
    Eur = 2,
}

/// <summary>Interface language. CoinBucket is Vietnamese-first, so <see cref="Vi"/> is the default.</summary>
public enum UiLanguage
{
    Vi = 0,
    En = 1,
}

/// <summary>UI theme preference; the actual colors are resolved client-side from the chosen mode.</summary>
public enum UiTheme
{
    System = 0,
    Light = 1,
    Dark = 2,
}

/// <summary>Validation rules for profile preference values (ACC-006).</summary>
public static class PreferencesRules
{
    /// <summary>Maximum length of an IANA time zone identifier (longest real ids are ~32 chars).</summary>
    public const int TimeZoneMaxLength = 64;

    private static readonly Regex TimeZonePattern = new(
        @"^[A-Za-z0-9_+\-]+(/[A-Za-z0-9_+\-]+){0,2}$",
        RegexOptions.Compiled
    );

    /// <summary>
    /// Validates an IANA time zone id syntactically (e.g. "Asia/Ho_Chi_Minh"). It is not checked against
    /// the IANA database because the API runs with invariant globalization (no ICU time zone data).
    /// </summary>
    public static bool IsValidTimeZone(string timeZone) =>
        !string.IsNullOrWhiteSpace(timeZone)
        && timeZone.Length <= TimeZoneMaxLength
        && TimeZonePattern.IsMatch(timeZone);
}
