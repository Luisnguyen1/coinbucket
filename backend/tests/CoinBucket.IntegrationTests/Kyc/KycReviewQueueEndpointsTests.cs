using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Audit.Infrastructure.Database;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using CoinBucket.Modules.Kyc.Infrastructure.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Kyc;

/// <summary>KYC-004 acceptance: manual review queue claim, notes, decisions, concurrency and 403.</summary>
[Collection(ApiCollection.Name)]
public class KycReviewQueueEndpointsTests(ApiFactory factory)
{
    private const string Password = "Review-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task In_review_verification_appears_in_queue()
    {
        var (admin, _) = await AdminClientAsync();
        var (_, userId) = await UserClientAsync();
        var verificationId = await SeedInReviewVerificationAsync(userId);

        var queue = await admin.GetFromJsonAsync<PagedResponse<QueueItem>>(
            "/api/admin/kyc/reviews?status=InReview&page=1&pageSize=25",
            Ct
        );

        queue.ShouldNotBeNull();
        queue.Items.ShouldContain(i => i.VerificationId == verificationId && i.Status == "InReview");
    }

    [Fact]
    public async Task Second_claim_within_window_returns_409()
    {
        var (adminA, _) = await AdminClientAsync();
        var (adminB, _) = await AdminClientAsync();
        var (_, userId) = await UserClientAsync();
        var verificationId = await SeedInReviewVerificationAsync(userId);

        var first = await adminA.PostAsync($"/api/admin/kyc/reviews/{verificationId}/claim", null, Ct);
        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var second = await adminB.PostAsync($"/api/admin/kyc/reviews/{verificationId}/claim", null, Ct);
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await second.Content.ReadFromJsonAsync<ProblemResponse>(Ct);
        problem!.Code.ShouldBe("Kyc.ReviewAlreadyClaimed");
    }

    [Fact]
    public async Task Approve_grants_tier_and_writes_reasoned_audit()
    {
        var (admin, adminId) = await AdminClientAsync();
        var (userClient, userId) = await UserClientAsync();
        var verificationId = await SeedInReviewVerificationAsync(userId);

        var response = await admin.PostAsJsonAsync(
            $"/api/admin/kyc/reviews/{verificationId}/approve",
            new { reason = "documents verified by compliance" },
            Ct
        );
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var me = await userClient.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);
        me.ShouldNotBeNull();
        me.CurrentTier.ShouldBe("Tier1");

        await using var scope = factory.Services.CreateAsyncScope();
        var audit = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var entry = await audit
            .AuditEntries.AsNoTracking()
            .Where(e => e.SubjectId == userId && e.Action == "kyc.verification.status_changed")
            .OrderByDescending(e => e.Id)
            .FirstOrDefaultAsync(Ct);

