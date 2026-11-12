using CoinBucket.Modules.Market.Application.Alerts;
using FluentValidation;
using FluentValidation.TestHelper;

namespace CoinBucket.Modules.Market.UnitTests.Application;

public class PriceAlertValidatorTests
{
    private readonly CreatePriceAlertValidator _validator = new();

    private static CreatePriceAlertCommand Command(
        string kind = "above",
        decimal? value = 100m,
        decimal? percent = null
    ) => new(Guid.NewGuid(), "bitcoin", kind, value, percent);

    [Fact]
    public void Valid_above_alert_passes()
    {
        var result = _validator.TestValidate(Command(value: 65_000m));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Valid_percent_alert_passes()
    {
        var result = _validator.TestValidate(Command(kind: "percentUp", value: null, percent: 5m));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("above", 100.0, 5.0)] // threshold kind with a percent too
    [InlineData("percentUp", -1.0, -1.0)] // percent kind without a percent
    [InlineData("below", -1.0, -1.0)] // threshold kind without a value
    public void Mismatched_kind_and_threshold_fields_fail(string kind, double value, double percent)
    {
        var command = Command(kind, value < 0 ? null : (decimal)value, percent < 0 ? null : (decimal)percent);
        var result = _validator.TestValidate(command);
        result.ShouldHaveValidationErrorFor("Kind");
    }

    [Theory]
    [InlineData("sideways")]
    [InlineData("")]
    public void Unknown_kind_fails(string kind)
    {
        var result = _validator.TestValidate(Command(kind, 100m, null));
        result.ShouldHaveValidationErrorFor(c => c.Kind);
    }

    [Fact]
    public void Non_positive_value_or_percent_fails()
    {
        _validator.TestValidate(Command(value: 0m)).ShouldHaveValidationErrorFor(c => c.Value);
        _validator
            .TestValidate(Command(kind: "percentDown", value: null, percent: -1m))
            .ShouldHaveValidationErrorFor(c => c.Percent);
    }

    [Fact]
    public void Empty_slug_fails()
    {
        var command = Command() with { Slug = "" };
        _validator.TestValidate(command).ShouldHaveValidationErrorFor(c => c.Slug);
    }
}
