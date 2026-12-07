using CoinBucket.Modules.Kyc.Application.Limits;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Reviews;
using FluentValidation.TestHelper;

namespace CoinBucket.Modules.Kyc.UnitTests.Application;

public class SubmitKycValidatorTests
{
    private readonly SubmitKycValidator _validator = new();

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Accepts_tiers_1_and_2(int tier)
    {
        var result = _validator.TestValidate(new SubmitKycCommand(Guid.NewGuid(), tier));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(-1)]
    public void Rejects_other_tiers(int tier)
    {
        var result = _validator.TestValidate(new SubmitKycCommand(Guid.NewGuid(), tier));
        result.ShouldHaveValidationErrorFor(c => c.Tier);
    }
}

public class DecideKycReviewValidatorTests
{
    private readonly DecideKycReviewValidator _validator = new();

    [Fact]
    public void Approve_without_reason_is_valid()
    {
        var result = _validator.TestValidate(
            new DecideKycReviewCommand(Guid.NewGuid(), Guid.NewGuid(), "approve", null)
        );
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Reject_requires_a_reason()
    {
        var result = _validator.TestValidate(
            new DecideKycReviewCommand(Guid.NewGuid(), Guid.NewGuid(), "reject", null)
        );
        result.ShouldHaveValidationErrorFor(c => c.Reason);
    }

    [Theory]
    [InlineData("Approve")]
    [InlineData("delete")]
    public void Rejects_unknown_decisions(string decision)
    {
        var result = _validator.TestValidate(
            new DecideKycReviewCommand(Guid.NewGuid(), Guid.NewGuid(), decision, "note")
        );
        result.ShouldHaveValidationErrorFor(c => c.Decision);
    }
}

public class GetKycReviewQueueValidatorTests
{
    private readonly GetKycReviewQueueValidator _validator = new();

    [Theory]
    [InlineData("open")]
    [InlineData("approved")]
    [InlineData(null)]
    public void Accepts_known_statuses(string? status)
    {
        var result = _validator.TestValidate(new GetKycReviewQueueQuery(status));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Rejects_unknown_status()
    {
        var result = _validator.TestValidate(new GetKycReviewQueueQuery("everything"));
        result.ShouldHaveValidationErrorFor(q => q.Status);
    }
}

public class UpdateTierLimitsValidatorTests
{
    private readonly UpdateTierLimitsValidator _validator = new();

    [Fact]
    public void Accepts_valid_items_and_a_reason()
    {
        var command = new UpdateTierLimitsCommand(
            Guid.NewGuid(),
            [new TierLimitItem("Tier1", "Withdrawal", "Daily", "20000")],
            "Quarterly compliance review"
        );

        var result = _validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Accepts_null_amount_as_unlimited()
    {
        var command = new UpdateTierLimitsCommand(
            Guid.NewGuid(),
            [new TierLimitItem("Tier2", "Trade", "Monthly", null)],
            "Unlimited monthly trade"
        );

        var result = _validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Rejects_empty_item_list()
    {
        var command = new UpdateTierLimitsCommand(Guid.NewGuid(), [], "reason text");

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(c => c.Limits);
    }

    [Fact]
    public void Requires_a_reason()
    {
        var command = new UpdateTierLimitsCommand(
            Guid.NewGuid(),
            [new TierLimitItem("Tier1", "Trade", "Daily", "1")],
            ""
        );

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(c => c.Reason);
    }

    [Fact]
    public void Rejects_unknown_operation_period_tier_or_negative_amount()
    {
        var command = new UpdateTierLimitsCommand(
            Guid.NewGuid(),
            [
                new TierLimitItem("Tier1", "Transfer", "Daily", "1"),
                new TierLimitItem("Tier1", "Trade", "Yearly", "1"),
                new TierLimitItem("Tier9", "Trade", "Daily", "1"),
                new TierLimitItem("Tier1", "Trade", "Daily", "-1"),
            ],
            "reason text"
        );

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor("Limits[0].Operation");
        result.ShouldHaveValidationErrorFor("Limits[1].Period");
        result.ShouldHaveValidationErrorFor("Limits[2].Tier");
        result.ShouldHaveValidationErrorFor("Limits[3].MaxAmountUsd");
    }
}
