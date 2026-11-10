namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>Colour theme the UI should use. Stored as a lowercase string in the database.</summary>
public enum Theme
{
    System,
    Light,
    Dark,
}

/// <summary>
/// Server-side user preferences so every device sees the same currency, theme and time zone
/// right after signing in. Values are limited to what the UI can render.
/// </summary>
public sealed class UserPreferences
{
    public const string DefaultCurrency = "USD";
    public const string DefaultTimeZone = "UTC";

    /// <summary>Currencies the product supports today. Keep in sync with the market module (LST-007).</summary>
    public static readonly IReadOnlyList<string> SupportedCurrencies = ["USD", "VND", "EUR"];

    // Required by EF Core when it materialises the owned type.
    private UserPreferences() { }

    public string Currency { get; private set; } = DefaultCurrency;

    public Theme Theme { get; private set; } = Theme.System;

    public string TimeZone { get; private set; } = DefaultTimeZone;

    public static UserPreferences Default => new();

    public static UserPreferences Create(string currency, Theme theme, string timeZone)
    {
        var normalizedCurrency = NormalizeCurrency(currency);
        if (!IsSupportedCurrency(normalizedCurrency))
        {
            throw new ArgumentOutOfRangeException(nameof(currency), currency, "Unsupported currency.");
        }

        var normalizedTimeZone = timeZone?.Trim();
        if (string.IsNullOrEmpty(normalizedTimeZone) || !IsKnownTimeZone(normalizedTimeZone))
        {
            throw new ArgumentOutOfRangeException(nameof(timeZone), timeZone, "Unknown time zone.");
        }

        return new UserPreferences
        {
            Currency = normalizedCurrency,
            Theme = theme,
            TimeZone = normalizedTimeZone,
        };
    }

    public static string NormalizeCurrency(string? currency) => currency?.Trim().ToUpperInvariant() ?? string.Empty;

    public static bool IsSupportedCurrency(string? currency) =>
        currency is not null && SupportedCurrencies.Contains(currency, StringComparer.Ordinal);

    public static bool IsKnownTimeZone(string? timeZone) =>
        !string.IsNullOrWhiteSpace(timeZone) && TimeZoneInfo.TryFindSystemTimeZoneById(timeZone.Trim(), out _);

    public static bool TryParseTheme(string? value, out Theme theme)
    {
        theme = Theme.System;
        return value is not null && Enum.TryParse(value.Trim(), ignoreCase: true, out theme) && Enum.IsDefined(theme);
    }

    public static string ToWireValue(Theme theme) => theme.ToString().ToLowerInvariant();
}
