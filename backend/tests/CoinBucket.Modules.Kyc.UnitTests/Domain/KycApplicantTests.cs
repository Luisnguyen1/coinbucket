using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;

namespace CoinBucket.Modules.Kyc.UnitTests.Domain;

public class KycApplicantTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static KycApplicant VerifiedApplicant()
    {
        var applicant = KycApplicant.Create(Guid.NewGuid(), Now);
        applicant.MarkEmailVerified(Now);
        return applicant;
    }

    [Fact]
    public void Create_starts_at_tier0_without_email_verification()
    {
        var applicant = KycApplicant.Create(Guid.NewGuid(), Now);

        applicant.CurrentTier.ShouldBe(Tier.Tier0);
        applicant.EmailVerified.ShouldBeFalse();
        applicant.ProviderApplicantId.ShouldBeNull();
        applicant.TierExpiresAt.ShouldBeNull();
    }

    [Fact]
    public void GrantTier1_requires_verified_email()
    {
        var applicant = KycApplicant.Create(Guid.NewGuid(), Now);

        var result = applicant.GrantTier(Tier.Tier1, Now.AddYears(1), Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Kyc.TierPrerequisiteMissing");
        applicant.CurrentTier.ShouldBe(Tier.Tier0);
    }

    [Fact]
    public void GrantTier1_succeeds_after_email_verification()
    {
        var applicant = VerifiedApplicant();

        var result = applicant.GrantTier(Tier.Tier1, Now.AddYears(1), Now);

        result.IsSuccess.ShouldBeTrue();
        applicant.CurrentTier.ShouldBe(Tier.Tier1);
        applicant.TierExpiresAt.ShouldBe(Now.AddYears(1));
    }

    [Fact]
    public void GrantTier2_requires_tier1()
    {
        var applicant = VerifiedApplicant();

        var result = applicant.GrantTier(Tier.Tier2, Now.AddYears(1), Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Kyc.TierPrerequisiteMissing");
    }

    [Fact]
    public void GrantTier2_succeeds_after_tier1()
    {
        var applicant = VerifiedApplicant();
        applicant.GrantTier(Tier.Tier1, Now.AddYears(1), Now);

        var result = applicant.GrantTier(Tier.Tier2, Now.AddYears(1), Now);

        result.IsSuccess.ShouldBeTrue();
        applicant.CurrentTier.ShouldBe(Tier.Tier2);
    }

    [Fact]
    public void Repeating_the_same_tier_returns_TierAlreadyGranted()
    {
        var applicant = VerifiedApplicant();
        applicant.GrantTier(Tier.Tier1, Now.AddYears(1), Now);

        var result = applicant.GrantTier(Tier.Tier1, Now.AddYears(1), Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Kyc.TierAlreadyGranted");
    }

    [Fact]
    public void Downgrade_moves_one_level_down_and_clears_expiry()
    {
        var applicant = VerifiedApplicant();
        applicant.GrantTier(Tier.Tier1, Now.AddYears(1), Now);
        applicant.GrantTier(Tier.Tier2, Now.AddYears(1), Now);

        var result = applicant.DowngradeTo(Tier.Tier1, Now.AddDays(1));

        result.IsSuccess.ShouldBeTrue();
        applicant.CurrentTier.ShouldBe(Tier.Tier1);
        applicant.TierExpiresAt.ShouldBeNull();
    }

    [Fact]
    public void Downgrade_to_same_or_higher_tier_is_rejected()
    {
        var applicant = VerifiedApplicant();
        applicant.GrantTier(Tier.Tier1, Now.AddYears(1), Now);

        applicant.DowngradeTo(Tier.Tier1, Now).IsFailure.ShouldBeTrue();
        applicant.DowngradeTo(Tier.Tier2, Now).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void SetProviderApplicantId_is_idempotent()
    {
        var applicant = KycApplicant.Create(Guid.NewGuid(), Now);

        applicant.SetProviderApplicantId("sumsub-1", Now).IsSuccess.ShouldBeTrue();
        applicant.SetProviderApplicantId("sumsub-1", Now.AddDays(1)).IsSuccess.ShouldBeTrue();

        applicant.ProviderApplicantId.ShouldBe("sumsub-1");
        applicant.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void IsActiveTierExpired_only_when_a_tier_is_granted_and_due()
    {
        var applicant = VerifiedApplicant();
        applicant.IsActiveTierExpired(Now).ShouldBeFalse();

        applicant.GrantTier(Tier.Tier1, Now.AddDays(10), Now);

        applicant.IsActiveTierExpired(Now.AddDays(9)).ShouldBeFalse();
        applicant.IsActiveTierExpired(Now.AddDays(11)).ShouldBeTrue();
    }
}

public class KycVerificationTransitionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static KycVerification Verification() =>
        KycVerification.Create(Guid.NewGuid(), Guid.NewGuid(), Tier.Tier1, "sumsub", "basic-kyc-level", Now);

    [Fact]
    public void Create_starts_initiated()
    {
        var verification = Verification();

        verification.Status.ShouldBe(VerificationStatus.Initiated);
        verification.Provider.ShouldBe("sumsub");
        verification.ProviderLevelName.ShouldBe("basic-kyc-level");
        verification.RejectLabels.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(VerificationStatus.Pending)]
    [InlineData(VerificationStatus.Cancelled)]
    public void Initiated_can_only_move_to_pending_or_cancelled(VerificationStatus next)
    {
        var verification = Verification();

        verification.TransitionTo(next, Now).IsSuccess.ShouldBeTrue();

        verification.Status.ShouldBe(next);
    }

    [Theory]
    [InlineData(VerificationStatus.Approved)]
    [InlineData(VerificationStatus.Rejected)]
    [InlineData(VerificationStatus.InReview)]
    public void Initiated_cannot_jump_to_a_decision(VerificationStatus next)
    {
        var verification = Verification();

        var result = verification.TransitionTo(next, Now);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Kyc.InvalidStatusTransition");
        verification.Status.ShouldBe(VerificationStatus.Initiated);
    }

    [Fact]
    public void Pending_can_be_approved_and_sets_decided_at()
    {
        var verification = Verification();
        verification.TransitionTo(VerificationStatus.Pending, Now);

        var result = verification.TransitionTo(VerificationStatus.Approved, Now.AddHours(1));

        result.IsSuccess.ShouldBeTrue();
        verification.Status.ShouldBe(VerificationStatus.Approved);
        verification.SubmittedAt.ShouldBe(Now);
        verification.DecidedAt.ShouldBe(Now.AddHours(1));
    }

    [Fact]
    public void Rejected_cannot_be_approved()
    {
        var verification = Verification();
        verification.TransitionTo(VerificationStatus.Pending, Now);
        verification.TransitionTo(VerificationStatus.Rejected, Now);

        var result = verification.TransitionTo(VerificationStatus.Approved, Now.AddDays(1));

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Kyc.InvalidStatusTransition");
        verification.Status.ShouldBe(VerificationStatus.Rejected);
    }

    [Fact]
    public void Resubmission_requested_can_return_to_pending()
    {
        var verification = Verification();
        verification.TransitionTo(VerificationStatus.Pending, Now);
        verification.TransitionTo(VerificationStatus.ResubmissionRequested, Now);

        verification.TransitionTo(VerificationStatus.Pending, Now.AddDays(1)).IsSuccess.ShouldBeTrue();

        verification.Status.ShouldBe(VerificationStatus.Pending);
    }

    [Fact]
    public void Approved_can_only_expire()
    {
        var verification = Verification();
        verification.TransitionTo(VerificationStatus.Pending, Now);
        verification.TransitionTo(VerificationStatus.Approved, Now);

        verification.TransitionTo(VerificationStatus.Expired, Now.AddYears(1)).IsSuccess.ShouldBeTrue();
        verification.TransitionTo(VerificationStatus.Approved, Now.AddYears(2)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Provider_comment_is_truncated_to_1000_characters()
    {
        var verification = Verification();
        var comment = new string('x', 1_200);

        verification.ApplyProviderReview("RED", "FINAL", ["DOCUMENT_BAD"], comment, Now);

        verification.ProviderComment!.Length.ShouldBe(1000);
        verification.RejectLabels.ShouldBe(["DOCUMENT_BAD"]);
    }
}
