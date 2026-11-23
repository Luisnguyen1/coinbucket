using CoinBucket.Modules.Ledger.Domain.Accounts;
using CoinBucket.Modules.Ledger.Domain.Adjustments;

namespace CoinBucket.Modules.Ledger.UnitTests.Domain;

public class LedgerAccountTests
{
    [Fact]
    public void Create_normalizes_the_asset_code()
    {
        var account = LedgerAccount.Create(Guid.NewGuid(), Guid.NewGuid(), "btc", AccountPurpose.Available);

        account.AssetCode.ShouldBe("BTC");
        account.Balance.ShouldBe(0m);
    }

    [Fact]
    public void Credit_increases_and_Debit_decreases_the_balance()
    {
        var account = LedgerAccount.Create(Guid.NewGuid(), Guid.NewGuid(), "BTC", AccountPurpose.Available);

        account.Credit(10m);
        account.Debit(4m);

        account.Balance.ShouldBe(6m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Credit_with_non_positive_amount_throws(decimal amount)
    {
        var account = LedgerAccount.Create(Guid.NewGuid(), Guid.NewGuid(), "BTC", AccountPurpose.Available);

        Should.Throw<ArgumentOutOfRangeException>(() => account.Credit(amount));
    }

    [Fact]
    public void Debit_more_than_the_balance_throws()
    {
        var account = LedgerAccount.Create(Guid.NewGuid(), Guid.NewGuid(), "BTC", AccountPurpose.Available);
        account.Credit(5m);

        Should.Throw<InvalidOperationException>(() => account.Debit(5.000000000000000001m));
    }
}

public class AdjustmentTests
{
    private static Adjustment PendingAdjustment(decimal amount = 10m) =>
        Adjustment.Create(
            Guid.CreateVersion7(),
            Guid.NewGuid(),
            "USDT",
            amount,
            "compensation for double fee",
            "TCK-42",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow
        );

    [Fact]
    public void Create_starts_pending_with_normalized_asset()
    {
        var adjustment = Adjustment.Create(
            Guid.CreateVersion7(),
            Guid.NewGuid(),
            "usdt",
            10m,
            "reason",
            "TCK-1",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow
        );

        adjustment.Status.ShouldBe(AdjustmentStatus.Pending);
        adjustment.AssetCode.ShouldBe("USDT");
        adjustment.DecidedBy.ShouldBeNull();
    }

    [Fact]
    public void Approve_then_MarkApplied_records_the_entry()
    {
        var adjustment = PendingAdjustment();
        var approver = Guid.NewGuid();
        var entryId = Guid.CreateVersion7();

        adjustment.Approve(approver, DateTimeOffset.UtcNow);
        adjustment.MarkApplied(entryId);

        adjustment.Status.ShouldBe(AdjustmentStatus.Applied);
        adjustment.DecidedBy.ShouldBe(approver);
        adjustment.AppliedEntryId.ShouldBe(entryId);
    }

    [Fact]
    public void Approve_twice_is_rejected()
    {
        var adjustment = PendingAdjustment();

        adjustment.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Should.Throw<InvalidOperationException>(() => adjustment.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Reject_only_from_pending()
    {
        var adjustment = PendingAdjustment();
        adjustment.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        Should.Throw<InvalidOperationException>(() => adjustment.Reject(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public void MarkFailed_only_from_approved_and_keeps_the_reason()
    {
        var adjustment = PendingAdjustment();
        adjustment.Approve(Guid.NewGuid(), DateTimeOffset.UtcNow);

        adjustment.MarkFailed("insufficient balance");

        adjustment.Status.ShouldBe(AdjustmentStatus.Failed);
        adjustment.FailureReason.ShouldBe("insufficient balance");
    }

    [Fact]
    public void MarkApplied_only_from_approved()
    {
        var adjustment = PendingAdjustment();

        Should.Throw<InvalidOperationException>(() => adjustment.MarkApplied(Guid.CreateVersion7()));
    }

    [Fact]
    public void CanBeDecidedBy_excludes_the_creator_maker_checker()
    {
        var creator = Guid.NewGuid();
        var adjustment = Adjustment.Create(
            Guid.CreateVersion7(),
            Guid.NewGuid(),
            "BTC",
            -1m,
            "reason",
            "TCK-7",
            creator,
            DateTimeOffset.UtcNow
        );

        adjustment.CanBeDecidedBy(creator).ShouldBeFalse();
        adjustment.CanBeDecidedBy(Guid.NewGuid()).ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData("  ")]
    public void Create_rejects_empty_reasons_and_zero_amounts(object bad)
    {
        if (bad is int)
        {
            Should.Throw<ArgumentOutOfRangeException>(() => PendingAdjustment(0m));
        }
        else
        {
            Should.Throw<ArgumentException>(() =>
                Adjustment.Create(
                    Guid.CreateVersion7(),
                    Guid.NewGuid(),
                    "BTC",
                    1m,
                    (string)bad,
                    "TCK-1",
                    Guid.NewGuid(),
                    DateTimeOffset.UtcNow
                )
            );
        }
    }
}
