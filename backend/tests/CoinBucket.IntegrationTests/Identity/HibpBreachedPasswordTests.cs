using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Identity;

/// <summary>
/// SEC-006: the HIBP k-anonymity check. The check is disabled by default (offline dev and hermetic
/// tests must work), so the default-register case passes without network access. The enabled case is
/// adaptive: when api.pwnedpasswords.com is reachable, a known-breached password must be rejected
/// (Identity.PasswordBreached); when it is not reachable, the checker fails open and the register
/// succeeds — either outcome proves no crash and the documented behaviour.
/// </summary>
[Collection(ApiCollection.Name)]
public class HibpBreachedPasswordTests(ApiFactory factory)
{
    /// <summary>A password known to appear in the HIBP corpus (verified: suffix count = 1).</summary>
    private const string BreachedPassword = "N3wPassword!";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_works_with_the_check_disabled_by_default()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = $"hibp-off-{Guid.NewGuid():N}@example.com",
                password = BreachedPassword,
                displayName = "Hibp Off",
            },
            Ct
        );

        // The default configuration never calls HIBP, so even a breached password is accepted.
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Enabled_check_rejects_breached_and_allows_random_passwords()
    {
        using var enabledFactory = factory.WithWebHostBuilder(b => b.UseSetting("Identity:Hibp:Enabled", "true"));
        var client = enabledFactory.CreateClient();

        var random = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = $"hibp-random-{Guid.NewGuid():N}@example.com",
                password = $"Fresh-{Guid.NewGuid():N}!",
                displayName = "Hibp Random",
            },
            Ct
        );
        random.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var breached = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = $"hibp-bad-{Guid.NewGuid():N}@example.com",
                password = BreachedPassword,
                displayName = "Hibp Bad",
            },
            Ct
        );

        if (await IsHibpReachableAsync())
        {
            breached.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await breached.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.PasswordBreached");
        }
        else
        {
            // Fail-open: an unreachable HIBP must never block registration.
            breached.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }
    }

    private static async Task<bool> IsHibpReachableAsync()
    {
        try
        {
            using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using var response = await probe.GetAsync("https://api.pwnedpasswords.com/range/00000", Ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
