using CoinBucket.Modules.Market.Application.Categories;
using CoinBucket.Modules.Market.Application.Coins;

namespace CoinBucket.Modules.Market.UnitTests.Application;

public class GetSparklinesValidatorTests
{
    private readonly GetSparklinesValidator _validator = new();

    [Fact]
    public void Valid_query_passes() =>
        _validator.Validate(new GetSparklinesQuery(["bitcoin", "ethereum"], 7)).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(14)]
    public void Unsupported_days_are_rejected(int days) =>
        _validator.Validate(new GetSparklinesQuery(["bitcoin"], days)).IsValid.ShouldBeFalse();

    [Fact]
    public void Empty_slug_list_is_rejected() =>
        _validator.Validate(new GetSparklinesQuery([], 7)).IsValid.ShouldBeFalse();

    [Fact]
    public void More_than_10_slugs_are_rejected() =>
        _validator
            .Validate(new GetSparklinesQuery([.. Enumerable.Range(0, 11).Select(i => $"coin-{i}")], 7))
            .IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("Bitcoin")]
    [InlineData("bit coin")]
    [InlineData("btc!")]
    public void Slugs_with_invalid_characters_are_rejected(string slug) =>
        _validator.Validate(new GetSparklinesQuery([slug], 7)).IsValid.ShouldBeFalse();
}

public class GetHighlightsValidatorTests
{
    private readonly GetHighlightsValidator _validator = new();

    [Fact]
    public void Defaults_are_valid() => _validator.Validate(new GetHighlightsQuery()).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("VND")]
    [InlineData("eur")]
    public void Three_letter_currencies_are_accepted(string currency) =>
        _validator.Validate(new GetHighlightsQuery(currency)).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("VN")]
    [InlineData("DONG")]
    [InlineData("x")]
    public void Other_currency_lengths_are_rejected(string currency) =>
        _validator.Validate(new GetHighlightsQuery(currency)).IsValid.ShouldBeFalse();
}

public class GetCategoryValidatorTests
{
    private readonly GetCategoryValidator _validator = new();

    [Fact]
    public void Valid_id_is_accepted() => _validator.Validate(new GetCategoryQuery("layer-1")).IsValid.ShouldBeTrue();

    [Fact]
    public void Empty_id_is_rejected() => _validator.Validate(new GetCategoryQuery("")).IsValid.ShouldBeFalse();

    [Fact]
    public void Long_id_is_rejected() =>
        _validator.Validate(new GetCategoryQuery(new string('a', 65))).IsValid.ShouldBeFalse();
}

public class GetCategoriesValidatorTests
{
    private readonly GetCategoriesValidator _validator = new();

    [Fact]
    public void Defaults_are_valid() => _validator.Validate(new GetCategoriesQuery()).IsValid.ShouldBeTrue();
}
