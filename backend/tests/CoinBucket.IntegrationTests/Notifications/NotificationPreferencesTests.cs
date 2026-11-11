using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Notifications;

/// <summary>
/// Notification preferences (NTF-003): defaults are all-on, non-Security channels can be toggled, and
/// Security is rejected with Ntf.SecurityNotificationsRequired. Requires the Notifications module to be
/// wired into the API host.
/// </summary>
[Collection(ApiCollection.Name)]
public class NotificationPreferencesTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Preferences_endpoints_require_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/notifications/preferences", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (
            await client.PutAsJsonAsync("/api/notifications/preferences", new { items = Array.Empty<object>() }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Defaults_enable_every_category_on_both_channels()
    {
        var client = await LoginClientAsync();

        var preferences = await client.GetFromJsonAsync<PreferencesResponse>("/api/notifications/preferences", Ct);

        preferences!.Items.Count.ShouldBe(4);
        preferences.Items.ShouldAllBe(i => i.EmailEnabled && i.InAppEnabled);
        preferences
            .Items.Select(i => i.Category)
            .OrderBy(c => c)
            .ShouldBe(["Account", "Marketing", "Security", "Trading"], ignoreOrder: false);
    }

    [Fact]
    public async Task Marketing_and_trading_can_be_disabled_and_re_enabled()
    {
        var client = await LoginClientAsync();

        var update = await client.PutAsJsonAsync(
            "/api/notifications/preferences",
            new PreferencesRequest([
                new PreferenceItem("Security", true, true),
                new PreferenceItem("Account", true, false),
                new PreferenceItem("Trading", false, false),
                new PreferenceItem("Marketing", false, true),
            ]),
            Ct
        );
        update.StatusCode.ShouldBe(HttpStatusCode.OK);

        var preferences = await client.GetFromJsonAsync<PreferencesResponse>("/api/notifications/preferences", Ct);
        preferences!.Items.Single(i => i.Category == "Trading").EmailEnabled.ShouldBeFalse();
        preferences.Items.Single(i => i.Category == "Trading").InAppEnabled.ShouldBeFalse();
        preferences.Items.Single(i => i.Category == "Account").InAppEnabled.ShouldBeFalse();
        preferences.Items.Single(i => i.Category == "Marketing").EmailEnabled.ShouldBeFalse();
        preferences.Items.Single(i => i.Category == "Security").EmailEnabled.ShouldBeTrue();

        // Re-enabling works (rows are updated, not duplicated).
        await client.PutAsJsonAsync(
            "/api/notifications/preferences",
            new PreferencesRequest([
                new PreferenceItem("Security", true, true),
                new PreferenceItem("Account", true, true),
                new PreferenceItem("Trading", true, true),
                new PreferenceItem("Marketing", true, true),
            ]),
            Ct
        );
        preferences = await client.GetFromJsonAsync<PreferencesResponse>("/api/notifications/preferences", Ct);
        preferences!.Items.ShouldAllBe(i => i.EmailEnabled && i.InAppEnabled);
    }

    [Fact]
    public async Task Disabling_security_notifications_is_rejected_with_stable_error_code()
    {
        var client = await LoginClientAsync();

        var response = await client.PutAsJsonAsync(
            "/api/notifications/preferences",
            new PreferencesRequest([
                new PreferenceItem("Security", false, true),
                new PreferenceItem("Account", true, true),
                new PreferenceItem("Trading", true, true),
                new PreferenceItem("Marketing", true, true),
            ]),
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldContain("Ntf.SecurityNotificationsRequired");
    }

    [Fact]
    public async Task Partial_category_sets_are_rejected_as_validation_errors()
    {
        var client = await LoginClientAsync();

        var response = await client.PutAsJsonAsync(
            "/api/notifications/preferences",
            new PreferencesRequest([new PreferenceItem("Security", true, true)]),
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<HttpClient> LoginClientAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Pref Tester",
            },
            Ct
        );
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    private sealed record AuthResponse(string AccessToken);

    private sealed record PreferencesRequest(IReadOnlyList<PreferenceItem> Items);

    private sealed record PreferenceItem(string Category, bool EmailEnabled, bool InAppEnabled);

    private sealed record PreferencesResponse(IReadOnlyList<PreferenceItem> Items);
}
