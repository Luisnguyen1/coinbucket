using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.PublicApi;

/// <summary>
/// Builds HMAC-signed requests exactly as documented in docs/api-keys.md: X-API-KEY, X-TIMESTAMP (ms)
/// and X-SIGNATURE = lowercase hex HMAC-SHA256 over {timestamp}\n{METHOD}\n{pathAndQuery}\n{sha256Hex(body)}.
/// </summary>
public static class SignedRequest
{
    public static readonly string EmptyBodyHash = Convert.ToHexString(SHA256.HashData([])).ToLowerInvariant();

    public static Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string pathAndQuery,
        string keyId,
        string secret,
        string? jsonBody = null,
        long? timestampOverride = null,
        string? signatureOverride = null
    )
    {
        var timestamp = timestampOverride ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var body = jsonBody is null ? "" : jsonBody;
        var bodyHash =
            body.Length == 0
                ? EmptyBodyHash
                : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
        var canonical = $"{timestamp}\n{method.Method.ToUpperInvariant()}\n{pathAndQuery}\n{bodyHash}";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var signature =
            signatureOverride
            ?? Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();

        var request = new HttpRequestMessage(method, pathAndQuery);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        request.Headers.Add("X-API-KEY", keyId);
        request.Headers.Add("X-TIMESTAMP", timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.Add("X-SIGNATURE", signature);
        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}

/// <summary>Registers a user, creates an API key with the wanted scopes, returns (keyId, secret, userId).</summary>
public sealed class ApiKeyUser(ApiFactory api)
{
    private const string Password = "PublicApi-Passw0rd!";

    public string KeyId { get; private set; } = "";

    public string Secret { get; private set; } = "";

    public Guid UserId { get; private set; }

    public static async Task<ApiKeyUser> CreateAsync(ApiFactory api, params string[] scopes)
    {
        var user = new ApiKeyUser(api);
        await user.InitializeAsync(scopes.Length == 0 ? ["read", "trade"] : scopes);
        return user;
    }

    public Task<HttpResponseMessage> GetAsync(string pathAndQuery) =>
        SignedRequest.SendAsync(api.CreateHttpsClient(), HttpMethod.Get, pathAndQuery, KeyId, Secret);

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string pathAndQuery, string? body = null) =>
        SignedRequest.SendAsync(api.CreateHttpsClient(), method, pathAndQuery, KeyId, Secret, body);

    /// <summary>Credits the user through the ledger Adjustment account — the same surface the admin flow uses.</summary>
    public async Task CreditAsync(string asset, decimal amount)
    {
        using var scope = api.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<CoinBucket.Modules.Ledger.Contracts.ILedgerApi>();
        var credit = await ledger.PostAsync(
            new CoinBucket.Modules.Ledger.Contracts.JournalEntryRequest(
                "Deposit",
                Guid.NewGuid(),
                [
                    new CoinBucket.Modules.Ledger.Contracts.LedgerPostingRequest(
                        UserId,
                        CoinBucket.Modules.Ledger.Contracts.LedgerAccountPurpose.Available,
                        asset,
                        amount
                    ),
                    new CoinBucket.Modules.Ledger.Contracts.LedgerPostingRequest(
                        null,
                        CoinBucket.Modules.Ledger.Contracts.LedgerAccountPurpose.Adjustment,
                        asset,
                        -amount
                    ),
                ],
                CoinBucket.Modules.Ledger.Contracts.LedgerActorType.System
            ),
            TestContext.Current.CancellationToken
        );
        credit.IsSuccess.ShouldBeTrue();
    }

    private async Task InitializeAsync(string[] scopes)
    {
        var client = api.CreateHttpsClient();
        var email = $"publicapi-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Public API",
            },
            TestContext.Current.CancellationToken
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Created);
        UserId = JsonDocument
            .Parse(await register.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .RootElement.GetProperty("id")
            .GetString()
            is { } id
            ? Guid.Parse(id)
            : throw new InvalidOperationException("register response had no id");

        var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = Password },
            TestContext.Current.CancellationToken
        );
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var token = JsonDocument
            .Parse(await login.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .RootElement.GetProperty("accessToken")
            .GetString();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        var create = await client.PostAsJsonAsync(
            "/api/auth/api-keys",
            new { label = "v1 bot", scopes },
            TestContext.Current.CancellationToken
        );
        create.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(
            await create.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        );
        KeyId = json.RootElement.GetProperty("keyId").GetString()!;
        Secret = json.RootElement.GetProperty("secret").GetString()!;
    }
}
