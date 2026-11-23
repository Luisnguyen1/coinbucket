using CoinBucket.Modules.Identity.Application.Users;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class UpdateProfileValidatorTests
{
    private readonly UpdateProfileValidator _validator = new();

    private static UpdateProfileCommand Valid() =>
        new(Guid.NewGuid(), "Alice", "vnd", "vi", "dark", "Asia/Ho_Chi_Minh");

    [Fact]
    public void Valid_payload_passes() => _validator.Validate(Valid()).IsValid.ShouldBeTrue();

    [Fact]
    public void Preference_values_are_case_insensitive() =>
        _validator
            .Validate(Valid() with { PreferredCurrency = "VND", Language = "EN", Theme = "Dark" })
            .IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("jpy")]
    [InlineData("dollars")]
    public void Unsupported_currency_is_rejected(string currency) =>
        _validator.Validate(Valid() with { PreferredCurrency = currency }).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("")]
    [InlineData("fr")]
    public void Unsupported_language_is_rejected(string language) =>
        _validator.Validate(Valid() with { Language = language }).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("")]
    [InlineData("solarized")]
    public void Unsupported_theme_is_rejected(string theme) =>
        _validator.Validate(Valid() with { Theme = theme }).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("")]
    [InlineData("Ho Chi Minh")] // spaces are not valid in IANA ids
    [InlineData("Asia/Ho_Chi_Minh/Extra/Segment")]
    public void Invalid_time_zone_is_rejected(string timeZone) =>
        _validator.Validate(Valid() with { TimeZone = timeZone }).IsValid.ShouldBeFalse();

    [Fact]
    public void Display_name_must_be_1_to_64_characters() =>
        _validator.Validate(Valid() with { DisplayName = new string('a', 65) }).IsValid.ShouldBeFalse();
}
