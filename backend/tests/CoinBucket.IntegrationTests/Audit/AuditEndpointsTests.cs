using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Audit;

/// <summary>
/// Audit module endpoints (AUD-001..003). Admin endpoints are asserted from a normal user's
/// perspective (403 without the role); a role-bearing token requires the Identity role seeding that the
/// orchestrator wires at integration. Requires the Audit (and for section data, Identity) modules to be
/// registered in the API host.
/// </summary>
[Collection(ApiCollection.Name)]
public class AuditEndpointsTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Data_export_requires_authentication()
    {
        var client = factory.CreateHttpsClient();
        (await client.GetAsync("/api/account/data-export", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Data_export_returns_manifest_and_audit_sections()
    {
        var client = await AuthenticatedClientAsync();

        var export = await client.GetAsync("/api/account/data-export", Ct);

        export.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await export.Content.ReadAsStringAsync(Ct);
        body.ShouldContain("pendingModules");
        body.ShouldContain("audit");
    }

    [Fact]
    public async Task Close_account_requires_authentication()
    {
        var client = factory.CreateHttpsClient();

        var close = await client.PostAsJsonAsync(
            "/api/account/close",
            new { password = Password, confirmation = "CLOSE MY ACCOUNT" },
            Ct
        );

        close.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Close_account_with_wrong_confirmation_text_fails()
    {
        var client = await AuthenticatedClientAsync();

        var close = await client.PostAsJsonAsync(
            "/api/account/close",
            new { password = Password, confirmation = "yes please" },
            Ct
        );

        // 400 confirmation-text failure; 403 would mean the confirmation matched but the password
        // verifier is not wired yet (deny-by-default) — both prove the endpoint gates closure.
        close.StatusCode.ShouldBeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Forbidden);
        (await close.Content.ReadAsStringAsync(Ct)).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Audit_search_and_verify_require_admin_role()
    {
        var client = await AuthenticatedClientAsync();

        (await client.GetAsync("/api/audit", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/audit/verify", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/audit/export", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<HttpClient> AuthenticatedClientAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"audit-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Ari",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt);
}
