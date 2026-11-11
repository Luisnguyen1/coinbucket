using CoinBucket.Modules.Kyc.Application.Limits;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Profiles;

namespace CoinBucket.Modules.Kyc.UnitTests.Application;

public class KycLimitEvaluatorTests
{
    private static readonly IReadOnlyDictionary<(KycTier, KycLimitAction, KycLimitPeriod), decimal> Caps =
        new Dictionary<(KycTier, KycLimitAction, KycLimitPeriod), decimal>
        {
            // Mirrors the seeded defaults from the InitialKyc migration.
            [(KycTier.Tier0, KycLimitAction.Trade, KycLimitPeriod.Daily)] = 1_000m,
            [(KycTier.Tier0, KycLimitAction.Trade, KycLimitPeriod.Monthly)] = 10_000m,
            [(KycTier.Tier0, KycLimitAction.Withdraw, KycLimitPeriod.Daily)] = 0m,
            [(KycTier.Tier0, KycLimitAction.Withdraw, KycLimitPeriod.Monthly)] = 0m,
            [(KycTier.Tier1, KycLimitAction.Withdraw, KycLimitPeriod.Daily)] = 10_000m,
            [(KycTier.Tier1, KycLimitAction.Withdraw, KycLimitPeriod.Monthly)] = 50_000m,
            [(KycTier.Tier2, KycLimitAction.Trade, KycLimitPeriod.Daily)] = 1_000_000m,
            [(KycTier.Tier2, KycLimitAction.Trade, KycLimitPeriod.Monthly)] = 5_000_000m,
        };

    [Fact]
    public void Approved_profile_uses_its_tier_and_reports_remaining()
    {
        var result = KycLimitEvaluator.Evaluate(
            KycStatus.Approved,
            KycTier.Tier1,
            KycLimitAction.Withdraw,
            4_000m,
            Caps
        );

        result.Allowed.ShouldBeTrue();
        result.EffectiveTier.ShouldBe(KycTier.Tier1);
        result.RemainingUsd.ShouldBe(6_000m);
        result.Error.ShouldBeNull();
    }

    [Theory]
    [InlineData(KycStatus.None)]
    [InlineData(KycStatus.Pending)]
    [InlineData(KycStatus.InReview)]
    [InlineData(KycStatus.Rejected)]
    [InlineData(KycStatus.Expired)]
    public void Non_approved_profiles_fall_back_to_tier0(KycStatus status)
    {
        var result = KycLimitEvaluator.Evaluate(status, KycTier.Tier2, KycLimitAction.Trade, 100m, Caps);

        result.Allowed.ShouldBeTrue(); // 100 <= Tier0 daily 1000
        result.EffectiveTier.ShouldBe(KycTier.Tier0);
    }

    [Fact]
    public void Amount_above_daily_cap_is_denied_with_LimitExceeded()
    {
        var result = KycLimitEvaluator.Evaluate(
            KycStatus.Approved,
            KycTier.Tier1,
            KycLimitAction.Withdraw,
            10_000.01m,
            Caps
        );

        result.Allowed.ShouldBeFalse();
        result.Error.ShouldNotBeNull();
        result.Error.Code.ShouldBe("Kyc.LimitExceeded");
    }

    [Fact]
    public void Zero_cap_blocks_any_positive_amount()
    {
        var result = KycLimitEvaluator.Evaluate(KycStatus.Approved, KycTier.Tier0, KycLimitAction.Withdraw, 1m, Caps);

        result.Allowed.ShouldBeFalse();
        result.Error!.Code.ShouldBe("Kyc.LimitExceeded");
    }

    [Fact]
    public void Missing_cap_for_tier_action_is_unrestricted()
    {
        var result = KycLimitEvaluator.Evaluate(
            KycStatus.Approved,
            KycTier.Tier2,
            KycLimitAction.Deposit,
            1_000_000_000m,
            Caps
        );

        result.Allowed.ShouldBeTrue();
        result.RemainingUsd.ShouldBeNull();
    }

    [Fact]
    public void Amount_equal_to_cap_is_allowed()
    {
        var result = KycLimitEvaluator.Evaluate(
            KycStatus.Approved,
            KycTier.Tier1,
            KycLimitAction.Withdraw,
            10_000m,
            Caps
        );

        result.Allowed.ShouldBeTrue();
        result.RemainingUsd.ShouldBe(0m);
    }

    [Fact]
    public void Negative_amount_throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            KycLimitEvaluator.Evaluate(KycStatus.Approved, KycTier.Tier1, KycLimitAction.Trade, -1m, Caps)
        );
    }

    [Theory]
    [InlineData("trade", KycLimitAction.Trade)]
    [InlineData("DEPOSIT", KycLimitAction.Deposit)]
    [InlineData(" withdraw ", KycLimitAction.Withdraw)]
    public void ParseAction_is_case_insensitive(string input, KycLimitAction expected)
    {
        KycLimitEvaluator.ParseAction(input).ShouldBe(expected);
    }

    [Theory]
    [InlineData("transfer")]
    [InlineData("")]
    [InlineData(null)]
    public void ParseAction_rejects_unknown_actions(string? input)
    {
        KycLimitEvaluator.ParseAction(input!).ShouldBeNull();
    }
}
