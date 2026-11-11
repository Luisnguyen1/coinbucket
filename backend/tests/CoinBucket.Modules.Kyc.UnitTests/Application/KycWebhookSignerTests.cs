using System.Text;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Webhooks;

namespace CoinBucket.Modules.Kyc.UnitTests.Application;

public class KycWebhookSignerTests
{
    private const string Secret = "unit-test-secret";
    private static readonly byte[] Body = Encoding.UTF8.GetBytes(
        """{"eventId":"e1","providerReference":"sim-1","outcome":"approved"}"""
    );

    [Fact]
    public void Sign_then_verify_round_trips()
    {
        var signature = KycWebhookSigner.Sign(Secret, Body);

        KycWebhookSigner.Verify(Secret, Body, signature).ShouldBeTrue();
    }

    [Fact]
    public void Verify_accepts_sha256_prefixed_signature()
    {
        var signature = $"sha256={KycWebhookSigner.Sign(Secret, Body)}";

        KycWebhookSigner.Verify(Secret, Body, signature).ShouldBeTrue();
    }

    [Fact]
    public void Verify_rejects_tampered_body()
    {
        var signature = KycWebhookSigner.Sign(Secret, Body);
        var tampered = Encoding.UTF8.GetBytes("""{"eventId":"e1","providerReference":"sim-1","outcome":"rejected"}""");

        KycWebhookSigner.Verify(Secret, tampered, signature).ShouldBeFalse();
    }

    [Fact]
    public void Verify_rejects_wrong_secret_or_signature()
    {
        var signature = KycWebhookSigner.Sign(Secret, Body);

        KycWebhookSigner.Verify("other-secret", Body, signature).ShouldBeFalse();
        KycWebhookSigner.Verify(Secret, Body, new string('0', 64)).ShouldBeFalse();
    }

    [Fact]
    public void Verify_fails_when_secret_is_empty_or_header_missing()
    {
        KycWebhookSigner.Verify("", Body, KycWebhookSigner.Sign("", Body)).ShouldBeFalse();
        KycWebhookSigner.Verify(Secret, Body, null).ShouldBeFalse();
    }

    [Theory]
    [InlineData("approved", KycProviderOutcome.Approved)]
    [InlineData("REJECTED", KycProviderOutcome.Rejected)]
    [InlineData("review", KycProviderOutcome.ReviewNeeded)]
    [InlineData("review_needed", KycProviderOutcome.ReviewNeeded)]
    [InlineData("nonsense", KycProviderOutcome.Init)]
    [InlineData("", KycProviderOutcome.Init)]
    public void ParseOutcome_maps_provider_vocabulary(string input, KycProviderOutcome expected)
    {
        KycWebhookSigner.ParseOutcome(input).ShouldBe(expected);
    }
}
