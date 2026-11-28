using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public class ApiKeysTests(ApiFactory factory)
{
    private const string Password = "ApiKeys-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_returns_secret_once_and_list_never_shows_it_again()
    {
        var (client, token) = await CreateAuthenticatedClientAsync();

        var create = await PostApiKeyAsync(client, token, new { label = "Market bot", scopes = new[] { "read" } });
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await create.Content.ReadFromJsonAsync<ApiKeyCreatedBody>(Ct))!;
        created.KeyId.ShouldStartWith("cbk_");
        created.Secret.Length.ShouldBeGreaterThanOrEqualTo(64);
        created.Scopes.ShouldBe(["read"]);

        var list = await client.GetAsync("/api/auth/api-keys", Ct);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        var keys = await list.Content.ReadFromJsonAsync<List<ApiKeyItem>>(Ct) ?? [];
        keys.ShouldContain(k => k.KeyId == created.KeyId);
        // No endpoint after creation ever exposes the secret again.
        var json = await list.Content.ReadAsStringAsync(Ct);
        json.ShouldNotContain(created.Secret);
    }

    [Fact]
    public async Task Hmac_signed_request_is_authenticated_and_bad_signatures_are_rejected()
    {
        var (client, token) = await CreateAuthenticatedClientAsync();
        var created = await CreateReadKeyAsync(client, token);

        var signed = await SendSignedAsync("/api/auth/api-keys", created);
        signed.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Tampered signature.
        var tampered = await SendSignedAsync("/api/auth/api-keys", created, signatureOverride: new string('f', 64));
        tampered.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Timestamp far outside the 5000 ms receive window.
        var stale = await SendSignedAsync(
            "/api/auth/api-keys",
            created,
            timestampOverride: DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeMilliseconds()
        );
        stale.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // No ApiKey headers at all: the endpoint also accepts bearer sessions, so this is 401.
        var anonymous = factory.CreateHttpsClient();
        (await anonymous.GetAsync("/api/auth/api-keys", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Signed_request_without_the_read_scope_is_forbidden()
    {
        var (client, token) = await CreateAuthenticatedClientAsync();
        var create = await PostApiKeyAsync(client, token, new { label = "Trader", scopes = new[] { "trade" } });
        var created = (await create.Content.ReadFromJsonAsync<ApiKeyCreatedBody>(Ct))!;

        var signed = await SendSignedAsync("/api/auth/api-keys", created);

        signed.StatusCode.ShouldBe(HttpStatusCode.Forbidden); // authenticated, but no api_read claim
    }

    [Fact]
    public async Task Whitelisted_key_rejects_other_source_ips()
    {
        var (client, token) = await CreateAuthenticatedClientAsync();
        var create = await PostApiKeyAsync(
            client,
            token,
            new
            {
                label = "Locked",
                scopes = new[] { "read" },
                ipWhitelist = new[] { "203.0.113.77" },
            }
        );
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await create.Content.ReadFromJsonAsync<ApiKeyCreatedBody>(Ct))!;

        var signed = await SendSignedAsync("/api/auth/api-keys", created);

        signed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Revoked_key_no_longer_authenticates()
    {
        var (client, token) = await CreateAuthenticatedClientAsync();
        var created = await CreateReadKeyAsync(client, token);

        var revoke = await client.DeleteAsync($"/api/auth/api-keys/{created.Id}", Ct);
        revoke.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var signed = await SendSignedAsync("/api/auth/api-keys", created);
        signed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Withdraw_scope_requires_an_ip_whitelist()
    {
        var (client, token) = await CreateAuthenticatedClientAsync();

        var withoutWhitelist = await PostApiKeyAsync(
            client,
            token,
            new { label = "Withdraw bot", scopes = new[] { "withdraw" } }
        );
        withoutWhitelist.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var withWhitelist = await PostApiKeyAsync(
            client,
            token,
            new
            {
                label = "Withdraw bot",
                scopes = new[] { "read", "withdraw" },
                ipWhitelist = new[] { "203.0.113.5" },
            }
        );
        withWhitelist.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Key_with_requires2fa_is_rejected_while_2fa_is_off()
    {
        var (client, token) = await CreateAuthenticatedClientAsync();

        var create = await PostApiKeyAsync(
            client,
            token,
            new
            {
                label = "Guarded",
                scopes = new[] { "read" },
                requires2Fa = true,
            }
        );

        create.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await create.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.ApiKeyTwoFactorRequired");
    }

    private async Task<(HttpClient Client, string Token)> CreateAuthenticatedClientAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"apikeys-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Api Keys",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var token = (await login.Content.ReadFromJsonAsync<LoginBody>(Ct))!.AccessToken;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return (client, token);
    }

    private static async Task<ApiKeyCreatedBody> CreateReadKeyAsync(HttpClient client, string token)
    {
        var create = await PostApiKeyAsync(client, token, new { label = "Reader", scopes = new[] { "read" } });
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await create.Content.ReadFromJsonAsync<ApiKeyCreatedBody>(Ct))!;
    }

    private static Task<HttpResponseMessage> PostApiKeyAsync(HttpClient client, string token, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/api-keys")
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Authorization = new("Bearer", token);
        return client.SendAsync(request, Ct);
    }

    /// <summary>
    /// Sends a GET to the API-key-protected list endpoint with headers computed exactly as documented
    /// in docs/api-keys.md: X-API-KEY, X-TIMESTAMP (ms) and X-SIGNATURE = hex HMAC-SHA256 over
    /// timestamp + "\n" + METHOD + "\n" + pathAndQuery + "\n" + sha256Hex(body).
    /// </summary>
    private Task<HttpResponseMessage> SendSignedAsync(
        string pathAndQuery,
        ApiKeyCreatedBody key,
        long? timestampOverride = null,
        string? signatureOverride = null
    )
    {
        var client = factory.CreateHttpsClient();
        var timestamp = timestampOverride ?? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var bodyHash = Convert.ToHexString(SHA256.HashData([])).ToLowerInvariant();
        var canonical = $"{timestamp}\nGET\n{pathAndQuery}\n{bodyHash}";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key.Secret));
        var signature =
            signatureOverride
            ?? Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();

        var request = new HttpRequestMessage(HttpMethod.Get, pathAndQuery);
        request.Headers.Add("X-API-KEY", key.KeyId);
        request.Headers.Add("X-TIMESTAMP", timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.Add("X-SIGNATURE", signature);
        return client.SendAsync(request, Ct);
    }

    private sealed record LoginBody(string AccessToken);

    private sealed record ApiKeyCreatedBody(
        Guid Id,
        string KeyId,
        string Secret,
        string Label,
        IReadOnlyList<string> Scopes
    );

    private sealed record ApiKeyItem(Guid Id, string KeyId, string Label, IReadOnlyList<string> Scopes);
}
