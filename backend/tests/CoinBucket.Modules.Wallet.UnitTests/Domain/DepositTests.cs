using CoinBucket.Modules.Wallet.Domain.Deposits;

namespace CoinBucket.Modules.Wallet.UnitTests.Domain;

public class DepositTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 0, 0, 0, TimeSpan.Zero);

    private static Deposit NewDeposit(int requiredConfirmations = 3) =>
        Deposit.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "ETH",
            "USDT",
            1.5m,
            "0xabc123",
            outputIndex: 0,
            requiredConfirmations,
            Now
        );

    [Fact]
    public void Create_starts_pending_with_zero_confirmations()
    {
        var deposit = NewDeposit();

        deposit.Status.ShouldBe(DepositStatus.Pending);
        deposit.Confirmations.ShouldBe(0);
        deposit.Amount.ShouldBe(1.5m);
        deposit.TxHash.ShouldBe("0xabc123");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_rejects_non_positive_amounts(decimal amount)
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            Deposit.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), "ETH", "USDT", amount, "0xabc", 0, 2, Now)
        );
    }

    [Fact]
    public void RecordConfirmation_becomes_confirmed_only_at_required_count()
    {
        var deposit = NewDeposit(requiredConfirmations: 3);

        deposit.RecordConfirmation();
        deposit.RecordConfirmation();
        deposit.Status.ShouldBe(DepositStatus.Pending);

        deposit.RecordConfirmation();
        deposit.Status.ShouldBe(DepositStatus.Confirmed);
        deposit.Confirmations.ShouldBe(3);
    }

    [Fact]
    public void RecordConfirmation_is_ignored_once_confirmed_or_credited()
    {
        var deposit = NewDeposit(requiredConfirmations: 1);
        deposit.RecordConfirmation();
        deposit.MarkCredited(Guid.NewGuid(), Now);

        deposit.RecordConfirmation();

        deposit.Status.ShouldBe(DepositStatus.Credited);
        deposit.Confirmations.ShouldBe(1);
    }

    [Fact]
    public void MarkCredited_from_pending_throws()
    {
        var deposit = NewDeposit(requiredConfirmations: 1);

        Should.Throw<InvalidOperationException>(() => deposit.MarkCredited(Guid.NewGuid(), Now));
    }

    [Fact]
    public void MarkCredited_stamps_entry_and_status()
    {
        var deposit = NewDeposit(requiredConfirmations: 1);
        deposit.RecordConfirmation();
        var entryId = Guid.NewGuid();

        deposit.MarkCredited(entryId, Now);

        deposit.Status.ShouldBe(DepositStatus.Credited);
        deposit.CreditedEntryId.ShouldBe(entryId);
        deposit.CreditedAt.ShouldBe(Now);
    }
}
