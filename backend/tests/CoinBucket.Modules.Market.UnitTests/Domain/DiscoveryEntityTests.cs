using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.UnitTests.Domain;

public class CoinViewCountTests
{
    [Fact]
    public void HourBucket_truncates_to_the_start_of_the_hour()
    {
        var time = new DateTimeOffset(2026, 11, 11, 10, 37, 24, TimeSpan.FromHours(7));

        var bucket = CoinViewCount.HourBucket(time);

        bucket.Hour.ShouldBe(10);
        bucket.Minute.ShouldBe(0);
        bucket.Second.ShouldBe(0);
        bucket.Offset.ShouldBe(time.Offset);
    }

    [Fact]
    public void New_counter_starts_at_one_and_increments()
    {
        var counter = new CoinViewCount(Guid.NewGuid(), CoinViewCount.HourBucket(DateTimeOffset.UtcNow));

        counter.ViewCount.ShouldBe(1);
        counter.Increment();
        counter.Increment();
        counter.ViewCount.ShouldBe(3);
    }
}

public class FxRateTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_normalizes_currency_code()
    {
        var rate = new FxRate(" vnd ", 25_400m, Now);

        rate.Currency.ShouldBe("VND");
        rate.RatePerUsd.ShouldBe(25_400m);
        rate.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Update_replaces_rate_and_timestamp()
    {
        var rate = new FxRate("EUR", 0.9m, Now);

        rate.Update(0.92m, Now.AddHours(1));

        rate.RatePerUsd.ShouldBe(0.92m);
        rate.UpdatedAt.ShouldBe(Now.AddHours(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Update_rejects_non_positive_rate(decimal badRate) =>
        Should.Throw<ArgumentOutOfRangeException>(() => new FxRate("EUR", badRate, Now));
}

public class CoinCategoryTests
{
    [Fact]
    public void Create_normalizes_external_id_and_trims_name()
    {
        var category = new CoinCategory(Guid.NewGuid(), " Layer-1 ", " Layer 1 ");

        category.ExternalId.ShouldBe("layer-1");
        category.Name.ShouldBe("Layer 1");
    }

    [Fact]
    public void Create_rejects_blank_ids() =>
        Should.Throw<ArgumentException>(() => new CoinCategory(Guid.NewGuid(), "  ", "Layer 1"));
}
