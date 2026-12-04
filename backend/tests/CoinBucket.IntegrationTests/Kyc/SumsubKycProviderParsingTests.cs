using System.Net;
using System.Text;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Infrastructure;
using CoinBucket.Modules.Kyc.Infrastructure.Providers.Sumsub;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CoinBucket.IntegrationTests.Kyc;

/// <summary>
/// Pure provider tests (no host, no containers): Sumsub returns no access-token expiry, and review
/// JSON uses string enums plus per-document expiry dates.
/// </summary>
public class SumsubKycProviderParsingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateAccessToken_uses_configured_ttl_because_sumsub_returns_no_expiry()
    {
        var provider = CreateProvider("""{"token":"tok"}""");

        var result = await provider.CreateAccessTokenAsync(
            Guid.CreateVersion7(),
            "basic-kyc-level",
            CancellationToken.None
        );

        result.IsSuccess.ShouldBeTrue();
        result.Value.Token.ShouldBe("tok");
        result.Value.ExpiresAt.ShouldBe(Now.AddSeconds(600));
    }

    [Fact]
    public async Task GetApplicantReview_parses_string_review_answer_and_document_expiry()
    {
        var provider = CreateProvider(
            """
            {
              "id":"app-1",
              "externalUserId":"user-1",
              "levelName":"basic-kyc-level",
              "reviewResult":{"reviewStatus":"completed","reviewAnswer":"GREEN"},
              "createdAtMs":"1700000000000",
              "info":{"idDocs":[{"idDocType":"PASSPORT","validUntil":"2030-05-01"},{"idDocType":"SELFIE","validUntil":null}]}
            }
            """
        );

        var result = await provider.GetApplicantReviewAsync("app-1", CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ReviewAnswer.ShouldBe("GREEN");
        result.Value.ReviewStatus.ShouldBe(ProviderReviewStatus.Completed);
        result.Value.DocumentValidUntil.ShouldBe(new DateTimeOffset(2030, 5, 1, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void ValidityFor_returns_tier_specific_windows()
    {
        var options = new KycRecheckOptions();

        options.ValidityFor(Tier.Tier1).ShouldBe(TimeSpan.FromDays(730));
        options.ValidityFor(Tier.Tier2).ShouldBe(TimeSpan.FromDays(365));
    }

    private static SumsubKycProvider CreateProvider(string json)
    {
        var http = new HttpClient(new StubHandler(json)) { BaseAddress = new Uri("https://api.sumsub.com") };
        return new SumsubKycProvider(
            http,
            Options.Create(new SumsubOptions { AccessTokenTtlSeconds = 600 }),
            new FixedTimeProvider(Now),
            NullLogger<SumsubKycProvider>.Instance
        );
    }

    private sealed class StubHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                }
            );
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
