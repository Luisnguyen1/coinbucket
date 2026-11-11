using CoinBucket.Modules.Ledger.Application.Admin;
using CoinBucket.Modules.Ledger.Domain.Adjustments;

namespace CoinBucket.Modules.Ledger.UnitTests.Application;

public class CreateAdjustmentValidatorTests
{
    private readonly CreateAdjustmentValidator _validator = new();

    private static CreateAdjustmentCommand ValidCommand(string? assetCode = null, string? amount = null) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            assetCode ?? "BTC",
            amount ?? "10.5",
            "compensation for incident INC-1",
            "TCK-42"
        );

    [Fact]
    public void Valid_command_passes()
    {
        _validator.Validate(ValidCommand()).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("btc")]
    [InlineData("")]
    [InlineData("TOOLONGASSET")]
    [InlineData("BT!")]
    public void Invalid_asset_codes_are_rejected(string assetCode)
    {
        _validator.Validate(ValidCommand(assetCode)).Errors.ShouldContain(e => e.PropertyName == "AssetCode");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.0")]
    [InlineData("abc")]
    [InlineData("")]
    public void Zero_or_unparseable_amounts_are_rejected(string amount)
    {
        _validator.Validate(ValidCommand(amount: amount)).Errors.ShouldContain(e => e.PropertyName == "Amount");
    }

    [Fact]
    public void Amount_with_more_than_18_decimals_is_rejected()
    {
        _validator
            .Validate(ValidCommand(amount: "0.1234567890123456789"))
            .Errors.ShouldContain(e => e.PropertyName == "Amount");
    }

    [Fact]
    public void Negative_amounts_are_valid_debits()
    {
        _validator.Validate(ValidCommand(amount: "-25")).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Empty_reason_or_ticket_is_rejected()
    {
        var command = ValidCommand() with { Reason = "", TicketRef = "" };

        var result = _validator.Validate(command);

        result.Errors.ShouldContain(e => e.PropertyName == "Reason");
        result.Errors.ShouldContain(e => e.PropertyName == "TicketRef");
    }
}

public class GetAdjustmentsValidatorTests
{
    private readonly GetAdjustmentsValidator _validator = new();

    [Fact]
    public void Known_statuses_pass_and_unknown_are_rejected()
    {
        _validator.Validate(new GetAdjustmentsQuery("pending", 1, 20)).IsValid.ShouldBeTrue();
        _validator.Validate(new GetAdjustmentsQuery(null, 1, 20)).IsValid.ShouldBeTrue();

        _validator
            .Validate(new GetAdjustmentsQuery("bogus", 1, 20))
            .Errors.ShouldContain(e => e.PropertyName == "Status");
    }

    [Fact]
    public void Paging_bounds_are_enforced()
    {
        var result = _validator.Validate(new GetAdjustmentsQuery(null, 0, 500));

        result.Errors.ShouldContain(e => e.PropertyName == "Page");
        result.Errors.ShouldContain(e => e.PropertyName == "PageSize");
    }
}
