using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Market;

/// <summary>
/// AI agent endpoint (server-sent events). The test host has no OpenRouter key, so every run exercises the
/// deterministic quantitative fallback — the contract (event types, auth-dependent tools, validation) is the same.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AgentChatTests(ApiFactory api)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Agent_chat_streams_events_and_falls_back_without_llm()
    {
        var client = api.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/market/agent/chat",
            new
            {
                messages = new[] { new { role = "user", content = "Analyze bitcoin" } },
                language = "en",
                focusSlugs = new[] { "bitcoin" },
            },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/event-stream");

        var events = await ReadEventsAsync(response);
        var started = events.First();
        started.GetProperty("type").GetString().ShouldBe("started");
        started.GetProperty("authenticated").GetBoolean().ShouldBeFalse();
        started.GetProperty("tools").EnumerateArray().Select(t => t.GetString()).ShouldNotContain("update_watchlist");

        events.ShouldContain(e => e.GetProperty("type").GetString() == "delta");
        var done = events.Last();
        done.GetProperty("type").GetString().ShouldBe("done");
        done.GetProperty("usedFallback").GetBoolean().ShouldBeTrue();
        done.GetProperty("coins").EnumerateArray().ShouldContain(c => c.GetProperty("slug").GetString() == "bitcoin");
    }

    [Fact]
    public async Task Agent_chat_offers_personal_tools_to_signed_in_users()
    {
        var client = await AuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/api/market/agent/chat",
            new { messages = new[] { new { role = "user", content = "Show my watchlist" } }, language = "en" },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var started = (await ReadEventsAsync(response)).First();
        started.GetProperty("authenticated").GetBoolean().ShouldBeTrue();
        started.GetProperty("tools").EnumerateArray().Select(t => t.GetString()).ShouldContain("update_watchlist");
    }

    [Fact]
    public async Task Agent_chat_rejects_invalid_requests()
    {
        var client = api.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/market/agent/chat",
            new
            {
                messages = new[]
                {
                    new { role = "user", content = "hi" },
                    new { role = "assistant", content = "hello" },
                },
                interval = "5m",
            },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task<List<JsonElement>> ReadEventsAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync(Ct);
        return body.Split('\n')
            .Where(line => line.StartsWith("data: ", StringComparison.Ordinal))
            .Select(line => JsonDocument.Parse(line["data: ".Length..]).RootElement.Clone())
            .ToList();
    }

    private async Task<HttpClient> AuthenticatedClientAsync()
    {
        var client = api.CreateHttpsClient();
        var email = $"agent-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Agent",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = await login.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.GetProperty("accessToken").GetString()
        );
        return client;
    }
}
