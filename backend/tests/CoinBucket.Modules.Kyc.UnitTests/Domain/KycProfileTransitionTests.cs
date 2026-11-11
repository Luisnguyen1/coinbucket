using CoinBucket.Modules.Kyc.Domain.Profiles;

namespace CoinBucket.Modules.Kyc.UnitTests.Domain;

public class KycProfileTransitionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Recheck = TimeSpan.FromDays(365);

    private static KycProfile PendingProfile() => KycProfile.Create(Guid.NewGuid(), KycTier.Tier1, "sim-1", Now);

    [Fact]
    public void Create_starts_pending_with_reference_and_timestamps()
    {
        var profile = PendingProfile();

        profile.Status.ShouldBe(KycStatus.Pending);
        profile.Tier.ShouldBe(KycTier.Tier1);
        profile.ProviderReference.ShouldBe("sim-1");
        profile.SubmittedAt.ShouldBe(Now);
        profile.EffectiveTier.ShouldBe(KycTier.Tier0); // not approved yet
    }

    [Fact]
    public void Approve_from_pending_grants_tier_and_sets_recheck_due()
    {
        var profile = PendingProfile();

        profile.Approve(Now, Recheck);

        profile.Status.ShouldBe(KycStatus.Approved);
        profile.EffectiveTier.ShouldBe(KycTier.Tier1);
        profile.RecheckDueAt.ShouldBe(Now + Recheck);
        profile.RejectionReason.ShouldBeNull();
    }

    [Fact]
    public void Reject_from_pending_stores_reason_and_clears_tier()
    {
        var profile = PendingProfile();

        profile.Reject(Now, "Document unreadable");

        profile.Status.ShouldBe(KycStatus.Rejected);
        profile.RejectionReason.ShouldBe("Document unreadable");
        profile.RecheckDueAt.ShouldBeNull();
        profile.EffectiveTier.ShouldBe(KycTier.Tier0);
    }

    [Fact]
    public void MarkInReview_moves_pending_to_in_review()
    {
        var profile = PendingProfile();

        profile.MarkInReview(Now);

        profile.Status.ShouldBe(KycStatus.InReview);
    }

    [Fact]
    public void Approve_from_in_review_succeeds()
    {
        var profile = PendingProfile();
        profile.MarkInReview(Now);

        profile.Approve(Now, Recheck, decidedBy: Guid.NewGuid());

        profile.Status.ShouldBe(KycStatus.Approved);
        profile.DecidedBy.ShouldNotBeNull();
    }

    [Fact]
    public void Resubmit_is_allowed_after_rejection_and_resets_decision_fields()
    {
        var profile = PendingProfile();
        profile.Reject(Now, "Nope");

        profile.Submit(KycTier.Tier2, "sim-2", Now.AddDays(1));

        profile.Status.ShouldBe(KycStatus.Pending);
        profile.Tier.ShouldBe(KycTier.Tier2);
        profile.ProviderReference.ShouldBe("sim-2");
        profile.RejectionReason.ShouldBeNull();
        profile.DecidedAt.ShouldBeNull();
    }

    [Fact]
    public void Resubmit_from_approved_upgrades_the_tier()
    {
        var profile = PendingProfile();
        profile.Approve(Now, Recheck);

        profile.Submit(KycTier.Tier2, "sim-3", Now.AddDays(30));

        profile.Status.ShouldBe(KycStatus.Pending);
        profile.Tier.ShouldBe(KycTier.Tier2);
    }

    [Fact]
    public void MarkExpired_only_from_approved_and_drops_effective_tier()
    {
        var profile = PendingProfile();
        profile.Approve(Now, Recheck);

        profile.MarkExpired(Now.AddDays(400));

        profile.Status.ShouldBe(KycStatus.Expired);
        profile.EffectiveTier.ShouldBe(KycTier.Tier0);
        profile.RecheckDueAt.ShouldBeNull();
    }

    [Theory]
    [InlineData(KycStatus.Pending)]
    [InlineData(KycStatus.InReview)]
    public void Submit_while_in_flight_throws(KycStatus inFlight)
    {
        var profile = PendingProfile();
        if (inFlight == KycStatus.InReview)
        {
            profile.MarkInReview(Now);
        }

        Should.Throw<InvalidOperationException>(() => profile.Submit(KycTier.Tier1, "sim-x", Now));
    }

    [Fact]
    public void MarkExpired_from_pending_throws()
    {
        var profile = PendingProfile();

        Should.Throw<InvalidOperationException>(() => profile.MarkExpired(Now));
    }

    [Fact]
    public void IsDueForRecheck_only_when_approved_and_past_due()
    {
        var profile = PendingProfile();

        profile.IsDueForRecheck(Now).ShouldBeFalse();

        profile.Approve(Now, Recheck);
        profile.IsDueForRecheck(Now.AddDays(364)).ShouldBeFalse();
        profile.IsDueForRecheck(Now.AddDays(366)).ShouldBeTrue();
    }
}
