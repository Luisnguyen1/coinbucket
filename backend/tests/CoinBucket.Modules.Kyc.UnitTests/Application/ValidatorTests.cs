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

public class UpdateKycLimitsValidatorTests
{
    private readonly UpdateKycLimitsValidator _validator = new();

    [Fact]
    public void Accepts_valid_items()
    {
        var command = new UpdateKycLimitsCommand(Guid.NewGuid(), [new KycLimitItem(1, "withdraw", "daily", 20_000m)]);

        var result = _validator.TestValidate(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Rejects_empty_item_list()
    {
        var command = new UpdateKycLimitsCommand(Guid.NewGuid(), []);

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor(c => c.Items);
    }

    [Fact]
    public void Rejects_unknown_action_or_period_or_negative_amount()
    {
        var command = new UpdateKycLimitsCommand(
            Guid.NewGuid(),
            [
                new KycLimitItem(1, "transfer", "daily", 1m),
                new KycLimitItem(1, "trade", "yearly", 1m),
                new KycLimitItem(1, "trade", "daily", -1m),
            ]
        );

        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor("Items[0].Action");
        result.ShouldHaveValidationErrorFor("Items[1].Period");
        result.ShouldHaveValidationErrorFor("Items[2].LimitUsd");
    }
}
