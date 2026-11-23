using System.Globalization;

namespace CoinBucket.Modules.Trading.Domain;

/// <summary>
/// Conversion between <see cref="decimal"/> edge values and the scaled <see cref="long"/> units used inside the
/// engine (ADR-0005/ADR-0006: fixed-point per pair, exact arithmetic, no floating point). A scaled value of 1
/// with scale 8 represents 0.00000001. Conversions are exact or they fail — silent rounding is never allowed.
/// </summary>
public static class ScaledAmount
{
    /// <summary>Converts an exact decimal to scaled units. Returns false when the value would lose precision or overflow.</summary>
    public static bool TryToScaled(decimal value, int scale, out long scaled)
    {
        scaled = 0;
        if (scale is < 0 or > 18)
        {
            return false;
        }

        var factor = PowersOfTen[scale];
        var product = value * factor;
        var integral = decimal.Truncate(product);
        if (product != integral)
        {
            return false;
        }

        if (integral < long.MinValue || integral > long.MaxValue)
        {
            return false;
        }

        scaled = (long)integral;
        return true;
    }

    /// <summary>Throws on inexact values; use only after validation (programmer error otherwise).</summary>
    public static long ToScaled(decimal value, int scale) =>
        TryToScaled(value, scale, out var scaled)
            ? scaled
            : throw new ArgumentOutOfRangeException(
                nameof(value),
                value.ToString("G", CultureInfo.InvariantCulture),
                $"Value cannot be represented exactly with scale {scale}."
            );

    public static decimal ToDecimal(long scaled, int scale) => scaled / PowersOfTen[scale];

    public static bool IsMultipleOf(long value, long unit) => unit > 0 && value % unit == 0;

    /// <summary>Powers of ten for scales 0..18, precomputed as decimals (exact).</summary>
    internal static readonly decimal[] PowersOfTen =
    [
        1m,
        10m,
        100m,
        1_000m,
        10_000m,
        100_000m,
        1_000_000m,
        10_000_000m,
        100_000_000m,
        1_000_000_000m,
        10_000_000_000m,
        100_000_000_000m,
        1_000_000_000_000m,
        10_000_000_000_000m,
        100_000_000_000_000m,
        1_000_000_000_000_000m,
        10_000_000_000_000_000m,
        100_000_000_000_000_000m,
        1_000_000_000_000_000_000m,
    ];
}
