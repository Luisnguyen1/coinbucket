namespace CoinBucket.Modules.Ledger.Domain.Money;

/// <summary>Direction-aware rounding per ADR-0005: credits round DOWN (never over-credit), debits round UP (never under-charge).</summary>
public enum MoneyRounding
{
    /// <summary>Truncate towards zero: the user never receives more than entitled.</summary>
    Credit = 0,

    /// <summary>Round away from zero: the user is never charged less than owed.</summary>
    Debit = 1,
}

/// <summary>
/// An amount paired with an asset code and the asset's precision (ADR-0005). All ledger arithmetic
/// goes through this value object so rounding is explicit: <see cref="RoundCredit"/> truncates,
/// <see cref="RoundDebit"/> rounds away from zero. Amounts are plain <c>decimal</c> (never double).
/// </summary>
public readonly record struct Money(decimal Amount, string AssetCode, int Precision)
{
    public static Money Zero(string assetCode, int precision) => new(0m, assetCode, precision);

    public bool IsZero => Amount == 0m;

    public bool IsPositive => Amount > 0m;

    public bool IsNegative => Amount < 0m;

    /// <summary>Exact negation — a reversal cancels its original to the last decimal.</summary>
    public Money Negate() => this with { Amount = -Amount };

    /// <summary>Absolute value (for display/validation of magnitudes).</summary>
    public Money Abs() => this with { Amount = Math.Abs(Amount) };

    /// <summary>Adds two monies of the same asset; result keeps the asset's precision unrounded.</summary>
    public Money Add(Money other) => Combine(other, static (a, b) => a + b);

    /// <summary>Subtracts <paramref name="other"/> from this money of the same asset.</summary>
    public Money Subtract(Money other) => Combine(other, static (a, b) => a - b);

    private Money Combine(Money other, Func<decimal, decimal, decimal> operation)
    {
        if (AssetCode != other.AssetCode)
        {
            throw new InvalidOperationException($"Cannot combine different assets: {AssetCode} and {other.AssetCode}.");
        }

        return this with
        {
            Amount = operation(Amount, other.Amount),
        };
    }

    /// <summary>
    /// Rounds for an amount credited to a user: round DOWN at the asset's precision, so a user is
    /// never credited more than they are owed. -0m is normalized to 0m.
    /// </summary>
    public Money RoundCredit() =>
        this with
        {
            Amount = Normalize(decimal.Round(Amount, Precision, MidpointRounding.ToZero)),
        };

    /// <summary>
    /// Rounds for an amount debited from a user: rounds UP (ceiling at the asset's precision), so a
    /// user is never debited less than owed. -0m is normalized to 0m.
    /// </summary>
    public Money RoundDebit()
    {
        if (Amount == 0m)
        {
            return this;
        }

        // Truncate at the precision, then bump one step (10^-precision) whenever that lost value —
        // overflow-safe compared to multiplying by 10^precision.
        var step = Step();
        var value = decimal.Round(Amount, Precision, MidpointRounding.ToZero);
        if (Amount > 0m && value < Amount)
        {
            value += step;
        }
        else if (Amount < 0m && value > Amount)
        {
            value -= step;
        }

        return this with
        {
            Amount = Normalize(value),
        };
    }

    /// <summary>The smallest representable step at the asset's precision (10^-precision).</summary>
    private decimal Step()
    {
        var step = 1m;
        for (var i = 0; i < Precision; i++)
        {
            step /= 10m;
        }

        return step;
    }

    /// <summary>Applies the ADR-0005 rounding for the given direction.</summary>
    public Money Round(MoneyRounding rounding) => rounding == MoneyRounding.Credit ? RoundCredit() : RoundDebit();

    /// <summary>True when the amount has more decimals than the asset allows and would need rounding.</summary>
    public bool ExceedsPrecision() => decimal.Round(Amount, Precision, MidpointRounding.ToZero) != Amount;

    private static decimal Normalize(decimal value) => value == 0m ? 0m : value;

    public override string ToString() => $"{Amount:0.##############################} {AssetCode}";
}
