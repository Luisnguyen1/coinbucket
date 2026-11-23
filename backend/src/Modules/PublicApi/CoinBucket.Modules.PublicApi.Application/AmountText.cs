using System.Globalization;

namespace CoinBucket.Modules.PublicApi.Application;

/// <summary>
/// Money/amount string conversion per ADR-0005: trading APIs serialize amounts as exact invariant strings
/// (never JSON numbers, never locale formats). Same rules as the Trading module's converter — kept local so
/// the public API stays Contracts-only.
/// </summary>
public static class AmountText
{
    public static bool TryParse(string? text, out decimal value)
    {
        value = 0m;
        // AllowDecimalPoint only: no sign, exponent or thousands separators — wire amounts are plain,
        // non-negative decimal strings ("0.00012345").
        return !string.IsNullOrWhiteSpace(text)
            && decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
            && value >= 0m;
    }

    public static decimal Parse(string? text, string field)
    {
        if (!TryParse(text, out var value))
        {
            throw new FormatException($"Field '{field}' is not a valid decimal amount: '{text}'.");
        }

        return value;
    }

    public static string Format(decimal value)
    {
        var text = value.ToString("0.############################", CultureInfo.InvariantCulture);
        return text.Length == 0 ? "0" : text;
    }
}
