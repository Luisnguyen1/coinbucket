using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Orders;
using FluentValidation.TestHelper;

namespace CoinBucket.Modules.Trading.UnitTests;

/// <summary>TRD-002 input contract: amounts as strings, wire enum names, client order id shape.</summary>
public class PlaceOrderValidatorTests
{
    private static PlaceOrderCommand Command(
        string side = "buy",
        string type = "limit",
        string? tif = "gtc",
        string quantity = "0.001",
        string? price = "65000",
        string? clientOrderId = null
    ) => new(Guid.NewGuid(), "BTCUSDT", side, type, tif, quantity, price, null, null, clientOrderId, null);

    private readonly PlaceOrderValidator _validator = new();

    [Theory]
    [InlineData("buy")]
    [InlineData("sell")]
    [InlineData("BUY")]
    public void Valid_side_values_pass(string side) =>
        _validator.TestValidate(Command(side)).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("limit")]
    [InlineData("market")]
    public void Valid_type_values_pass(string type) =>
        _validator.TestValidate(Command(type: type)).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("gtc")]
    [InlineData("ioc")]
    [InlineData("fok")]
    [InlineData(null)]
    public void Valid_time_in_force_passes(string? tif) =>
        _validator.TestValidate(Command(tif: tif)).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Unknown_side_fails() =>
        _validator.TestValidate(Command(side: "purchase")).ShouldHaveValidationErrorFor(c => c.Side);

    [Fact]
    public void Unknown_type_fails() =>
        _validator.TestValidate(Command(type: "stop")).ShouldHaveValidationErrorFor(c => c.Type);

    [Theory]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("0")]
    [InlineData("1,5")]
    public void Invalid_quantity_fails(string quantity) =>
        _validator.TestValidate(Command(quantity: quantity)).ShouldHaveValidationErrorFor(c => c.Quantity);

    [Fact]
    public void Market_order_without_price_passes() =>
        _validator.TestValidate(Command(type: "market", price: null, tif: null)).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Client_order_id_longer_than_36_fails() =>
        _validator
            .TestValidate(Command(clientOrderId: new string('a', 37)))
            .ShouldHaveValidationErrorFor(c => c.ClientOrderId);

    [Fact]
    public void Client_order_id_with_spaces_fails() =>
        _validator
            .TestValidate(Command(clientOrderId: "my order 1"))
            .ShouldHaveValidationErrorFor(c => c.ClientOrderId);
}

/// <summary>ADR-0005 string amounts: exact invariant parsing, normalized formatting, filter multiples.</summary>
public class AmountTextTests
{
    [Fact]
    public void Parse_is_invariant_and_exact()
    {
        AmountText.TryParse("0.00012345", out var value).ShouldBeTrue();
        value.ShouldBe(0.00012345m);
        AmountText.TryParse("1e-8", out _).ShouldBeFalse();
        AmountText.TryParse("1,5", out _).ShouldBeFalse();
        AmountText.TryParse("", out _).ShouldBeFalse();
        AmountText.TryParse(null, out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("65000", "65000")]
    [InlineData("0.5", "0.5")]
    [InlineData("0.00000001", "0.00000001")]
    [InlineData("0", "0")]
    public void Format_drops_insignificant_trailing_zeros(string value, string expected) =>
        AmountText.Format(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(expected);

    [Theory]
    [InlineData("100.01", "0.01", true)]
    [InlineData("100.005", "0.01", false)]
    [InlineData("0.000002", "0.000001", true)]
    [InlineData("0.0000003", "0.000001", false)]
    public void IsMultipleOf_detects_tick_and_step_violations(string value, string unit, bool expected) =>
        AmountText
            .IsMultipleOf(
                decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
                decimal.Parse(unit, System.Globalization.CultureInfo.InvariantCulture)
            )
            .ShouldBe(expected);
}
