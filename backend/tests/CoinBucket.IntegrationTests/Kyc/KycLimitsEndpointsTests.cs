using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Audit.Infrastructure.Database;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Infrastructure.Database;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Kyc;

/// <summary>
/// KYC-003 acceptance: runtime-editable tier caps, idempotent consumption, atomic concurrent consumption,
/// monotonicity validation and before/after auditing. Tests restore the caps they change.
/// </summary>
[Collection(ApiCollection.Name)]
public class KycLimitsEndpointsTests(ApiFactory factory)
{
    private const string Password = "Limits-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_change_is_used_immediately_by_the_in_process_api()
    {
        var (admin, _) = await AdminClientAsync();
        var original = await GetCapAsync(admin, "Tier1", "Trade", "Daily");

        try
        {
            (await PutLimitAsync(admin, "Tier1", "Trade", "Daily", "123", "tighten trade")).StatusCode.ShouldBe(
                HttpStatusCode.OK
            );

            var (_, userId) = await UserClientAsync();
            await SeedTierAsync(userId, Tier.Tier1);

            await using var scope = factory.Services.CreateAsyncScope();
            var kyc = scope.ServiceProvider.GetRequiredService<IKycApi>();

            (await kyc.CheckLimitAsync(userId, KycLimitOperation.Trade, 100m, Ct)).IsSuccess.ShouldBeTrue();
            var denied = await kyc.CheckLimitAsync(userId, KycLimitOperation.Trade, 124m, Ct);
            denied.IsFailure.ShouldBeTrue();
            denied.Error.Code.ShouldBe("Kyc.LimitExceeded");
        }
        finally
        {
            await PutLimitAsync(admin, "Tier1", "Trade", "Daily", original, "restore");
        }
    }

    [Fact]
    public async Task Consume_with_the_same_reference_deducts_once()
    {
        var (admin, _) = await AdminClientAsync();
        var original = await GetCapAsync(admin, "Tier1", "Deposit", "Daily");
        var reference = $"idem-{Guid.NewGuid():N}";

        try
        {
            (await PutLimitAsync(admin, "Tier1", "Deposit", "Daily", "1000", "test cap")).StatusCode.ShouldBe(
                HttpStatusCode.OK
            );
            var (_, userId) = await UserClientAsync();
            await SeedTierAsync(userId, Tier.Tier1);

            await using var scope = factory.Services.CreateAsyncScope();
            var kyc = scope.ServiceProvider.GetRequiredService<IKycApi>();
            (await kyc.ConsumeLimitAsync(userId, KycLimitOperation.Deposit, 100m, reference, Ct)).IsSuccess.ShouldBe(
                true
            );
            (await kyc.ConsumeLimitAsync(userId, KycLimitOperation.Deposit, 100m, reference, Ct)).IsSuccess.ShouldBe(
                true
            );

            var limits = await kyc.GetLimitsAsync(userId, Ct);
            limits.Single(l => l.Operation == "Deposit" && l.Period == "Daily").UsedAmountUsd.ShouldBe("100");
        }
        finally
        {
            await PutLimitAsync(admin, "Tier1", "Deposit", "Daily", original, "restore");
        }
    }

    [Fact]
    public async Task Parallel_consumption_never_exceeds_the_cap()
    {
        var (admin, _) = await AdminClientAsync();
        var original = await GetCapAsync(admin, "Tier1", "Deposit", "Daily");

        try
        {
            (await PutLimitAsync(admin, "Tier1", "Deposit", "Daily", "1000", "concurrency cap")).StatusCode.ShouldBe(
                HttpStatusCode.OK
            );
            var (_, userId) = await UserClientAsync();
            await SeedTierAsync(userId, Tier.Tier1);

            var tasks = Enumerable
                .Range(0, 50)
                .Select(async _ =>
                {
                    await using var scope = factory.Services.CreateAsyncScope();
                    var kyc = scope.ServiceProvider.GetRequiredService<IKycApi>();
                    return await kyc.ConsumeLimitAsync(
                        userId,
                        KycLimitOperation.Deposit,
                        100m,
                        $"conc-{Guid.NewGuid():N}",
                        Ct
                    );
                })
                .ToList();

            var results = await Task.WhenAll(tasks);
            results.Count(r => r.IsSuccess).ShouldBe(10);
            results.Count(r => r.IsFailure && r.Error.Code == "Kyc.LimitExceeded").ShouldBe(40);

            await using var verify = factory.Services.CreateAsyncScope();
            var kycDb = verify.ServiceProvider.GetRequiredService<KycDbContext>();
            var used = await kycDb
                .LimitUsages.AsNoTracking()
                .Where(u =>
                    u.UserId == userId && u.Operation == LimitOperation.Deposit && u.Period == LimitPeriod.Daily
                )
                .SumAsync(u => u.UsedAmountUsd, Ct);
            used.ShouldBe(1000m);
        }
        finally
        {
            await PutLimitAsync(admin, "Tier1", "Deposit", "Daily", original, "restore");
        }
    }

