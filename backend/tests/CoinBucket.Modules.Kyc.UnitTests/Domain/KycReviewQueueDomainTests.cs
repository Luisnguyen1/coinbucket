using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Verifications;

namespace CoinBucket.Modules.Kyc.UnitTests.Domain;

public class KycReviewQueueDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan ClaimWindow = TimeSpan.FromMinutes(30);

    [Fact]
    public void Claim_records_the_reviewer_and_blocks_others()
    {
        var verification = NewVerification();
        var reviewerA = Guid.NewGuid();
        var reviewerB = Guid.NewGuid();

        verification.Claim(reviewerA, Now).IsSuccess.ShouldBeTrue();

        verification.AssignedReviewerId.ShouldBe(reviewerA);
        verification.AssignedAt.ShouldBe(Now);
        verification.IsClaimedByOther(reviewerB, Now.AddMinutes(5), ClaimWindow).ShouldBeTrue();
        verification.IsClaimedByOther(reviewerA, Now.AddMinutes(5), ClaimWindow).ShouldBeFalse();
    }

    [Fact]
    public void A_claim_older_than_the_window_can_be_taken_over()
    {
        var verification = NewVerification();
        verification.Claim(Guid.NewGuid(), Now);

        verification.IsClaimedByOther(Guid.NewGuid(), Now.AddMinutes(31), ClaimWindow).ShouldBeFalse();
    }

    [Fact]
    public void Review_note_is_trimmed_and_truncated()
    {
        var note = ReviewNote.Create(Guid.NewGuid(), Guid.NewGuid(), "  looks good  ", Now);
        note.Note.ShouldBe("looks good");
        note.CreatedAt.ShouldBe(Now);

        var longNote = ReviewNote.Create(Guid.NewGuid(), Guid.NewGuid(), new string('x', 2500), Now);
        longNote.Note.Length.ShouldBe(ReviewNote.NoteMaxLength);
    }

    private static KycVerification NewVerification() =>
        KycVerification.Create(Guid.NewGuid(), Guid.NewGuid(), Tier.Tier1, "sumsub", "basic-kyc-level", Now);
}
