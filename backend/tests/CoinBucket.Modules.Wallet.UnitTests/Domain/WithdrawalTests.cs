using CoinBucket.Modules.Wallet.Domain.Withdrawals;

namespace CoinBucket.Modules.Wallet.UnitTests.Domain;

public class WithdrawalTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid AdminA = Guid.NewGuid();
    private static readonly Guid AdminB = Guid.NewGuid();

    private static Withdrawal NewWithdrawal(int requiredApprovals = 2, decimal amountUsd = 900m) =>
        Withdrawal.Create(
            Guid.CreateVersion7(),
            UserId,
            "BTC",
            "BTC",
            amount: 0.01m,
            fee: 0.00004m,
            address: "bc1qexample",
            memo: null,
            amountUsd,
            requiredApprovals,
            Now
        );

    [Fact]
    public void Create_with_single_approval_starts_approved()
    {
        var withdrawal = NewWithdrawal(requiredApprovals: 1);

        withdrawal.Status.ShouldBe(WithdrawalStatus.Approved);
        withdrawal.RequiredApprovals.ShouldBe(1);
        withdrawal.TotalDeduction.ShouldBe(0.01m + 0.00004m);
    }

    [Fact]
    public void Create_with_two_approvals_awaits_review()
    {
        var withdrawal = NewWithdrawal(requiredApprovals: 2);

        withdrawal.Status.ShouldBe(WithdrawalStatus.PendingReview);
        withdrawal.IsAwaitingDecision.ShouldBeTrue();
    }

    [Fact]
    public void Approve_first_then_second_distinct_admin_completes_the_two_step_approval()
    {
        var withdrawal = NewWithdrawal(requiredApprovals: 2);

        withdrawal.Approve(AdminA, Now);
        withdrawal.Status.ShouldBe(WithdrawalStatus.AwaitingSecondApproval);
        withdrawal.FirstApprovedBy.ShouldBe(AdminA);
        withdrawal.IsAwaitingDecision.ShouldBeTrue();

        withdrawal.Approve(AdminB, Now.AddMinutes(5));
        withdrawal.Status.ShouldBe(WithdrawalStatus.Approved);
        withdrawal.SecondApprovedBy.ShouldBe(AdminB);
        withdrawal.IsAwaitingDecision.ShouldBeFalse();
    }

    [Fact]
    public void Approve_twice_by_the_same_admin_is_blocked_by_the_entity()
    {
        var withdrawal = NewWithdrawal(requiredApprovals: 2);

        withdrawal.Approve(AdminA, Now);

        withdrawal.CanBeApprovedBy(AdminA).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => withdrawal.Approve(AdminA, Now));
    }

    [Fact]
    public void Reject_unlocks_to_rejected_from_either_review_state()
    {
        var firstApproved = NewWithdrawal(requiredApprovals: 2);
        firstApproved.Approve(AdminA, Now);

        firstApproved.Reject(AdminB, Now, "sanity check failed");
        firstApproved.Status.ShouldBe(WithdrawalStatus.Rejected);
        firstApproved.RejectionReason.ShouldBe("sanity check failed");
        firstApproved.RejectedBy.ShouldBe(AdminB);
    }

    [Fact]
    public void Reject_after_broadcast_throws()
    {
        var withdrawal = NewWithdrawal(requiredApprovals: 1);
        withdrawal.MarkBroadcasting("abc123", Now);

        Should.Throw<InvalidOperationException>(() => withdrawal.Reject(AdminB, Now, "too late"));
    }

    [Fact]
    public void Broadcast_and_confirm_transition_the_lifecycle()
    {
        var withdrawal = NewWithdrawal(requiredApprovals: 1);
        var entryId = Guid.NewGuid();

        withdrawal.MarkBroadcasting("tx1", Now);
        withdrawal.Status.ShouldBe(WithdrawalStatus.Broadcasting);
        withdrawal.TxHash.ShouldBe("tx1");

        withdrawal.MarkConfirmed(entryId, Now.AddSeconds(30));
        withdrawal.Status.ShouldBe(WithdrawalStatus.Confirmed);
        withdrawal.SettledEntryId.ShouldBe(entryId);
    }

    [Fact]
    public void MarkBroadcasting_before_approval_throws()
    {
        var withdrawal = NewWithdrawal(requiredApprovals: 2);

        Should.Throw<InvalidOperationException>(() => withdrawal.MarkBroadcasting("tx1", Now));
    }
}
