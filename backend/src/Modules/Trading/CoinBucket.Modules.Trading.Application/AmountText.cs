using System.Globalization;

namespace CoinBucket.Modules.Trading.Application;

/// <summary>
/// Money/amount string conversion per ADR-0005: trading APIs serialize amounts as exact invariant strings
/// (never JSON numbers, never locale formats). Parsing accepts any exact decimal form; formatting drops
/// insignificant trailing zeros.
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

    /// <summary>True when <paramref name="value"/> is an exact multiple of <paramref name="unit"/> (tick/step filter).</summary>
    public static bool IsMultipleOf(decimal value, decimal unit)
    {
        if (unit <= 0m)
        {
            return false;
        }

        var quotient = value / unit;
        return quotient == decimal.Truncate(quotient);
    }

    /// <summary>
    /// Rounds UP to <paramref name="precision"/> decimals (ADR-0005: reservations and fees never round down).
    /// Locks and releases must be representable in the ledger asset's precision or the ledger rejects them.
    /// </summary>
    public static decimal RoundUp(decimal value, int precision)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(precision);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(precision, 18);
        var factor = 1m;
        for (var i = 0; i < precision; i++)
        {
            factor *= 10m;
        }

        return Math.Ceiling(value * factor) / factor;
    }
}
