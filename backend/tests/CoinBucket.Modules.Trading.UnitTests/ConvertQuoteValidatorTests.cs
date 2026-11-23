using CoinBucket.Modules.Trading.Application.Convert;
using FluentValidation.TestHelper;

namespace CoinBucket.Modules.Trading.UnitTests;

public class ConvertQuoteValidatorTests
{
    private readonly CreateConvertQuoteValidator _validator = new();

    private CreateConvertQuoteCommand Command(string from = "BTC", string to = "USDT", string amount = "0.5") =>
        new(Guid.NewGuid(), from, to, amount);

    [Fact]
    public void Valid_command_passes() => _validator.TestValidate(Command()).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Same_from_and_to_asset_fails()
    {
        var result = _validator.TestValidate(Command(from: "BTC", to: "btc"));
        result.ShouldHaveValidationErrorFor(c => c.FromAsset);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("1e-5")]
    [InlineData("")]
    public void Invalid_amount_fails(string amount) =>
        _validator.TestValidate(Command(amount: amount)).ShouldHaveValidationErrorFor(c => c.FromAmount);

    [Theory]
    [InlineData("BTC-USDT")] // separators are not asset-code characters
    [InlineData("")]
    [InlineData("TOOLONGASSET")]
    public void Invalid_asset_code_fails(string asset) =>
        _validator.TestValidate(Command(from: asset)).ShouldHaveValidationErrorFor(c => c.FromAsset);

    [Fact]
    public void Lowercase_assets_are_accepted_and_normalized_by_the_handler()
    {
        var command = Command(from: "btc", to: "usdt");
        command.FromAsset.ShouldBe("btc"); // normalization happens in the handler, not the validator
        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
    }
}
