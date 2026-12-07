using CoinBucket.Modules.Kyc.Domain.Reviews;

namespace CoinBucket.Modules.Kyc.UnitTests.Domain;

public class KycReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_is_open_with_metadata()
    {
        var verificationId = Guid.NewGuid();
        var review = KycReview.Create(Guid.NewGuid(), verificationId, 2, " selfie mismatch ", Now);

        review.Status.ShouldBe(KycReviewStatus.Open);
        review.VerificationId.ShouldBe(verificationId);
        review.ProviderNote.ShouldBe("selfie mismatch");
        review.DecidedAt.ShouldBeNull();
    }

    [Fact]
    public void Approve_and_reject_record_decider_and_note()
    {
        var decider = Guid.NewGuid();
        var approved = KycReview.Create(Guid.NewGuid(), Guid.NewGuid(), 1, null, Now);
        approved.Approve(decider, " checked", Now);

        approved.Status.ShouldBe(KycReviewStatus.Approved);
        approved.DecidedBy.ShouldBe(decider);
        approved.DecisionNote.ShouldBe("checked");

        var rejected = KycReview.Create(Guid.NewGuid(), Guid.NewGuid(), 1, null, Now);
        rejected.Reject(decider, null, Now);

        rejected.Status.ShouldBe(KycReviewStatus.Rejected);
        rejected.DecisionNote.ShouldBeNull();
    }

    [Fact]
    public void Decide_twice_throws()
    {
        var review = KycReview.Create(Guid.NewGuid(), Guid.NewGuid(), 1, null, Now);
        review.Approve(Guid.NewGuid(), null, Now);

        Should.Throw<InvalidOperationException>(() => review.Approve(Guid.NewGuid(), null, Now));
    }
}
