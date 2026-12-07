using CoinBucket.Modules.Kyc.Application.Limits;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;

namespace CoinBucket.Modules.Kyc.UnitTests.Application;

public class KycLimitEvaluatorTests
{
    [Fact]
    public void Approved_tier_with_room_is_allowed_and_reports_the_smallest_remaining()
    {
        var result = KycLimitEvaluator.Evaluate(
            Tier.Tier1,
            LimitOperation.Withdrawal,
            4_000m,
            dailyLimit: 5_000m,
            monthlyLimit: 50_000m,
            dailyUsed: 0m,
            monthlyUsed: 1_000m
        );

        result.Allowed.ShouldBeTrue();
        result.RemainingUsd.ShouldBe(5_000m);
        result.Error.ShouldBeNull();
    }

    [Fact]
    public void Usage_is_subtracted_before_the_cap_check()
    {
        var result = KycLimitEvaluator.Evaluate(
            Tier.Tier1,
            LimitOperation.Trade,
            2_000m,
            dailyLimit: 5_000m,
            monthlyLimit: 50_000m,
            dailyUsed: 3_500m,
            monthlyUsed: 3_500m
        );

        result.Allowed.ShouldBeFalse();
        result.Error!.Code.ShouldBe("Kyc.LimitExceeded");
    }

    [Fact]
    public void Zero_cap_is_tier_insufficient()
    {
        var result = KycLimitEvaluator.Evaluate(
            Tier.Tier0,
            LimitOperation.Withdrawal,
            1m,
            dailyLimit: 0m,
            monthlyLimit: 0m,
            dailyUsed: 0m,
            monthlyUsed: 0m
        );

        result.Allowed.ShouldBeFalse();
        result.Error!.Code.ShouldBe("Kyc.TierInsufficient");
    }

    [Fact]
    public void Null_cap_means_unlimited()
    {
        var result = KycLimitEvaluator.Evaluate(
            Tier.Tier2,
            LimitOperation.Deposit,
            1_000_000_000m,
            dailyLimit: null,
            monthlyLimit: null,
            dailyUsed: 0m,
            monthlyUsed: 0m
        );

        result.Allowed.ShouldBeTrue();
        result.RemainingUsd.ShouldBeNull();
    }

    [Fact]
    public void Monthly_cap_can_be_the_binding_constraint()
    {
        var result = KycLimitEvaluator.Evaluate(
            Tier.Tier1,
            LimitOperation.Deposit,
            9_000m,
            dailyLimit: 10_000m,
            monthlyLimit: 20_000m,
            dailyUsed: 0m,
            monthlyUsed: 15_000m
        );

        result.Allowed.ShouldBeFalse();
        result.Error!.Description.ShouldContain("monthly");
    }

    [Fact]
    public void Negative_amount_is_rejected()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            KycLimitEvaluator.Evaluate(
                Tier.Tier1,
                LimitOperation.Trade,
                -1m,
                dailyLimit: 1m,
                monthlyLimit: 1m,
                dailyUsed: 0m,
                monthlyUsed: 0m
            )
        );
    }

    [Theory]
    [InlineData("trade", LimitOperation.Trade)]
    [InlineData("DEPOSIT", LimitOperation.Deposit)]
    [InlineData(" withdraw ", LimitOperation.Withdrawal)]
    [InlineData("Withdrawal", LimitOperation.Withdrawal)]
    public void ParseOperation_is_case_insensitive(string input, LimitOperation expected)
    {
        KycLimitEvaluator.ParseOperation(input).ShouldBe(expected);
    }

    [Theory]
    [InlineData("transfer")]
    [InlineData("")]
    [InlineData(null)]
    public void ParseOperation_rejects_unknown_values(string? input)
    {
        KycLimitEvaluator.ParseOperation(input).ShouldBeNull();
    }

    [Theory]
    [InlineData("daily", LimitPeriod.Daily)]
    [InlineData("MONTHLY", LimitPeriod.Monthly)]
    public void ParsePeriod_is_case_insensitive(string input, LimitPeriod expected)
    {
        KycLimitEvaluator.ParsePeriod(input).ShouldBe(expected);
    }

    [Fact]
    public void ParsePeriod_rejects_unknown_values()
    {
        KycLimitEvaluator.ParsePeriod("yearly").ShouldBeNull();
    }
}
