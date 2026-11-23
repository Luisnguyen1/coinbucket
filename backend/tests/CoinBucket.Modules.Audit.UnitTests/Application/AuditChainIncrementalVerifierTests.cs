using CoinBucket.Modules.Audit.Application.AuditTrail;
using CoinBucket.Modules.Audit.Domain;
using CoinBucket.Modules.Audit.Domain.AuditTrail;

namespace CoinBucket.Modules.Audit.UnitTests.Application;

public class AuditChainIncrementalVerifierTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static AuditEntry Entry(int index, string previousHash) =>
        AuditEntry.Create(
            Guid.CreateVersion7(),
            T0.AddMinutes(index),
            AuditActorType.Admin,
            Guid.NewGuid(),
            $"Audit.Event{index}",
            null,
            null,
            null,
            null,
            null,
            null,
            previousHash
        );

    [Fact]
    public void Verifies_streamed_chain_and_reports_head_and_count()
    {
        var verifier = new AuditChainIncrementalVerifier();
        var previous = AuditChainVerifier.GenesisPreviousHash;
        AuditEntry last = null!;

        for (var i = 0; i < 3; i++)
        {
            last = Entry(i, previous);
            verifier.VerifyNext(last).IsValid.ShouldBeTrue();
            previous = last.Hash;
        }

        var final = verifier.Finish(3);

        final.IsValid.ShouldBeTrue();
        final.HeadHash.ShouldBe(last.Hash);
        final.EntryCount.ShouldBe(3);
    }

    [Fact]
    public void Stops_on_broken_link()
    {
        var verifier = new AuditChainIncrementalVerifier();
        var first = Entry(0, AuditChainVerifier.GenesisPreviousHash);
        verifier.VerifyNext(first).IsValid.ShouldBeTrue();

        var forged = Entry(1, new string('a', 64));
        var broken = verifier.VerifyNext(forged);

        broken.IsValid.ShouldBeFalse();
        broken.FirstBrokenEntryId.ShouldBe(forged.Id);
        broken.ExpectedHash.ShouldBe(first.Hash);
    }
}

public class AccountClosureTests
{
    [Fact]
    public void Confirmation_text_is_explicit_uppercase_phrase()
    {
        AccountClosure.ConfirmationText.ShouldBe("CLOSE MY ACCOUNT");
    }
}
