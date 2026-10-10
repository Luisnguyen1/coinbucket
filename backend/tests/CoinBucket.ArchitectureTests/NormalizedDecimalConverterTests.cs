using System.Text.Json;
using CoinBucket.BuildingBlocks.Infrastructure.Http;

namespace CoinBucket.ArchitectureTests;

// Lives here until a BuildingBlocks unit-test project exists.
public class NormalizedDecimalConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new NormalizedDecimalConverter() } };

    [Theory]
    [InlineData("0.470000000000000000", "0.47")]
    [InlineData("62000.000000000000000000", "62000")]
    [InlineData("0.000017000000000000", "0.000017")]
    [InlineData("0", "0")]
    public void Writes_without_trailing_zeros(string input, string expected) =>
        JsonSerializer
            .Serialize(decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture), Options)
            .ShouldBe(expected);

    [Fact]
    public void Applies_to_nullable_decimals() =>
        JsonSerializer
            .Serialize(new { Value = (decimal?)1.500m, Missing = (decimal?)null }, Options)
            .ShouldBe("""{"Value":1.5,"Missing":null}""");
}