        entry.ShouldNotBeNull();
        entry.ActorUserId.ShouldBe(adminId);
        entry.AfterJson.ShouldNotBeNull();
        entry.AfterJson!.ShouldContain("Approved");
        entry.AfterJson!.ShouldContain("documents verified by compliance");
    }

    [Fact]
    public async Task Reject_with_resubmission_allows_user_to_start_again()
    {
        var (admin, _) = await AdminClientAsync();
        var (userClient, userId) = await UserClientAsync();
        var verificationId = await SeedInReviewVerificationAsync(userId);

        var response = await admin.PostAsJsonAsync(
            $"/api/admin/kyc/reviews/{verificationId}/reject",
            new
            {
                reason = "document unreadable please retry",
                allowResubmission = true,
            },
            Ct
        );
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var me = await userClient.GetFromJsonAsync<KycMeResponse>("/api/kyc/me", Ct);
        me.ShouldNotBeNull();
        me.CurrentTier.ShouldBe("Tier0");
        me.Verifications.ShouldContain(v => v.Id == verificationId && v.Status == "ResubmissionRequested");

        // Resubmission is the same active verification; starting again returns a fresh token for it.
        var restart = await userClient.PostAsJsonAsync("/api/kyc/verifications", new { targetTier = "Tier1" }, Ct);
        restart.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Concurrent_decisions_allow_only_one()
    {
        var (adminA, _) = await AdminClientAsync();
        var (adminB, _) = await AdminClientAsync();
        var (_, userId) = await UserClientAsync();
        var verificationId = await SeedInReviewVerificationAsync(userId);

        var body = new
        {
            reason = "manual review decision race",
            note = "checked",
        };

        var tasks = new[]
        {
            adminA.PostAsJsonAsync($"/api/admin/kyc/reviews/{verificationId}/approve", body, Ct),
            adminB.PostAsJsonAsync($"/api/admin/kyc/reviews/{verificationId}/approve", body, Ct),
        };

        var responses = await Task.WhenAll(tasks);
        responses.Count(r => r.StatusCode == HttpStatusCode.NoContent).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(1);

        var conflict = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        var problem = await conflict.Content.ReadFromJsonAsync<ProblemResponse>(Ct);
        problem!.Code.ShouldBeOneOf("Kyc.ConcurrentUpdate", "Kyc.InvalidStatusTransition");
    }

    [Fact]
    public async Task Non_admin_user_gets_403_for_review_endpoints()
    {
        var (user, _) = await UserClientAsync();
        var verificationId = Guid.NewGuid();

        (await user.GetAsync("/api/admin/kyc/reviews", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.GetAsync($"/api/admin/kyc/reviews/{verificationId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.PostAsync($"/api/admin/kyc/reviews/{verificationId}/claim", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Forbidden
        );
        (
            await user.PostAsJsonAsync(
                $"/api/admin/kyc/reviews/{verificationId}/notes",
                new { note = "x" },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (
            await user.PostAsJsonAsync(
                $"/api/admin/kyc/reviews/{verificationId}/approve",
                new { reason = "long enough reason" },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (
            await user.PostAsJsonAsync(
                $"/api/admin/kyc/reviews/{verificationId}/reject",
                new { reason = "long enough reason", allowResubmission = true },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await user.GetAsync($"/api/admin/kyc/users/{Guid.NewGuid()}", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Forbidden
        );
    }

    private async Task<Guid> SeedInReviewVerificationAsync(Guid userId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KycDbContext>();
        var applicant = await db.Applicants.SingleAsync(a => a.UserId == userId, Ct);
        var now = TimeProvider.System.GetUtcNow();
        applicant.MarkEmailVerified(now);

        var verification = KycVerification.Create(
            applicant.Id,
            applicant.UserId,
            Tier.Tier1,
            "sumsub",
            "basic-kyc-level",
            now.AddMinutes(-10)
        );
        verification.TransitionTo(VerificationStatus.Pending, now.AddMinutes(-9));
        verification.TransitionTo(VerificationStatus.InReview, now.AddMinutes(-8));
        verification.ApplyProviderReview("YELLOW", null, ["DOC_BAD"], "needs manual review", now.AddMinutes(-8));
        db.Verifications.Add(verification);
        await db.SaveChangesAsync(Ct);
        return verification.Id;
    }

    private async Task<(HttpClient Client, Guid UserId)> AdminClientAsync()
    {
        var email = $"kyc-review-admin-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateHttpsClient();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Review Admin",
            },
            Ct
        );
        register.IsSuccessStatusCode.ShouldBeTrue();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = await users.FindByEmailAsync(email);
            user.ShouldNotBeNull();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            if (!await roles.RoleExistsAsync("kyc-admin"))
            {
                (await roles.CreateAsync(new IdentityRole<Guid>("kyc-admin"))).Succeeded.ShouldBeTrue();
            }

            (await users.AddToRoleAsync(user, "kyc-admin")).Succeeded.ShouldBeTrue();
        }

        var auth = await LoginAsync(client, email);
        return (client, auth.User.Id);
    }

    private async Task<(HttpClient Client, Guid UserId)> UserClientAsync()
    {
        var email = $"kyc-review-user-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateHttpsClient();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Review User",
            },
            Ct
        );
        register.IsSuccessStatusCode.ShouldBeTrue();
        var auth = await LoginAsync(client, email);
        return (client, auth.User.Id);
    }

    private async Task<AuthResponse> LoginAsync(HttpClient client, string email)
    {
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return auth;
    }

    private sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

    private sealed record QueueItem(
        Guid VerificationId,
        Guid UserId,
        string TargetTier,
        string Status,
        DateTimeOffset? SubmittedAt,
        int WaitingMinutes,
        Guid? AssignedReviewerId,
        IReadOnlyList<string> RejectLabels
    );

    private sealed record ProblemResponse(string? Code);

    private sealed record KycMeResponse(string CurrentTier, bool CanStartVerification, IReadOnlyList<VItem> Verifications);

    private sealed record VItem(Guid Id, string Status);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

    private sealed record UserResponse(Guid Id);
}
