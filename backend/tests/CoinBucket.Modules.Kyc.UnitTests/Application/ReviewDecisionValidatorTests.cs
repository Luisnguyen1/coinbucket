using CoinBucket.Modules.Kyc.Application.Reviews;
using FluentValidation.TestHelper;

namespace CoinBucket.Modules.Kyc.UnitTests.Application;

public class ReviewDecisionValidatorTests
{
    private readonly ApproveVerificationValidator _approve = new();
    private readonly RejectVerificationValidator _reject = new();
    private readonly AddReviewNoteValidator _note = new();
    private readonly GetReviewQueueValidator _queue = new();

    [Fact]
    public void Approve_requires_a_reason_of_at_least_ten_characters()
    {
        var shortReason = _approve.TestValidate(
            new ApproveVerificationCommand(Guid.NewGuid(), Guid.NewGuid(), "too short")
        );
        shortReason.ShouldHaveValidationErrorFor(c => c.Reason);

        var valid = _approve.TestValidate(
            new ApproveVerificationCommand(Guid.NewGuid(), Guid.NewGuid(), "documents look valid")
        );
        valid.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Approve_rejects_an_oversized_note()
    {
        var result = _approve.TestValidate(
            new ApproveVerificationCommand(
                Guid.NewGuid(),
                Guid.NewGuid(),
                "documents look valid",
                new string('n', 2001)
            )
        );
        result.ShouldHaveValidationErrorFor(c => c.Note);
    }

    [Fact]
    public void Reject_requires_a_reason_and_accepts_resubmission()
    {
        var missing = _reject.TestValidate(
            new RejectVerificationCommand(Guid.NewGuid(), Guid.NewGuid(), "", true)
        );
        missing.ShouldHaveValidationErrorFor(c => c.Reason);

        var valid = _reject.TestValidate(
            new RejectVerificationCommand(Guid.NewGuid(), Guid.NewGuid(), "document is unreadable", true)
        );
        valid.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Note_cannot_be_empty_or_exceed_the_limit()
    {
        _note.TestValidate(new AddReviewNoteCommand(Guid.NewGuid(), Guid.NewGuid(), " "))
            .ShouldHaveValidationErrorFor(c => c.Note);
        _note.TestValidate(new AddReviewNoteCommand(Guid.NewGuid(), Guid.NewGuid(), new string('n', 2001)))
            .ShouldHaveValidationErrorFor(c => c.Note);
    }

    [Fact]
    public void Queue_paging_is_bounded()
    {
        _queue.TestValidate(new GetReviewQueueQuery("InReview", false, Guid.NewGuid(), 0, 25))
            .ShouldHaveValidationErrorFor(q => q.Page);
        _queue.TestValidate(new GetReviewQueueQuery("InReview", false, Guid.NewGuid(), 1, 500))
            .ShouldHaveValidationErrorFor(q => q.PageSize);
        _queue.TestValidate(new GetReviewQueueQuery("InReview", true, null, 1, 25))
            .ShouldHaveValidationErrorFor(q => q.ReviewerId);
    }
}
