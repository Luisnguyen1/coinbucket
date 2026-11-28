using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Ledger.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Trading;

/// <summary>
/// Convert / instant swap (PRD-001) against the real API + engine (Docker): quote routing (direct pair and
/// USDT bridge), execution through the market-order placement path with ledger settlement, slippage/expiry
/// protection, single-use quotes with Idempotency-Key replay, and authorization. The demo market maker
/// (enabled in Development) supplies live two-sided books.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ConvertTests(ApiFactory api)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, Guid UserId)> AuthenticatedClientAsync()
    {
        var client = api.CreateHttpsClient();
        var email = $"convert-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Converter",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        var auth = await login.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.GetProperty("accessToken").GetString()
        );
        // Register no longer returns the user id (anti-enumeration); read it from the authenticated profile.
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me", Ct);
        return (client, me.GetProperty("id").GetGuid());
    }

    private async Task CreditAsync(Guid userId, string asset, decimal amount)
    {
        using var scope = api.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        var credit = await ledger.PostAsync(
            new JournalEntryRequest(
                "Deposit",
                Guid.NewGuid(),
                [
                    new LedgerPostingRequest(userId, LedgerAccountPurpose.Available, asset, amount),
                    new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, asset, -amount),
                ],
                LedgerActorType.System,
                Memo: "convert test credit",
                IdempotencyKey: $"convert-it:{userId}:{asset}"
            ),
            Ct
        );
        credit.IsSuccess.ShouldBeTrue();
    }

    private async Task<decimal> AvailableAsync(Guid userId, string asset)
    {
        using var scope = api.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        return (await ledger.GetBalancesAsync(userId, Ct)).FirstOrDefault(b => b.AssetCode == asset)?.Available ?? 0m;
    }

    private async Task WaitForDemoBookAsync()
    {
        var client = api.CreateClient();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(TimeSpan.FromSeconds(60));
        while (!cts.IsCancellationRequested)
        {
            using var json = JsonDocument.Parse(
                await (await client.GetAsync("/api/trading/pairs/BTCUSDT/ticker", cts.Token)).Content.ReadAsStringAsync(
                    cts.Token
                )
            );
            if (json.RootElement.TryGetProperty("lastPrice", out var last) && last.GetString() is { Length: > 0 })
            {
                return;
            }

            await Task.Delay(250, cts.Token);
        }

        throw new TimeoutException("The demo market maker did not quote BTCUSDT in time.");
    }

    private static async Task<JsonElement> QuoteAsync(
        HttpClient client,
        string from,
        string to,
        string amount,
        HttpStatusCode expected = HttpStatusCode.OK
    )
    {
        var response = await client.PostAsJsonAsync(
            "/api/trading/convert/quote",
            new
            {
                fromAsset = from,
                toAsset = to,
                fromAmount = amount,
            },
            Ct
        );
        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<HttpResponseMessage> ExecuteAsync(
        HttpClient client,
        Guid quoteId,
        string? idempotencyKey = null
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/trading/convert/execute")
        {
            Content = JsonContent.Create(new { quoteId }),
        };
        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return await client.SendAsync(request, Ct);
    }

    [Fact]
    public async Task Convert_endpoints_require_authentication()
    {
        var client = api.CreateHttpsClient();
        (
            await client.PostAsJsonAsync(
                "/api/trading/convert/quote",
                new
                {
                    fromAsset = "BTC",
                    toAsset = "USDT",
                    fromAmount = "1",
                },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (
            await client.PostAsJsonAsync("/api/trading/convert/execute", new { quoteId = Guid.NewGuid() }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Quote_direct_pair_walks_the_book_and_executes_as_the_user()
    {
        await WaitForDemoBookAsync();
        var (client, userId) = await AuthenticatedClientAsync();
        await CreditAsync(userId, "USDT", 100m);

        var quote = await QuoteAsync(client, "USDT", "BTC", "50");
        quote.GetProperty("fromAsset").GetString().ShouldBe("USDT");
        quote.GetProperty("toAsset").GetString().ShouldBe("BTC");
        quote.GetProperty("fromAmount").GetString().ShouldBe("50");
        var toAmount = decimal.Parse(quote.GetProperty("toAmount").GetString()!);
        toAmount.ShouldBeGreaterThan(0m);
        quote.GetProperty("route").EnumerateArray().Select(r => r.GetString()).ShouldBe(["BTCUSDT"]);
        DateTimeOffset.Parse(quote.GetProperty("expiresAt").GetString()!).ShouldBeGreaterThan(DateTimeOffset.UtcNow);

        var idempotencyKey = $"convert-{Guid.NewGuid():N}";
        // Concurrent placement tests can sweep the demo book between quote and execute; a fresh quote
        // is a legal, correct response to that (slippage guard), so retry rather than flake.
        HttpResponseMessage executed;
        JsonElement result;
        for (var attempt = 0; ; attempt++)
        {
            executed = await ExecuteAsync(client, quote.GetProperty("quoteId").GetGuid(), idempotencyKey);
            if (executed.StatusCode == HttpStatusCode.OK)
            {
                result = await executed.Content.ReadFromJsonAsync<JsonElement>(Ct);
                break;
            }

            attempt.ShouldBeLessThan(
                3,
                $"convert execute kept failing: {await executed.Content.ReadAsStringAsync(Ct)}"
            );
            await Task.Delay(500, Ct);
            try
            {
                quote = await QuoteAsync(client, "USDT", "BTC", "50");
            }
            catch (Shouldly.ShouldAssertException)
            {
                // Book momentarily swept by concurrent tests; next attempt re-quotes again.
            }
        }
        var received = decimal.Parse(result.GetProperty("toAmount").GetString()!);
        received.ShouldBeGreaterThan(0m);
        decimal.Parse(result.GetProperty("avgPrice").GetString()!).ShouldBeGreaterThan(0m);

        // The BTC leg settled into the ledger (taker fee in base leaves slightly less than walked).
        var btc = await PollAvailableAsync(userId, "BTC", balance => balance > 0m);
        btc.ShouldBeGreaterThanOrEqualTo(received * 0.98m);

        // The same Idempotency-Key replays the same result instead of converting again.
        var replay = await ExecuteAsync(client, quote.GetProperty("quoteId").GetGuid(), idempotencyKey);
        var replayBody = await replay.Content.ReadFromJsonAsync<JsonElement>(Ct);
        replayBody.GetProperty("toAmount").GetString().ShouldBe(result.GetProperty("toAmount").GetString());

        // A fresh execution of the consumed quote also replays the stored numbers (no double convert).
        var again = await ExecuteAsync(client, quote.GetProperty("quoteId").GetGuid());
        var againBody = await again.Content.ReadFromJsonAsync<JsonElement>(Ct);
        againBody.GetProperty("toAmount").GetString().ShouldBe(result.GetProperty("toAmount").GetString());
    }

    [Fact]
    public async Task Quote_bridges_through_USDT_when_no_direct_pair_exists()
    {
        await WaitForDemoBookAsync();
        var (client, userId) = await AuthenticatedClientAsync();
        await CreditAsync(userId, "ETH", 1m);

        // The ETH→BTC conversion rides two legs; retry the pair once if the live book moved past tolerance.
        JsonElement executed = default;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var quote = await QuoteAsync(client, "ETH", "BTC", "0.2");
            quote.GetProperty("route").EnumerateArray().Select(r => r.GetString()).ShouldBe(["ETHUSDT", "BTCUSDT"]);
            decimal.Parse(quote.GetProperty("toAmount").GetString()!).ShouldBeGreaterThan(0m);

            var response = await ExecuteAsync(client, quote.GetProperty("quoteId").GetGuid());
            var body = await response.Content.ReadAsStringAsync(Ct);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                executed = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
                break;
            }

            body.ShouldContain("Trading.ConvertSlippageExceeded");
        }

        executed.ValueKind.ShouldBe(JsonValueKind.Object, "the bridged conversion should succeed within a few tries");
        decimal.Parse(executed.GetProperty("toAmount").GetString()!).ShouldBeGreaterThan(0m);

        var btc = await PollAvailableAsync(userId, "BTC", balance => balance > 0m);
        btc.ShouldBeGreaterThan(0m);
    }

    [Fact]
    public async Task Quote_rejects_unroutable_pairs_same_assets_and_step_misalignment()
    {
        await WaitForDemoBookAsync();
        var (client, userId) = await AuthenticatedClientAsync();
        await CreditAsync(userId, "BTC", 1m);

        var unroutable = await client.PostAsJsonAsync(
            "/api/trading/convert/quote",
            new
            {
                fromAsset = "DOGE",
                toAsset = "BTC",
                fromAmount = "1000",
            },
            Ct
        );
        unroutable.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await unroutable.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.ConvertRouteNotFound");

        var sameAsset = await client.PostAsJsonAsync(
            "/api/trading/convert/quote",
            new
            {
                fromAsset = "BTC",
                toAsset = "btc",
                fromAmount = "1",
            },
            Ct
        );
        sameAsset.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Selling BTC (base) must align to BTCUSDT's step size of 0.000001.
        var misaligned = await client.PostAsJsonAsync(
            "/api/trading/convert/quote",
            new
            {
                fromAsset = "BTC",
                toAsset = "USDT",
                fromAmount = "0.0000005",
            },
            Ct
        );
        misaligned.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await misaligned.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.ConvertAmountNotAligned");
    }

    [Fact]
    public async Task Execute_unknown_quote_returns_404_and_expired_quotes_are_refused()
    {
        await WaitForDemoBookAsync();
        var (client, userId) = await AuthenticatedClientAsync();
        await CreditAsync(userId, "USDT", 100m);

        var unknown = await ExecuteAsync(client, Guid.NewGuid());
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await unknown.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.ConvertQuoteNotFound");

        // Quote validity is 15s by default (acceptance criteria: quote valid for N seconds).
        var quote = await QuoteAsync(client, "USDT", "BTC", "20");
        await Task.Delay(TimeSpan.FromSeconds(16), Ct);
        var expired = await ExecuteAsync(client, quote.GetProperty("quoteId").GetGuid());
        expired.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await expired.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.ConvertQuoteExpired");
    }

    [Fact]
    public async Task Execute_without_funds_reports_insufficient_balance()
    {
        await WaitForDemoBookAsync();
        var (client, _) = await AuthenticatedClientAsync(); // never funded

        var quote = await QuoteAsync(client, "USDT", "BTC", "50");
        var executed = await ExecuteAsync(client, quote.GetProperty("quoteId").GetGuid());
        executed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await executed.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.InsufficientFunds");
    }

    private async Task<decimal> PollAvailableAsync(Guid userId, string asset, Func<decimal, bool> until)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(TimeSpan.FromSeconds(45));
        while (!cts.IsCancellationRequested)
        {
            var balance = await AvailableAsync(userId, asset);
            if (until(balance))
            {
                return balance;
            }

            await Task.Delay(250, cts.Token);
        }

        throw new TimeoutException($"{asset} balance never satisfied the condition.");
    }
}
