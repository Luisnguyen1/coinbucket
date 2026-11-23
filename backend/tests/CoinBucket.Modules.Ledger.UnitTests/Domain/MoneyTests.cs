using CoinBucket.Modules.Ledger.Domain.Money;
using FsCheck;
using FsCheck.Fluent;

namespace CoinBucket.Modules.Ledger.UnitTests.Domain;

public class MoneyTests
{
    private const string Btc = "BTC";

    // Property-based tests (LED-006): FsCheck generates hundreds of random amounts per run and the
    // invariant is asserted on every sample. A dedicated decimal generator keeps values inside
    // numeric(38,18) territory (ADR-0005 boundary note).
    private static readonly Gen<decimal> AmountGen =
        from negative in Gen.Elements(false, true)
        from units in Gen.Choose(0, 10_000_000)
        from nanos in Gen.Choose(0, 999_999_999)
        let value = units + nanos / 1_000_000_000m
        select negative ? -value : value;

    private static IEnumerable<decimal> SampleAmounts(int count) => AmountGen.Sample(count);

    private static IEnumerable<int> SamplePrecisions(int count) => Gen.Choose(0, 18).Sample(count);

    [Fact]
    public void RoundCredit_truncates_extra_decimals_down()
    {
        var money = new Money(1.0000000123456789m, Btc, 8);

        money.RoundCredit().Amount.ShouldBe(1.00000001m);
    }

    [Fact]
    public void RoundCredit_truncates_negative_amounts_towards_zero()
    {
        var money = new Money(-1.0000000123456789m, Btc, 8);

        // Negative credit-rounding truncates towards zero: the user never owes more than entitled.
        money.RoundCredit().Amount.ShouldBe(-1.00000001m);
    }

    [Fact]
    public void RoundDebit_rounds_away_from_zero()
    {
        // The 9th decimal (9) forces a bump to the next step at precision 8.
        var money = new Money(1.0000000193456789m, Btc, 8);

        money.RoundDebit().Amount.ShouldBe(1.00000002m);

        money.Negate().RoundDebit().Amount.ShouldBe(-1.00000002m);
    }

    [Fact]
    public void RoundCredit_normalizes_negative_zero()
    {
        var money = new Money(-0.000000001m, Btc, 8).RoundCredit();

        money.Amount.ShouldBe(0m);
        money.IsZero.ShouldBeTrue();
    }

    [Fact]
    public void ExceedsPrecision_detects_amounts_beyond_the_asset_scale()
    {
        new Money(0.123456789m, Btc, 8).ExceedsPrecision().ShouldBeTrue();
        new Money(0.12345678m, Btc, 8).ExceedsPrecision().ShouldBeFalse();
        new Money(0.5m, "USDT", 6).ExceedsPrecision().ShouldBeFalse();
    }

    [Fact]
    public void Add_Subtract_of_same_asset_keeps_amount_exact()
    {
        var a = new Money(0.12345678m, Btc, 8);
        var b = new Money(0.87654321m, Btc, 8);

        a.Add(b).Amount.ShouldBe(0.99999999m);
        b.Subtract(a).Amount.ShouldBe(0.75308643m);
    }

    [Fact]
    public void Add_of_different_assets_throws()
    {
        var a = new Money(1m, Btc, 8);
        var b = new Money(1m, "ETH", 8);

        Should.Throw<InvalidOperationException>(() => a.Add(b));
    }

    [Fact]
    public void Property_negation_cancels_exactly_for_every_generated_amount()
    {
        foreach (var amount in SampleAmounts(500))
        {
            var money = new Money(amount, Btc, 8).RoundCredit();

            var sum = money.Add(money.Negate());

            sum.Amount.ShouldBe(0m, $"negation of {amount} did not cancel");
            sum.IsZero.ShouldBeTrue();
        }
    }

    [Fact]
    public void Property_rounded_money_never_exceeds_the_asset_precision()
    {
        var amounts = SampleAmounts(250).ToArray();
        var precisions = SamplePrecisions(25).ToArray();

        for (var i = 0; i < amounts.Length; i++)
        {
            var precision = precisions[i % precisions.Length];
            var amount = amounts[i];

            var credit = new Money(amount, Btc, precision).RoundCredit();
            decimal.Round(credit.Amount, precision)
                .ShouldBe(credit.Amount, $"credit {credit.Amount} exceeds precision {precision}");

            var debit = new Money(amount, Btc, precision).RoundDebit();
            decimal.Round(debit.Amount, precision)
                .ShouldBe(debit.Amount, $"debit {debit.Amount} exceeds precision {precision}");
        }
    }

    [Fact]
    public void Property_credit_rounding_never_increases_the_amount()
    {
        foreach (var amount in SampleAmounts(500))
        {
            var money = new Money(amount, Btc, 8).RoundCredit();

            Math.Abs(money.Amount).ShouldBeLessThanOrEqualTo(Math.Abs(amount));
        }
    }

    [Fact]
    public void Property_debit_rounding_never_decreases_the_magnitude()
    {
        foreach (var amount in SampleAmounts(500))
        {
            var money = new Money(amount, Btc, 8).RoundDebit();

            Math.Abs(money.Amount).ShouldBeGreaterThanOrEqualTo(Math.Abs(amount));
        }
    }
}