    [Fact]
    public async Task A_non_monotonic_update_is_rejected_and_a_valid_one_is_audited()
    {
        var (admin, adminId) = await AdminClientAsync();
        var original = await GetCapAsync(admin, "Tier1", "Trade", "Daily");

        try
        {
            var invalid = await PutLimitAsync(admin, "Tier2", "Trade", "Daily", "100", "below tier 1");
            invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            var problem = await invalid.Content.ReadFromJsonAsync<ProblemResponse>(Ct);
            problem!.Code.ShouldBe("General.Validation");

            var valid = await PutLimitAsync(admin, "Tier1", "Trade", "Daily", "60000", "raise tier 1");
            valid.StatusCode.ShouldBe(HttpStatusCode.OK);

            await using var scope = factory.Services.CreateAsyncScope();
            var audit = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var entry = await audit
                .AuditEntries.AsNoTracking()
                .Where(e => e.Action == "kyc.limits.updated" && e.ActorUserId == adminId)
                .OrderByDescending(e => e.Id)
                .FirstOrDefaultAsync(Ct);

            entry.ShouldNotBeNull();
            entry.BeforeJson.ShouldNotBeNullOrWhiteSpace();
            entry.AfterJson!.ShouldContain("60000");
            entry.AfterJson!.ShouldContain("raise tier 1");
        }
        finally
        {
            await PutLimitAsync(admin, "Tier1", "Trade", "Daily", original, "restore");
        }
    }

    [Fact]
    public async Task My_limits_requires_authentication_and_returns_the_caller_caps()
    {
        (await factory.CreateHttpsClient().GetAsync("/api/kyc/me/limits", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );

        var (client, userId) = await UserClientAsync();
        await SeedTierAsync(userId, Tier.Tier1);

        var limits = await client.GetFromJsonAsync<List<MyLimitRow>>("/api/kyc/me/limits", Ct);
        limits.ShouldNotBeNull();
        limits.Count.ShouldBe(6);
        limits.ShouldContain(l => l.Operation == "Withdrawal" && l.Period == "Daily" && l.MaxAmountUsd == "5000");
    }

    private async Task SeedTierAsync(Guid userId, Tier tier)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KycDbContext>();
        var applicant = await db.Applicants.SingleAsync(a => a.UserId == userId, Ct);
        var now = TimeProvider.System.GetUtcNow();
        applicant.MarkEmailVerified(now);
        if (tier != Tier.Tier0)
        {
            applicant.GrantTier(tier, null, now);
        }

        await db.SaveChangesAsync(Ct);
    }

    private static async Task<string?> GetCapAsync(HttpClient admin, string tier, string operation, string period)
    {
        var rows = await admin.GetFromJsonAsync<List<TierLimitRow>>("/api/admin/kyc/limits", Ct);
        return rows!.Single(r => r.Tier == tier && r.Operation == operation && r.Period == period).MaxAmountUsd;
    }

    private static Task<HttpResponseMessage> PutLimitAsync(
        HttpClient admin,
        string tier,
        string operation,
        string period,
        string? maxAmountUsd,
        string reason
    ) =>
        admin.PutAsJsonAsync(
            "/api/admin/kyc/limits",
            new
            {
                limits = new[]
                {
                    new
                    {
                        tier,
                        operation,
                        period,
                        maxAmountUsd,
                    },
                },
                reason,
            },
            Ct
        );

    private async Task<(HttpClient Client, Guid UserId)> AdminClientAsync()
    {
        var email = $"kyc-admin-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateHttpsClient();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "KYC Admin",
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
        var email = $"kyc-limits-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateHttpsClient();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Limits User",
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

    private sealed record TierLimitRow(
        string Tier,
        string Operation,
        string Period,
        string? MaxAmountUsd,
        DateTimeOffset UpdatedAt,
        Guid? UpdatedBy
    );

    private sealed record MyLimitRow(
        string Operation,
        string Period,
        string? MaxAmountUsd,
        string UsedAmountUsd,
        string? RemainingAmountUsd
    );

    private sealed record ProblemResponse(string? Code);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);

    private sealed record UserResponse(Guid Id);
}
