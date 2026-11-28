using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Kyc;

/// <summary>
/// KYC user-facing flow (KYC-001/002): submit an application, drive the simulated provider decision
/// through the dev-only endpoint (which runs the real webhook processing path), and read the profile.
/// Requires the orchestrator to have registered the Kyc and Audit modules in the API host.
/// </summary>
[Collection(ApiCollection.Name)]
public class KycEndpointsTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Get_my_profile_requires_authentication()
    {
        var client = factory.CreateHttpsClient();
        (await client.GetAsync("/api/kyc/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_my_profile_returns_tier0_none_without_application()
    {
        var client = await AuthenticatedClientAsync();

        var profile = await client.GetFromJsonAsync<KycProfileResponse>("/api/kyc/me", Ct);

        profile.ShouldNotBeNull();
        profile.Tier.ShouldBe(0);
        profile.Status.ShouldBe("none");
    }

    [Fact]
    public async Task Submit_then_simulated_approval_grants_the_tier()
    {
        var client = await AuthenticatedClientAsync();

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

        var profile = await client.GetFromJsonAsync<KycProfileResponse>("/api/kyc/me", Ct);
        profile!.Status.ShouldBe("approved");
    }

    [Fact]
    public async Task Submit_for_invalid_tier_is_rejected()
    {
        var client = await AuthenticatedClientAsync();

        var submit = await client.PostAsJsonAsync("/api/kyc/submit", new { tier = 0 }, Ct);

        submit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Simulated_decision_on_foreign_reference_is_forbidden()
    {
        var owner = await AuthenticatedClientAsync();
        var submit = await owner.PostAsJsonAsync("/api/kyc/submit", new { tier = 1 }, Ct);
        var submitted = (await submit.Content.ReadFromJsonAsync<KycProfileResponse>(Ct))!;

        var other = await AuthenticatedClientAsync();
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
        var client = await AuthenticatedClientAsync();

        (await client.GetAsync("/api/kyc/admin/reviews", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/kyc/admin/limits", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<HttpClient> AuthenticatedClientAsync()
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
        return client;
    }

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

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt);
}
