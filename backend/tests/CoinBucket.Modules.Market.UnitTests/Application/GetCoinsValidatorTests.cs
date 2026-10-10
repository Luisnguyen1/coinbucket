using CoinBucket.Modules.Market.Application.Coins;

namespace CoinBucket.Modules.Market.UnitTests.Application;

public class GetCoinsValidatorTests
{
    private readonly GetCoinsValidator _validator = new();

    [Fact]
    public void Defaults_are_valid() => _validator.Validate(new GetCoinsQuery()).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData(0, 50, null)]
    [InlineData(1, 0, null)]
    [InlineData(1, 251, null)]
    [InlineData(1, 50, "name_desc")]
    public void Invalid_paging_or_sort_is_rejected(int page, int pageSize, string? sort) =>
        _validator.Validate(new GetCoinsQuery(page, pageSize, sort)).IsValid.ShouldBeFalse();

    [Theory]
    [InlineData("rank")]
    [InlineData("PRICE_DESC")]
    [InlineData("market_cap_desc")]
    public void Supported_sorts_are_accepted(string sort) =>
        _validator.Validate(new GetCoinsQuery(Sort: sort)).IsValid.ShouldBeTrue();
}
