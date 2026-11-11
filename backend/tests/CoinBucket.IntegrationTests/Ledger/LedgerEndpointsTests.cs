using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Ledger.Application.Integrity;
using CoinBucket.Modules.Ledger.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace CoinBucket.IntegrationTests.Ledger;

/// <summary>
/// Ledger happy paths and failures (LED-001/002/004/005): balances, credit → lock → unlock through
/// <see cref="ILedgerApi"/> (the surface Trading will use), maker-checker adjustments over HTTP, and
/// the integrity job. Requires Docker (TimescaleDB + Redis via the factory).
/// </summary>
[Collection(LedgerCollection.Name)]
public class LedgerEndpointsTests(LedgerApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<T> WithLedgerApiAsync<T>(Func<ILedgerApi, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<ILedgerApi>());
    }

    private Task<IReadOnlyList<BalanceDto>> GetBalancesAsync(Guid userId) =>
        WithLedgerApiAsync(api => api.GetBalancesAsync(userId, Ct));

    [Fact]
    public async Task Balances_endpoint_requires_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/ledger/balances", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Admin_endpoints_require_ledger_admin_role()
    {
        var client = await AuthenticatedClientAsync();

        (await client.GetAsync("/api/ledger/admin/adjustments", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/ledger/admin/integrity", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetBalances_returns_zero_rows_for_all_seeded_assets()
    {
        var user = await RegisterUserAsync();

        var balances = await GetBalancesAsync(user.Id);

        balances.Count.ShouldBe(4);
        balances.Select(b => b.AssetCode).ShouldBe(["BTC", "ETH", "USDT", "USDC"], ignoreOrder: true);
        balances.ShouldAllBe(b => b.Available == 0m && b.Locked == 0m);
    }

    [Fact]
    public async Task Credit_then_lock_and_unlock_moves_funds_and_replays_idempotently()
    {
        var user = await RegisterUserAsync();
        using var ledgerScope = factory.Services.CreateScope();
        var ledger = ledgerScope.ServiceProvider.GetRequiredService<ILedgerApi>();

        // Credit 10 BTC from the system Adjustment account (maker-checker approval does the same).
        var credit = await ledger.PostAsync(
            new JournalEntryRequest(
                "Deposit",
                Guid.NewGuid(),
                [
                    new LedgerPostingRequest(user.Id, LedgerAccountPurpose.Available, "BTC", 10m),
                    new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, "BTC", -10m),
                ],
                LedgerActorType.System,
                Memo: "test credit",
                IdempotencyKey: $"it-credit:{user.Id}"
            ),
            Ct
        );
        credit.IsSuccess.ShouldBeTrue();
        credit.Value.Replayed.ShouldBeFalse();

        // Same idempotency key replays the original entry instead of double-crediting.
        var creditReplay = await ledger.PostAsync(
            new JournalEntryRequest(
                "Deposit",
                Guid.NewGuid(),
                [
                    new LedgerPostingRequest(user.Id, LedgerAccountPurpose.Available, "BTC", 10m),
                    new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, "BTC", -10m),
                ],
                LedgerActorType.System,
                IdempotencyKey: $"it-credit:{user.Id}"
            ),
            Ct
        );
        creditReplay.Value.EntryId.ShouldBe(credit.Value.EntryId);
        creditReplay.Value.Replayed.ShouldBeTrue();

        (await GetBalancesAsync(user.Id)).Single(b => b.AssetCode == "BTC").Available.ShouldBe(10m);

        // Lock 4 BTC for an order, twice with the same reference: no double-lock.
        var reference = Guid.NewGuid();
        var lockResult = await ledger.LockFundsAsync(user.Id, "BTC", 4m, "Order", reference, Ct);
        lockResult.IsSuccess.ShouldBeTrue();

        var lockReplay = await ledger.LockFundsAsync(user.Id, "BTC", 4m, "Order", reference, Ct);
        lockReplay.Value.Replayed.ShouldBeTrue();
        lockReplay.Value.EntryId.ShouldBe(lockResult.Value.EntryId);

        var afterLock = (await GetBalancesAsync(user.Id)).Single(b => b.AssetCode == "BTC");
        afterLock.Available.ShouldBe(6m);
        afterLock.Locked.ShouldBe(4m);

        // Unlock everything locked for that reference.
        var unlock = await ledger.UnlockFundsAsync(user.Id, "BTC", amount: null, "Order", reference, Ct);
        unlock.IsSuccess.ShouldBeTrue();

        var unlockReplay = await ledger.UnlockFundsAsync(user.Id, "BTC", amount: null, "Order", reference, Ct);
        unlockReplay.Value.Replayed.ShouldBeTrue();

        var afterUnlock = (await GetBalancesAsync(user.Id)).Single(b => b.AssetCode == "BTC");
        afterUnlock.Available.ShouldBe(10m);
        afterUnlock.Locked.ShouldBe(0m);
    }

    [Fact]
    public async Task Lock_without_sufficient_funds_returns_insufficient_funds()
    {
        var user = await RegisterUserAsync();

        var lockResult = await WithLedgerApiAsync(api =>
            api.LockFundsAsync(user.Id, "USDT", 5m, "Order", Guid.NewGuid(), Ct)
        );

        lockResult.IsFailure.ShouldBeTrue();
        lockResult.Error.Code.ShouldBe("Ledger.InsufficientFunds");
    }

    [Fact]
    public async Task Post_with_unbalanced_entry_returns_unbalanced_error()
    {
        var user = await RegisterUserAsync();

        var result = await WithLedgerApiAsync(api =>
            api.PostAsync(
                new JournalEntryRequest(
                    "Deposit",
                    Guid.NewGuid(),
                    [
                        new LedgerPostingRequest(user.Id, LedgerAccountPurpose.Available, "ETH", 3m),
                        new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, "ETH", -2.5m),
                    ],
                    LedgerActorType.System
                ),
                Ct
            )
        );

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Ledger.UnbalancedEntry");
    }

    [Fact]
    public async Task Post_for_unknown_asset_returns_asset_not_found()
    {
        var user = await RegisterUserAsync();

        var result = await WithLedgerApiAsync(api =>
            api.PostAsync(
                new JournalEntryRequest(
                    "Deposit",
                    Guid.NewGuid(),
                    [
                        new LedgerPostingRequest(user.Id, LedgerAccountPurpose.Available, "DOGE", 1m),
                        new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, "DOGE", -1m),
                    ],
                    LedgerActorType.System
                ),
                Ct
            )
        );

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Ledger.AssetNotFound");
    }

    [Fact]
    public async Task Postings_are_append_only_at_the_database_level()
    {
        var user = await RegisterUserAsync();
        await WithLedgerApiAsync(api =>
            api.PostAsync(
                new JournalEntryRequest(
                    "Deposit",
                    Guid.NewGuid(),
                    [
                        new LedgerPostingRequest(user.Id, LedgerAccountPurpose.Available, "BTC", 1m),
                        new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, "BTC", -1m),
                    ],
                    LedgerActorType.System
                ),
                Ct
            )
        );

        var connectionString = factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("Database");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        await using var update = connection.CreateCommand();
        update.CommandText =
            "UPDATE ledger.postings SET amount = amount + 1 WHERE id = (SELECT id FROM ledger.postings LIMIT 1)";

        await Should.ThrowAsync<PostgresException>(() => update.ExecuteNonQueryAsync(Ct));
    }

    [Fact]
    public async Task Maker_checker_adjustment_flow_applies_credit_after_approval()
    {
        var (makerClient, makerUser) = await AuthenticatedClientWithUserAsync();
        var (checkerClient, checkerUser) = await AuthenticatedClientWithUserAsync();
        var target = Guid.NewGuid();
        await factory.GrantAdminRoleAsync(makerUser);
        await factory.GrantAdminRoleAsync(checkerUser);

        // Re-login is unnecessary: roles are enriched per request from the database.
        var create = await makerClient.PostAsJsonAsync(
            "/api/ledger/admin/adjustments",
            new
            {
                targetUserId = target,
                assetCode = "USDT",
                amount = "25.5",
                reason = "promo credit",
                ticketRef = "TCK-1",
            },
            Ct
        );
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await create.Content.ReadFromJsonAsync<AdjustmentResponse>(Ct))!;
        created.Status.ShouldBe("pending");

        // Maker cannot approve their own adjustment (maker-checker).
        var selfApprove = await makerClient.PostAsync($"/api/ledger/admin/adjustments/{created.Id}/approve", null, Ct);
        selfApprove.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Checker approves: applies through the ledger.
        var approve = await checkerClient.PostAsync($"/api/ledger/admin/adjustments/{created.Id}/approve", null, Ct);
        approve.StatusCode.ShouldBe(HttpStatusCode.OK);
        var approved = (await approve.Content.ReadFromJsonAsync<AdjustmentResponse>(Ct))!;
        approved.Status.ShouldBe("applied");
        approved.AppliedEntryId.ShouldNotBeNull();

        (await GetBalancesAsync(target)).Single(b => b.AssetCode == "USDT").Available.ShouldBe(25.5m);

        // Second decision is rejected as already decided.
        var reApprove = await checkerClient.PostAsync($"/api/ledger/admin/adjustments/{created.Id}/approve", null, Ct);
        reApprove.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // The list endpoint filters by status.
        var list = await checkerClient.GetFromJsonAsync<PagedResponse<AdjustmentResponse>>(
            "/api/ledger/admin/adjustments?status=applied",
            Ct
        );
        list!.Items.ShouldContain(a => a.Id == created.Id);
    }

    [Fact]
    public async Task Maker_checker_debit_without_balance_marks_adjustment_failed()
    {
        var (makerClient, makerUser) = await AuthenticatedClientWithUserAsync();
        var (checkerClient, checkerUser) = await AuthenticatedClientWithUserAsync();
        var target = Guid.NewGuid();
        await factory.GrantAdminRoleAsync(makerUser);
        await factory.GrantAdminRoleAsync(checkerUser);

        var create = await makerClient.PostAsJsonAsync(
            "/api/ledger/admin/adjustments",
            new
            {
                targetUserId = target,
                assetCode = "BTC",
                amount = "-3",
                reason = "chargeback",
                ticketRef = "TCK-2",
            },
            Ct
        );
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await create.Content.ReadFromJsonAsync<AdjustmentResponse>(Ct))!;

        var approve = await checkerClient.PostAsync($"/api/ledger/admin/adjustments/{created.Id}/approve", null, Ct);
        approve.StatusCode.ShouldBe(HttpStatusCode.OK);
        var approved = (await approve.Content.ReadFromJsonAsync<AdjustmentResponse>(Ct))!;
        approved.Status.ShouldBe("failed");
        approved.FailureReason.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Rejected_adjustment_moves_no_money()
    {
        var (makerClient, makerUser) = await AuthenticatedClientWithUserAsync();
        var (checkerClient, checkerUser) = await AuthenticatedClientWithUserAsync();
        var target = Guid.NewGuid();
        await factory.GrantAdminRoleAsync(makerUser);
        await factory.GrantAdminRoleAsync(checkerUser);

        var create = await makerClient.PostAsJsonAsync(
            "/api/ledger/admin/adjustments",
            new
            {
                targetUserId = target,
                assetCode = "USDT",
                amount = "10",
                reason = "duplicate request",
                ticketRef = "TCK-3",
            },
            Ct
        );
        var created = (await create.Content.ReadFromJsonAsync<AdjustmentResponse>(Ct))!;

        var reject = await checkerClient.PostAsync($"/api/ledger/admin/adjustments/{created.Id}/reject", null, Ct);
        reject.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await reject.Content.ReadFromJsonAsync<AdjustmentResponse>(Ct))!.Status.ShouldBe("rejected");

        (await GetBalancesAsync(target)).Single(b => b.AssetCode == "USDT").Available.ShouldBe(0m);
    }

    [Fact]
    public async Task Integrity_check_reports_healthy_and_endpoint_shows_last_result()
    {
        using var scope = factory.Services.CreateScope();
        var runner = scope.ServiceProvider.GetRequiredService<IntegrityCheckRunner>();
        var result = await runner.RunAsync(Ct);

        result.Healthy.ShouldBeTrue();
        result.AssetsChecked.ShouldBeGreaterThanOrEqualTo(1);

        // The granted user reads the last check result over HTTP.
        var client = factory.CreateHttpsClient();
        var email = $"ledger-admin-{Guid.NewGuid():N}@example.com";
        await RegisterAndLoginTrackedAsync(client, email);
        await factory.GrantAdminRoleAsync(LastRegisteredUserId);
        var integrity = await client.GetFromJsonAsync<IntegrityResponse>("/api/ledger/admin/integrity", Ct);
        integrity.ShouldNotBeNull();
        integrity.Healthy.ShouldBeTrue();
    }

    private async Task<(HttpClient Client, Guid Id)> RegisterUserAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"ledger-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Led",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await register.Content.ReadFromJsonAsync<RegisteredResponse>(Ct))!;
        return (client, created.Id);
    }

    private async Task<HttpClient> AuthenticatedClientAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"ledger-{Guid.NewGuid():N}@example.com";
        await RegisterAndLoginAsync(client, email);
        return client;
    }

    private async Task<(HttpClient Client, Guid UserId)> AuthenticatedClientWithUserAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"ledger-{Guid.NewGuid():N}@example.com";
        var userId = await RegisterAndLoginAsync(client, email);
        return (client, userId);
    }

    private Guid LastRegisteredUserId { get; set; }

    private async Task<Guid> RegisterAndLoginTrackedAsync(HttpClient client, string email)
    {
        LastRegisteredUserId = await RegisterAndLoginAsync(client, email);
        return LastRegisteredUserId;
    }

    private static async Task<Guid> RegisterAndLoginAsync(HttpClient client, string email)
    {
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Led",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await register.Content.ReadFromJsonAsync<RegisteredResponse>(Ct))!;

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return created.Id;
    }

    private sealed record RegisteredResponse(Guid Id, string Email, string DisplayName, bool EmailConfirmed);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt);

    private sealed record AdjustmentResponse(
        Guid Id,
        Guid TargetUserId,
        string AssetCode,
        string Amount,
        string Reason,
        string TicketRef,
        string Status,
        Guid CreatedBy,
        DateTimeOffset CreatedAt,
        Guid? DecidedBy,
        DateTimeOffset? DecidedAt,
        Guid? AppliedEntryId,
        string? FailureReason
    );

    private sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

    private sealed record IntegrityResponse(
        Guid Id,
        DateTimeOffset CheckedAt,
        bool Healthy,
        int AssetsChecked,
        string? DriftJson,
        int DurationMs
    );
}
