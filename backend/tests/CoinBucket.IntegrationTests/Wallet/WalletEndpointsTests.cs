using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Wallet.Application.Deposits;
using CoinBucket.Modules.Wallet.Application.Reconciliation;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Wallet;

/// <summary>
/// Wallet happy paths and failures (CUS-002..007, RCN-001): public network registry, deterministic
/// simulated deposit addresses, deposit crediting with idempotency, the withdrawal request → review →
/// broadcast → settle lifecycle, and reconciliation. Requires Docker (TimescaleDB + Redis).
/// </summary>
[Collection(WalletCollection.Name)]
public class WalletEndpointsTests(WalletApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Networks_endpoint_is_public_and_returns_the_seeded_registry()
    {
        var client = factory.CreateHttpsClient();

        var networks = await client.GetFromJsonAsync<List<NetworkResponse>>("/api/wallet/networks", Ct);

        networks.ShouldNotBeNull();
        var byCode = networks.ToDictionary(n => n.Code);
        // BSC is registered but has no seeded asset mappings yet, so the registry omits it.
        byCode.Keys.ShouldBe(["BTC", "ETH", "TRON"], ignoreOrder: true);

        byCode["BTC"].Assets.ShouldBe([new AssetResponse("BTC", 0.0001m, 0.00004m, 2, true, true)]);
        byCode["ETH"].Assets.Select(a => a.AssetCode).ShouldBe(["ETH", "USDT"], ignoreOrder: true);
        var usdt = byCode["ETH"].Assets.Single(a => a.AssetCode == "USDT");
        usdt.Confirmations.ShouldBe(3);
        byCode["TRON"].Assets.Single(a => a.AssetCode == "USDT").Confirmations.ShouldBe(1);
    }

    [Fact]
    public async Task Deposit_address_is_created_once_and_is_deterministic_and_synthetic()
    {
        var (client, _) = await AuthenticatedClientWithUserAsync();

        var first = await client.GetFromJsonAsync<AddressResponse>("/api/wallet/deposit-addresses?network=BTC", Ct);
        var second = await client.GetFromJsonAsync<AddressResponse>("/api/wallet/deposit-addresses?network=BTC", Ct);
        var evm = await client.GetFromJsonAsync<AddressResponse>("/api/wallet/deposit-addresses?network=ETH", Ct);
        var tron = await client.GetFromJsonAsync<AddressResponse>("/api/wallet/deposit-addresses?network=TRON", Ct);

        first.ShouldNotBeNull();
        first.Network.ShouldBe("BTC");
        first.Address.ShouldStartWith("bc1q"); // clearly synthetic, bitcoin-shaped
        second!.Address.ShouldBe(first.Address); // same user + network → same address (HMAC-derived)
        evm!.Address.ShouldStartWith("0x");
        tron!.Address.ShouldStartWith("T");

        var unauthenticated = factory.CreateHttpsClient();
        (await unauthenticated.GetAsync("/api/wallet/deposit-addresses?network=BTC", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );

        (await client.GetAsync("/api/wallet/deposit-addresses?network=DOGE", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.NotFound
        );
    }

    [Fact]
    public async Task Simulated_deposit_confirms_and_credits_the_ledger_exactly_once()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();

        var simulate = await client.PostAsJsonAsync(
            "/api/wallet/deposits/simulate",
            new
            {
                network = "BTC",
                assetCode = "BTC",
                amount = "0.5",
            },
            Ct
        );
        simulate.StatusCode.ShouldBe(HttpStatusCode.Created);
        var pending = (await simulate.Content.ReadFromJsonAsync<DepositResponse>(Ct))!;
        pending.Status.ShouldBe("Pending");
        pending.Confirmations.ShouldBe(0);
        pending.Required.ShouldBe(2);

        // Drive the confirmation worker synchronously: one confirmation per pass, credit at 2.
        using (var scope = factory.Services.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<DepositProcessor>();
            await processor.ProcessConfirmationsAsync(Ct); // confirmation 1 → still Pending
            await processor.ProcessConfirmationsAsync(Ct); // confirmation 2 → Confirmed → credited
            await processor.ProcessConfirmationsAsync(Ct); // replay pass: nothing left to do
        }

        var deposits = await client.GetFromJsonAsync<List<DepositResponse>>("/api/wallet/deposits?status=Credited", Ct);
        var credited = deposits!.Single(d => d.Id == pending.Id);
        credited.Amount.ShouldBe(0.5m);
        credited.CreditedAt.ShouldNotBeNull();

        // Available balance went up by exactly 0.5 BTC (the credit is idempotent by tx hash + index).
        using (var scope = factory.Services.CreateScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
            var balance = (await ledger.GetBalancesAsync(userId, Ct)).Single(b => b.AssetCode == "BTC");
            balance.Available.ShouldBe(0.5m);
        }
    }

    [Fact]
    public async Task Withdrawal_below_threshold_is_auto_approved_and_settled_by_the_worker()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        await factory.ApproveKycTier1Async(userId);
        await CreditAsync(userId, "USDT", 200m);

        var create = await client.PostAsJsonAsync(
            "/api/wallet/withdrawals",
            new
            {
                network = "ETH",
                assetCode = "USDT",
                amount = "100",
                address = "0xdeadbeef00000000000000000000000000000000",
            },
            Ct
        );
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var withdrawal = (await create.Content.ReadFromJsonAsync<WithdrawalResponse>(Ct))!;
        withdrawal.Status.ShouldBe("Approved"); // 100 USDT ≈ $100 < $500 threshold → auto-approved
        withdrawal.Fee.ShouldBe(0.0008m);
        withdrawal.AmountUsd.ShouldBe(100m);

        // Worker broadcasts and settles (1 s ticks, instant simulated confirmation). No transient
        // Locked-state assertion here: the worker may settle before we could observe it (the
        // lock-at-request-time behavior is asserted deterministically in the two-admin test).
        var settled = await WaitUntilAsync(async () =>
        {
            var list = await client.GetFromJsonAsync<List<WithdrawalResponse>>("/api/wallet/withdrawals", Ct);
            return list!.SingleOrDefault(w => w.Id == withdrawal.Id && w.Status == "Confirmed");
        });
        settled.TxHash.ShouldNotBeNullOrWhiteSpace();

        using (var scope = factory.Services.CreateScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
            var balance = (await ledger.GetBalancesAsync(userId, Ct)).Single(b => b.AssetCode == "USDT");
            balance.Available.ShouldBe(200m - 100m - 0.0008m); // amount + fee left Available via the lock
            balance.Locked.ShouldBe(0m); // settled out of Locked
        }
    }

    [Fact]
    public async Task Withdrawal_above_threshold_requires_two_distinct_admins()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        var (adminA, adminAId) = await AuthenticatedClientWithUserAsync();
        var (adminB, adminBId) = await AuthenticatedClientWithUserAsync();
        await factory.ApproveKycTier1Async(userId);
        await factory.GrantAdminRoleAsync(adminAId);
        await factory.GrantAdminRoleAsync(adminBId);
        await CreditAsync(userId, "BTC", 0.05m);

        var create = await client.PostAsJsonAsync(
            "/api/wallet/withdrawals",
            new
            {
                network = "BTC",
                assetCode = "BTC",
                amount = "0.01",
                address = "bc1qexample0000000000000000000000000000000",
            },
            Ct
        );
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var withdrawal = (await create.Content.ReadFromJsonAsync<WithdrawalResponse>(Ct))!;
        withdrawal.Status.ShouldBe("PendingReview"); // 0.01 BTC ≈ $650 ≥ $500 → 2 approvals
        withdrawal.RequiredApprovals.ShouldBe(2);

        // Funds locked at request time (deterministic here: the worker never touches a withdrawal
        // awaiting review): Available 0.04, Locked 0.01 + 0.00004 fee.
        using (var scope = factory.Services.CreateScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
            var balance = (await ledger.GetBalancesAsync(userId, Ct)).Single(b => b.AssetCode == "BTC");
            balance.Available.ShouldBe(0.05m - 0.01m - 0.00004m); // fee leaves Available too
            balance.Locked.ShouldBe(0.01m + 0.00004m);
        }

        // First approval by A → AwaitingSecondApproval.
        var first = await adminA.PostAsync($"/api/wallet/admin/withdrawals/{withdrawal.Id}/approve", null, Ct);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await first.Content.ReadFromJsonAsync<WithdrawalResponse>(Ct))!.Status.ShouldBe("AwaitingSecondApproval");

        // The SAME admin cannot approve twice.
        var selfAgain = await adminA.PostAsync($"/api/wallet/admin/withdrawals/{withdrawal.Id}/approve", null, Ct);
        selfAgain.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // A regular user cannot approve at all.
        var intruder = await client.PostAsync($"/api/wallet/admin/withdrawals/{withdrawal.Id}/approve", null, Ct);
        intruder.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Second, distinct admin → Approved → worker settles.
        var second = await adminB.PostAsync($"/api/wallet/admin/withdrawals/{withdrawal.Id}/approve", null, Ct);
        second.StatusCode.ShouldBe(HttpStatusCode.OK);

        var settled = await WaitUntilAsync(async () =>
        {
            var list = await client.GetFromJsonAsync<List<WithdrawalResponse>>("/api/wallet/withdrawals", Ct);
            return list!.SingleOrDefault(w => w.Id == withdrawal.Id && w.Status == "Confirmed");
        });
        settled.SecondApprovedBy.ShouldBe(adminBId);

        // Third decision attempt is a conflict.
        var reApprove = await adminA.PostAsync($"/api/wallet/admin/withdrawals/{withdrawal.Id}/approve", null, Ct);
        reApprove.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Rejected_withdrawal_unlocks_the_funds()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        var (admin, adminId) = await AuthenticatedClientWithUserAsync();
        await factory.ApproveKycTier1Async(userId);
        await factory.GrantAdminRoleAsync(adminId);
        await CreditAsync(userId, "BTC", 0.05m);

        var create = await client.PostAsJsonAsync(
            "/api/wallet/withdrawals",
            new
            {
                network = "BTC",
                assetCode = "BTC",
                amount = "0.01",
                address = "bc1qexample0000000000000000000000000000000",
            },
            Ct
        );
        var withdrawal = (await create.Content.ReadFromJsonAsync<WithdrawalResponse>(Ct))!;

        var reject = await admin.PostAsJsonAsync(
            $"/api/wallet/admin/withdrawals/{withdrawal.Id}/reject",
            new { reason = "sanity check failed" },
            Ct
        );
        reject.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rejected = (await reject.Content.ReadFromJsonAsync<WithdrawalResponse>(Ct))!;
        rejected.Status.ShouldBe("Rejected");
        rejected.RejectionReason.ShouldBe("sanity check failed");

        // Everything is back in Available, nothing locked.
        using (var scope = factory.Services.CreateScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
            var balance = (await ledger.GetBalancesAsync(userId, Ct)).Single(b => b.AssetCode == "BTC");
            balance.Available.ShouldBe(0.05m);
            balance.Locked.ShouldBe(0m);
        }
    }

    [Fact]
    public async Task Withdrawal_without_kyc_tier_propagates_the_kyc_limit_error()
    {
        var (client, _) = await AuthenticatedClientWithUserAsync();

        var create = await client.PostAsJsonAsync(
            "/api/wallet/withdrawals",
            new
            {
                network = "ETH",
                assetCode = "USDT",
                amount = "100",
                address = "0xdeadbeef00000000000000000000000000000000",
            },
            Ct
        );

        create.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var problem = await create.Content.ReadFromJsonAsync<ProblemResponse>(Ct);
        problem!.Code.ShouldBe("Kyc.LimitExceeded"); // Tier0 withdraw cap is 0
    }

    [Fact]
    public async Task Withdrawal_below_network_minimum_is_rejected()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        await factory.ApproveKycTier1Async(userId);

        var create = await client.PostAsJsonAsync(
            "/api/wallet/withdrawals",
            new
            {
                network = "BTC",
                assetCode = "BTC",
                amount = "0.00001",
                address = "bc1qexample0000000000000000000000000000000",
            },
            Ct
        );

        create.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await create.Content.ReadFromJsonAsync<ProblemResponse>(Ct);
        problem!.Code.ShouldBe("Wallet.AmountBelowMinimum");
    }

    [Fact]
    public async Task Withdrawal_without_sufficient_funds_returns_ledger_error()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        await factory.ApproveKycTier1Async(userId);

        var create = await client.PostAsJsonAsync(
            "/api/wallet/withdrawals",
            new
            {
                network = "ETH",
                assetCode = "USDT",
                amount = "100",
                address = "0xdeadbeef00000000000000000000000000000000",
            },
            Ct
        );

        create.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await create.Content.ReadFromJsonAsync<ProblemResponse>(Ct);
        problem!.Code.ShouldBe("Ledger.InsufficientFunds");
    }

    [Fact]
    public async Task Admin_endpoints_require_wallet_admin_role()
    {
        var (client, _) = await AuthenticatedClientWithUserAsync();

        (await client.GetAsync("/api/wallet/admin/withdrawals", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/wallet/admin/reconciliation", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var anonymous = factory.CreateHttpsClient();
        (await anonymous.GetAsync("/api/wallet/admin/withdrawals", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    [Fact]
    public async Task Reconciliation_runner_reports_healthy_and_endpoint_shows_the_run()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        var (admin, adminId) = await AuthenticatedClientWithUserAsync();
        await factory.GrantAdminRoleAsync(adminId);

        // Generate real movements first: credit + deposit + settle.
        var simulate = await client.PostAsJsonAsync(
            "/api/wallet/deposits/simulate",
            new
            {
                network = "ETH",
                assetCode = "ETH",
                amount = "1",
            },
            Ct
        );
        var deposit = (await simulate.Content.ReadFromJsonAsync<DepositResponse>(Ct))!;
        using (var scope = factory.Services.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<DepositProcessor>();
            await processor.ProcessConfirmationsAsync(Ct);
            await processor.ProcessConfirmationsAsync(Ct);
            await processor.ProcessConfirmationsAsync(Ct); // ETH requires 3 confirmations
        }
        deposit.Id.ShouldNotBe(Guid.Empty);

        using (var scope = factory.Services.CreateScope())
        {
            var runner = scope.ServiceProvider.GetRequiredService<ReconciliationRunner>();
            var report = await runner.RunAsync(Ct);
            report.Healthy.ShouldBeTrue();
            report.Items.ShouldContain(i => i.AssetCode == "ETH" && i.CustodyBalance == 1m && i.Drift == 0m);
        }

        var result = await admin.GetFromJsonAsync<ReconciliationResponse>("/api/wallet/admin/reconciliation", Ct);
        result!.Healthy.ShouldBeTrue();
        result.Items.ShouldContain(i => i.AssetCode == "ETH");
    }

    private async Task CreditAsync(Guid userId, string assetCode, decimal amount)
    {
        using var scope = factory.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        var credit = await ledger.PostAsync(
            new JournalEntryRequest(
                "Deposit",
                Guid.NewGuid(),
                [
                    new LedgerPostingRequest(userId, LedgerAccountPurpose.Available, assetCode, amount),
                    new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, assetCode, -amount),
                ],
                LedgerActorType.System,
                Memo: "test credit",
                IdempotencyKey: $"it-credit:{userId}:{assetCode}"
            ),
            Ct
        );
        credit.IsSuccess.ShouldBeTrue();
    }

    private static async Task<T> WaitUntilAsync<T>(Func<Task<T?>> condition, TimeSpan? timeout = null)
        where T : class
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(30));
        while (DateTime.UtcNow < deadline)
        {
            var match = await condition();
            if (match is not null)
            {
                return match;
            }

            await Task.Delay(250, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("Condition was not met within the deadline.");
    }

    private async Task<(HttpClient Client, Guid UserId)> AuthenticatedClientWithUserAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"wallet-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Wal",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        // Register no longer returns the user id (anti-enumeration); read it from the authenticated profile.
        var me = (await client.GetFromJsonAsync<RegisteredResponse>("/api/auth/me", Ct))!;
        return (client, me.Id);
    }

    private sealed record RegisteredResponse(Guid Id, string Email, string DisplayName, bool EmailConfirmed);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt);

    private sealed record ProblemResponse(string? Type, string Title, string? Code);

    private sealed record AssetResponse(
        string AssetCode,
        decimal MinWithdraw,
        decimal WithdrawFee,
        int Confirmations,
        bool DepositEnabled,
        bool WithdrawEnabled
    );

    private sealed record NetworkResponse(string Code, string Name, IReadOnlyList<AssetResponse> Assets);

    private sealed record AddressResponse(string Network, string Address, string? Memo);

    private sealed record DepositResponse(
        Guid Id,
        string Network,
        string AssetCode,
        decimal Amount,
        string TxHash,
        int Confirmations,
        int Required,
        string Status,
        DateTimeOffset DetectedAt,
        DateTimeOffset? CreditedAt
    );

    private sealed record WithdrawalResponse(
        Guid Id,
        string Network,
        string AssetCode,
        decimal Amount,
        decimal Fee,
        string Address,
        string? Memo,
        decimal AmountUsd,
        string Status,
        int RequiredApprovals,
        Guid? FirstApprovedBy,
        Guid? SecondApprovedBy,
        string? TxHash,
        DateTimeOffset CreatedAt,
        DateTimeOffset? BroadcastAt,
        DateTimeOffset? ConfirmedAt,
        Guid? RejectedBy,
        DateTimeOffset? RejectedAt,
        string? RejectionReason
    );

    private sealed record ReconciliationItem(
        string AssetCode,
        decimal CustodyBalance,
        decimal LedgerBalance,
        decimal Drift,
        bool Healthy
    );

    private sealed record ReconciliationResponse(
        DateTimeOffset CheckedAt,
        bool Healthy,
        int DurationMs,
        IReadOnlyList<ReconciliationItem> Items
    );
}
