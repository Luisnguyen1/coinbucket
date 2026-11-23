using CoinBucket.Modules.Ledger.Domain.Entries;
using FsCheck;
using FsCheck.Fluent;

namespace CoinBucket.Modules.Ledger.UnitTests.Domain;

public class JournalEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static readonly string[] AssetCodes = ["BTC", "ETH", "USDT", "USDC"];

    private static readonly Gen<decimal> NonZeroAmountGen =
        from units in Gen.Choose(1, 10_000_000)
        from nanos in Gen.Choose(0, 999_999_999)
        from negative in Gen.Elements(false, true)
        let value = units + nanos / 1_000_000_000m
        select negative ? -value : value;

    private static List<(Guid AccountId, decimal Amount, string AssetCode)> Legs(
        params (Guid, decimal, string)[] legs
    ) => [.. legs];

    [Fact]
    public void Create_with_balanced_postings_succeeds_and_normalizes_the_reference_type()
    {
        var entry = JournalEntry.Create(
            Guid.CreateVersion7(),
            Now,
            "Trade",
            Guid.CreateVersion7(),
            EntryActorType.System,
            null,
            Legs((Guid.NewGuid(), 10m, "BTC"), (Guid.NewGuid(), -10m, "BTC"))
        );

        entry.ReferenceType.ShouldBe("TRADE");
        entry.Postings.Count.ShouldBe(2);
    }

    [Fact]
    public void Create_with_fewer_than_two_postings_is_rejected()
    {
        Should
            .Throw<InvalidOperationException>(() =>
                JournalEntry.Create(
                    Guid.CreateVersion7(),
                    Now,
                    "Trade",
                    Guid.CreateVersion7(),
                    EntryActorType.System,
                    null,
                    Legs((Guid.NewGuid(), 1m, "BTC"))
                )
            )
            .Message.ShouldContain("at least two postings");
    }

    [Fact]
    public void Create_with_zero_amount_posting_is_rejected()
    {
        Should
            .Throw<ArgumentOutOfRangeException>(() =>
                JournalEntry.Create(
                    Guid.CreateVersion7(),
                    Now,
                    "Trade",
                    Guid.CreateVersion7(),
                    EntryActorType.System,
                    null,
                    Legs((Guid.NewGuid(), 5m, "BTC"), (Guid.NewGuid(), -5m, "BTC"), (Guid.NewGuid(), 0m, "BTC"))
                )
            )
            .Message.ShouldContain("non-zero");
    }

    [Fact]
    public void Create_with_unbalanced_postings_is_rejected()
    {
        Should
            .Throw<InvalidOperationException>(() =>
                JournalEntry.Create(
                    Guid.CreateVersion7(),
                    Now,
                    "Trade",
                    Guid.CreateVersion7(),
                    EntryActorType.System,
                    null,
                    Legs((Guid.NewGuid(), 5m, "BTC"), (Guid.NewGuid(), -4m, "BTC"))
                )
            )
            .Message.ShouldContain("sum to zero");
    }

    [Fact]
    public void Create_with_balanced_btc_but_dangling_eth_leg_is_rejected()
    {
        Should
            .Throw<InvalidOperationException>(() =>
                JournalEntry.Create(
                    Guid.CreateVersion7(),
                    Now,
                    "Trade",
                    Guid.CreateVersion7(),
                    EntryActorType.System,
                    null,
                    Legs((Guid.NewGuid(), 1m, "BTC"), (Guid.NewGuid(), -1m, "BTC"), (Guid.NewGuid(), 2m, "ETH"))
                )
            )
            .Message.ShouldContain("ETH");
    }

    [Fact]
    public void Create_with_multi_asset_balanced_postings_succeeds()
    {
        var entry = JournalEntry.Create(
            Guid.CreateVersion7(),
            Now,
            "Settlement",
            Guid.CreateVersion7(),
            EntryActorType.System,
            null,
            Legs(
                (Guid.NewGuid(), 1m, "BTC"),
                (Guid.NewGuid(), -1m, "BTC"),
                (Guid.NewGuid(), 100m, "USDT"),
                (Guid.NewGuid(), -100m, "USDT")
            )
        );

        entry.Postings.Count.ShouldBe(4);
    }

    [Fact]
    public void CreateReversal_negates_every_posting_and_links_back()
    {
        var original = JournalEntry.Create(
            Guid.CreateVersion7(),
            Now,
            "Trade",
            Guid.CreateVersion7(),
            EntryActorType.System,
            null,
            Legs((Guid.NewGuid(), 7.5m, "BTC"), (Guid.NewGuid(), -7.5m, "BTC"))
        );

        var reversal = JournalEntry.CreateReversal(
            original,
            Now.AddMinutes(5),
            EntryActorType.Admin,
            Guid.NewGuid(),
            "mis-priced fill"
        );

        reversal.ReferenceType.ShouldBe("REVERSAL");
        reversal.ReferenceId.ShouldBe(original.Id);
        reversal.Postings.Select(p => p.Amount).ShouldBe([-7.5m, 7.5m]);
        reversal.Memo.ShouldNotBeNull();
        reversal.Memo.ShouldContain(original.Id.ToString());
    }

    [Fact]
    public void Property_generated_balanced_entries_always_satisfy_the_zero_sum_invariant()
    {
        var amounts = NonZeroAmountGen.Sample(300).ToArray();
        var assets = Gen.Elements(AssetCodes).Sample(30).ToArray();

        for (var i = 0; i < amounts.Length; i++)
        {
            var asset = assets[i % assets.Length];
            var entry = JournalEntry.Create(
                Guid.CreateVersion7(),
                Now,
                "Trade",
                Guid.CreateVersion7(),
                EntryActorType.System,
                null,
                Legs((Guid.NewGuid(), amounts[i], asset), (Guid.NewGuid(), -amounts[i], asset))
            );

            entry
                .Postings.GroupBy(p => p.AssetCode)
                .Select(g => g.Sum(p => p.Amount))
                .ShouldAllBe(sum => sum == 0m, $"entry on {asset} with {amounts[i]} did not balance");
        }
    }

    [Fact]
    public void Property_reversal_cancels_the_original_exactly()
    {
        var btcLegs = NonZeroAmountGen.Sample(150).ToArray();
        var usdtLegs = NonZeroAmountGen.Sample(150).ToArray();

        for (var i = 0; i < btcLegs.Length; i++)
        {
            var entry = JournalEntry.Create(
                Guid.CreateVersion7(),
                Now,
                "Trade",
                Guid.CreateVersion7(),
                EntryActorType.System,
                null,
                Legs(
                    (Guid.NewGuid(), btcLegs[i], "BTC"),
                    (Guid.NewGuid(), -btcLegs[i], "BTC"),
                    (Guid.NewGuid(), usdtLegs[i], "USDT"),
                    (Guid.NewGuid(), -usdtLegs[i], "USDT")
                )
            );

            var reversal = JournalEntry.CreateReversal(
                entry,
                Now.AddMinutes(1),
                EntryActorType.System,
                null,
                "property-test reversal"
            );

            var combinedSums = entry
                .Postings.Concat(reversal.Postings)
                .GroupBy(p => p.AssetCode)
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

            foreach (var (asset, sum) in combinedSums)
            {
                sum.ShouldBe(0m, $"original + reversal for {asset} did not cancel (legs {btcLegs[i]}, {usdtLegs[i]})");
            }
        }
    }
}
