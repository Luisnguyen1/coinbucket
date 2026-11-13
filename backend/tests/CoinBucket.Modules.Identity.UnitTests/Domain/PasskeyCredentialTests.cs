using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.UnitTests.Domain;

public class PasskeyCredentialTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    private static PasskeyCredential Create(uint signCount = 0) =>
        PasskeyCredential.Create(
            Guid.NewGuid(),
            [1, 2, 3, 4],
            [5, 6, 7, 8],
            signCount,
            ["usb", "hybrid"],
            "  YubiKey 5  ",
            Now
        );

    [Fact]
    public void Create_trims_the_label_and_stores_material_verbatim()
    {
        var credential = Create();

        credential.Label.ShouldBe("YubiKey 5");
        credential.CredentialId.ShouldBe([1, 2, 3, 4]);
        credential.PublicKey.ShouldBe([5, 6, 7, 8]);
        credential.Transports.ShouldBe(["usb", "hybrid"]);
        credential.SignCount.ShouldBe((uint)0);
        credential.CreatedAt.ShouldBe(Now);
        credential.LastUsedAt.ShouldBeNull();
        credential.IsRevoked.ShouldBeFalse();
    }

    [Fact]
    public void MarkUsed_advances_counter_and_stamps_last_used()
    {
        var credential = Create(signCount: 10);

        credential.MarkUsed(11, Now.AddMinutes(5));

        credential.SignCount.ShouldBe((uint)11);
        credential.LastUsedAt.ShouldBe(Now.AddMinutes(5));
    }

    [Theory]
    [InlineData(10u, 9u)] // counter moved backwards
    [InlineData(10u, 10u)] // counter stood still
    public void Counter_regression_or_standstill_with_both_set_suspects_clone(uint stored, uint reported)
    {
        Create(signCount: stored).IsCloneSuspected(reported).ShouldBeTrue();
    }

    [Theory]
    [InlineData(10u, 11u)] // normal progression
    [InlineData(0u, 0u)] // authenticator without a counter (e.g. some passkey syncers)
    [InlineData(0u, 5u)] // first counter value after zero
    [InlineData(5u, 0u)] // authenticator dropped counter support mid-life: cannot tell
    public void Normal_progression_or_unknown_counter_is_not_a_clone(uint stored, uint reported)
    {
        Create(signCount: stored).IsCloneSuspected(reported).ShouldBeFalse();
    }

    [Fact]
    public void Revoke_is_idempotent()
    {
        var credential = Create();

        credential.Revoke(Now.AddHours(1));
        var revokedAt = credential.RevokedAt;
        credential.IsRevoked.ShouldBeTrue();

        credential.Revoke(Now.AddHours(2));
        credential.RevokedAt.ShouldBe(revokedAt);
    }
}
