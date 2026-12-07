using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Audit.Infrastructure.Database;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using CoinBucket.Modules.Kyc.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Kyc;

/// <summary>
/// KYC user-facing flow (KYC-001/002): registration creates the Tier-0 applicant, email verification
/// unlocks Tier 1, submit starts a verification and the simulated decision runs the real processing path.
/// </summary>
[Collection(ApiCollection.Name)]
public class KycEndpointsTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Get_my_status_requires_authentication()
    {
        var client = factory.CreateHttpsClient();
        (await client.GetAsync("/api/kyc/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Register_creates_a_tier0_applicant()
    {
        var (_, userId) = await AuthenticatedClientAsync();

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KycDbContext>();
        var applicant = await db.Applicants.SingleAsync(a => a.UserId == userId, Ct);

        applicant.CurrentTier.ShouldBe(Tier.Tier0);
        applicant.EmailVerified.ShouldBeFalse();
        applicant.ProviderApplicantId.ShouldBeNull();
    }

    [Fact]
    public async Task Get_my_status_returns_the_callers_tier0_state()
    {
        var (client, _) = await AuthenticatedClientAsync();

        var status = await client.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);

        status.ShouldNotBeNull();
        status.Tier.ShouldBe(0);
        status.CurrentTier.ShouldBe("Tier0");
        status.Status.ShouldBe("none");
        status.EmailVerified.ShouldBeFalse();
        status.CanStartVerification.ShouldBeFalse();
        status.Verifications.ShouldBeEmpty();
    }

    [Fact]
    public async Task Email_verification_unlocks_tier1()
    {
        var (client, userId) = await AuthenticatedClientAsync();

        await PublishEmailVerifiedAsync(userId);

        var status = await client.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);

        status.ShouldNotBeNull();
        status.EmailVerified.ShouldBeTrue();
        status.NextTier.ShouldBe("Tier1");
        status.CanStartVerification.ShouldBeTrue();
    }

    [Fact]
    public async Task Submit_then_simulated_approval_grants_the_tier()
    {
        var (client, userId) = await AuthenticatedClientAsync();
        await PublishEmailVerifiedAsync(userId);

        var submit = await client.PostAsJsonAsync("/api/kyc/submit", new { tier = 1 }, Ct);
        submit.StatusCode.ShouldBe(HttpStatusCode.Created);
        var submitted = (await submit.Content.ReadFromJsonAsync<KycProfileResponse>(Ct))!;
        submitted.Status.ShouldBe("pending");
        submitted.ProviderReference.ShouldNotBeNullOrWhiteSpace();

        var simulate = await client.PostAsJsonAsync(
            "/api/kyc/simulate/decision",
            new { providerReference = submitted.ProviderReference, outcome = "approved" },
            Ct
        );
        simulate.StatusCode.ShouldBe(HttpStatusCode.OK);
        var decided = (await simulate.Content.ReadFromJsonAsync<KycProfileResponse>(Ct))!;
        decided.Status.ShouldBe("approved");
        decided.Tier.ShouldBe(1);
        decided.RecheckDueAt.ShouldNotBeNull();

        var status = await client.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);
        status.ShouldNotBeNull();
        status.Tier.ShouldBe(1);
        status.CurrentTier.ShouldBe("Tier1");
        status.Verifications.ShouldContain(v => v.Status == "Approved" && v.TargetTier == "Tier1");
    }

    [Fact]
    public async Task Invalid_transition_returns_the_error_and_leaves_the_database_unchanged()
    {
        var (client, userId) = await AuthenticatedClientAsync();
        await PublishEmailVerifiedAsync(userId);
        var submit = await client.PostAsJsonAsync("/api/kyc/submit", new { tier = 1 }, Ct);
        submit.StatusCode.ShouldBe(HttpStatusCode.Created);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KycDbContext>();
        var changer = scope.ServiceProvider.GetRequiredService<KycStatusChanger>();
        var verification = await db.Verifications.SingleAsync(v => v.UserId == userId, Ct);
        verification.Status.ShouldBe(VerificationStatus.Initiated);

        // Initiated -> Approved is not a legal transition.
        var result = await changer.TransitionAsync(
            verification,
            VerificationStatus.Approved,
            new KycActor(AuditActorType.User, userId),
            cancellationToken: Ct
        );

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Kyc.InvalidStatusTransition");

        db.ChangeTracker.Clear();
        var reloaded = await db.Verifications.AsNoTracking().SingleAsync(v => v.Id == verification.Id, Ct);
        reloaded.Status.ShouldBe(VerificationStatus.Initiated);
        reloaded.DecidedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Approval_writes_an_audit_entry_and_publishes_the_status_event()
    {
        var (client, userId) = await AuthenticatedClientAsync();
        await PublishEmailVerifiedAsync(userId);
        var submit = await client.PostAsJsonAsync("/api/kyc/submit", new { tier = 1 }, Ct);
        var submitted = (await submit.Content.ReadFromJsonAsync<KycProfileResponse>(Ct))!;

        var recorder = factory.Services.GetRequiredService<KycEventRecorder>();
        recorder.Reset();

        var simulate = await client.PostAsJsonAsync(
            "/api/kyc/simulate/decision",
            new { providerReference = submitted.ProviderReference, outcome = "approved" },
            Ct
        );
        simulate.StatusCode.ShouldBe(HttpStatusCode.OK);

        recorder.Events.ShouldContain(e =>
            e.UserId == userId && e.TargetTier == CoinBucket.Modules.Kyc.Contracts.KycTier.Tier1
        );

        await using var scope = factory.Services.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var entries = await audit.AuditEntries.AsNoTracking().Where(e => e.SubjectId == userId).ToListAsync(Ct);

        var statusEntries = entries.Where(e => e.Action == "kyc.verification.status_changed").ToList();
        statusEntries.ShouldNotBeEmpty();
        var approved = statusEntries.Single(e => e.AfterJson!.Contains("Approved"));
        approved.BeforeJson!.ShouldContain("Pending");
        approved.AfterJson!.ShouldContain("Approved");
        entries.ShouldContain(e => e.Action == "kyc.tier.changed");
    }

    [Fact]
    public async Task Submit_without_verified_email_is_a_prerequisite_conflict()
    {
        var (client, _) = await AuthenticatedClientAsync();

        var submit = await client.PostAsJsonAsync("/api/kyc/submit", new { tier = 1 }, Ct);

        submit.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await submit.Content.ReadFromJsonAsync<ProblemResponse>(Ct);
        problem!.Code.ShouldBe("Kyc.TierPrerequisiteMissing");
    }

    [Fact]
    public async Task Submit_for_invalid_tier_is_rejected()
    {
        var (client, _) = await AuthenticatedClientAsync();

        var submit = await client.PostAsJsonAsync("/api/kyc/submit", new { tier = 0 }, Ct);

        submit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Simulated_decision_on_foreign_reference_is_forbidden()
    {
        var (owner, ownerId) = await AuthenticatedClientAsync();
        await PublishEmailVerifiedAsync(ownerId);
        var submit = await owner.PostAsJsonAsync("/api/kyc/submit", new { tier = 1 }, Ct);
        var submitted = (await submit.Content.ReadFromJsonAsync<KycProfileResponse>(Ct))!;

        var (other, _) = await AuthenticatedClientAsync();
        var simulate = await other.PostAsJsonAsync(
            "/api/kyc/simulate/decision",
            new { providerReference = submitted.ProviderReference, outcome = "approved" },
            Ct
        );

        simulate.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Webhook_with_invalid_signature_is_unauthorized()
    {
        var client = factory.CreateHttpsClient();

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/kyc/webhook")
        {
            Content = new StringContent(
                """{"eventId":"evt-1","providerReference":"sim-x","outcome":"approved"}""",
                System.Text.Encoding.UTF8,
                "application/json"
            ),
        };
        request.Headers.Add("X-Signature", new string('0', 64));

        var response = await client.SendAsync(request, Ct);

        // Either 401 (bad signature — secret configured) or 400 (webhook disabled — empty secret); never 200.
        response.StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Admin_endpoints_require_kyc_admin_role()
    {
        var (client, _) = await AuthenticatedClientAsync();

        (await client.GetAsync("/api/kyc/admin/reviews", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/admin/kyc/limits", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Sumsub_webhook_with_invalid_signature_returns_401_and_changes_nothing()
    {
        var (client, userId) = await AuthenticatedClientAsync();
        await PublishEmailVerifiedAsync(userId);
        var submit = await client.PostAsJsonAsync("/api/kyc/verifications", new { targetTier = "Tier1" }, Ct);
        submit.StatusCode.ShouldBe(HttpStatusCode.Created);

        var payload = """
            {"type":"applicantReviewed","applicantId":"fake-x","externalUserId":"x","levelName":"basic-kyc-level","reviewResult":{"reviewAnswer":"GREEN"},"correlationId":"c1","createdAtMs":1}
            """;
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/kyc/webhooks/sumsub")
        {
            Content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-Payload-Digest-Alg", "HMAC_SHA256_HEX");
        request.Headers.Add("X-Payload-Digest", new string('0', 64));

        var response = await factory.CreateHttpsClient().SendAsync(request, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var status = await client.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);
        status!.CurrentTier.ShouldBe("Tier0");
    }

    [Fact]
    public async Task Sumsub_webhook_is_idempotent_for_duplicate_green_decision()
    {
        var (client, userId) = await AuthenticatedClientAsync();
        await PublishEmailVerifiedAsync(userId);
        var submit = await client.PostAsJsonAsync("/api/kyc/verifications", new { targetTier = "Tier1" }, Ct);
        submit.StatusCode.ShouldBe(HttpStatusCode.Created);

        string? providerApplicantId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<KycDbContext>();
            providerApplicantId = (await db.Applicants.SingleAsync(a => a.UserId == userId, Ct)).ProviderApplicantId;
        }
        providerApplicantId.ShouldNotBeNullOrWhiteSpace();

        var body = System.Text.Json.JsonSerializer.Serialize(
            new
            {
                type = "applicantReviewed",
                applicantId = providerApplicantId,
                externalUserId = userId.ToString("N"),
                levelName = "basic-kyc-level",
                reviewResult = new
                {
                    reviewAnswer = "GREEN",
                    reviewRejectType = (string?)null,
                    rejectLabels = Array.Empty<string>(),
                    clientComment = (string?)null,
                },
                correlationId = "corr-1",
                createdAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            }
        );
        using var hmac = new System.Security.Cryptography.HMACSHA256(
            System.Text.Encoding.UTF8.GetBytes("test-sumsub-webhook-secret")
        );
        var digest = Convert.ToHexStringLower(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(body)));

        async Task<HttpResponseMessage> SendAsync()
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/kyc/webhooks/sumsub")
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
            };
            req.Headers.Add("X-Payload-Digest-Alg", "HMAC_SHA256_HEX");
            req.Headers.Add("X-Payload-Digest", digest);
            return await factory.CreateHttpsClient().SendAsync(req, Ct);
        }

        var r1 = await SendAsync();
        var b1 = await r1.Content.ReadAsStringAsync(Ct);
        r1.StatusCode.ShouldBe(HttpStatusCode.OK, b1);
        var r2 = await SendAsync();
        var b2 = await r2.Content.ReadAsStringAsync(Ct);
        r2.StatusCode.ShouldBe(HttpStatusCode.OK, b2);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var audit = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var tierChanges = await audit
                .AuditEntries.AsNoTracking()
                .CountAsync(e => e.SubjectId == userId && e.Action == "kyc.tier.changed", Ct);
            tierChanges.ShouldBe(1);
        }

        var status = await client.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);
        status!.CurrentTier.ShouldBe("Tier1");
    }

    [Fact]
    public async Task Sumsub_red_retry_then_resubmit_changes_status_as_expected()
    {
        var (client, userId) = await AuthenticatedClientAsync();
        await PublishEmailVerifiedAsync(userId);
        await client.PostAsJsonAsync("/api/kyc/verifications", new { targetTier = "Tier1" }, Ct);

        string? providerApplicantId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<KycDbContext>();
            providerApplicantId = (await db.Applicants.SingleAsync(a => a.UserId == userId, Ct)).ProviderApplicantId;
        }

        async Task SendDecisionAsync(string rejectType)
        {
            var body = System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    type = "applicantReviewed",
                    applicantId = providerApplicantId,
                    externalUserId = userId.ToString("N"),
                    levelName = "basic-kyc-level",
                    reviewResult = new
                    {
                        reviewAnswer = "RED",
                        reviewRejectType = rejectType,
                        rejectLabels = new[] { "DOC_BAD" },
                        clientComment = "bad doc",
                    },
                    correlationId = Guid.NewGuid().ToString("N"),
                    createdAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                }
            );
            using var hmac = new System.Security.Cryptography.HMACSHA256(
                System.Text.Encoding.UTF8.GetBytes("test-sumsub-webhook-secret")
            );
            var digest = Convert.ToHexStringLower(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(body)));
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/kyc/webhooks/sumsub")
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
            };
            req.Headers.Add("X-Payload-Digest-Alg", "HMAC_SHA256_HEX");
            req.Headers.Add("X-Payload-Digest", digest);
            (await factory.CreateHttpsClient().SendAsync(req, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await SendDecisionAsync("RETRY");
        var afterRetry = await client.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);
        afterRetry!.Verifications.First().Status.ShouldBe("ResubmissionRequested");

        var restart = await client.PostAsJsonAsync("/api/kyc/verifications", new { targetTier = "Tier1" }, Ct);
        restart.StatusCode.ShouldBe(HttpStatusCode.OK);

        await SendDecisionAsync("FINAL");
        var afterFinal = await client.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);
        afterFinal!.CurrentTier.ShouldBe("Tier0");
        afterFinal.Verifications.ShouldContain(v => v.Status == "Rejected");
    }

    private async Task PublishEmailVerifiedAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var eventBus = scope.ServiceProvider.GetRequiredService<IEventBus>();
        await eventBus.PublishAsync(
            new UserEmailVerifiedIntegrationEvent(Guid.CreateVersion7(), TimeProvider.System.GetUtcNow(), userId),
            Ct
        );
    }

    private async Task<(HttpClient Client, Guid UserId)> AuthenticatedClientAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"kyc-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Kay",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth.User.Id);
    }

    private sealed record KycMeResponse(
        Guid UserId,
        int Tier,
        string Status,
        string? ProviderReference,
        DateTimeOffset? SubmittedAt,
        DateTimeOffset? DecidedAt,
        string? RejectionReason,
        DateTimeOffset? RecheckDueAt,
        string CurrentTier,
        bool EmailVerified,
        DateTimeOffset? TierExpiresAt,
        string? NextTier,
        bool CanStartVerification,
        IReadOnlyList<KycVerificationResponse> Verifications
    );

    private sealed record KycVerificationResponse(
        Guid Id,
        string TargetTier,
        string Status,
        IReadOnlyList<string> RejectLabels,
        string? ProviderComment,
        DateTimeOffset? SubmittedAt,
        DateTimeOffset? DecidedAt,
        DateTimeOffset? ExpiresAt
    );

    private sealed record KycProfileResponse(
        Guid UserId,
        int Tier,
        string Status,
        string? ProviderReference,
        DateTimeOffset? SubmittedAt,
        DateTimeOffset? DecidedAt,
        string? RejectionReason,
        DateTimeOffset? RecheckDueAt
    );

    private sealed record ProblemResponse(string? Code);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

    private sealed record UserResponse(Guid Id);
}
