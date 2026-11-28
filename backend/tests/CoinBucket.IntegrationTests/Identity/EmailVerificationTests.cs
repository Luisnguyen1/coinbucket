using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public class EmailVerificationTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Verify_email_with_identity_token_confirms_the_address()
    {
        var client = factory.CreateHttpsClient();
        var (user, email) = await RegisterAsync(client);

        user.EmailConfirmed.ShouldBeFalse();

        var token = await GenerateTokenAsync(
            user.Id,
            (userManager, u) => userManager.GenerateEmailConfirmationTokenAsync(u)
        );
        var verify = await client.PostAsJsonAsync("/api/auth/verify-email", new { userId = user.Id, token }, Ct);
        verify.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            (await LoginAsync(client, email)).AccessToken
        );
        var me = await client.GetFromJsonAsync<RegisteredUser>("/api/auth/me", Ct);
        me!.EmailConfirmed.ShouldBeTrue();
    }

    [Fact]
    public async Task Verify_email_twice_is_idempotent()
    {
        var client = factory.CreateHttpsClient();
        var (user, _) = await RegisterAsync(client);

        var token = await GenerateTokenAsync(
            user.Id,
            (userManager, u) => userManager.GenerateEmailConfirmationTokenAsync(u)
        );

        (
            await client.PostAsJsonAsync("/api/auth/verify-email", new { userId = user.Id, token }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (
            await client.PostAsJsonAsync("/api/auth/verify-email", new { userId = user.Id, token }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Verify_email_with_invalid_token_is_bad_request()
    {
        var client = factory.CreateHttpsClient();
        var (user, _) = await RegisterAsync(client);

        var verify = await client.PostAsJsonAsync(
            "/api/auth/verify-email",
            new { userId = user.Id, token = "not-a-real-token" },
            Ct
        );
        verify.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Verify_email_for_unknown_user_is_not_found()
    {
        var client = factory.CreateHttpsClient();

        var verify = await client.PostAsJsonAsync(
            "/api/auth/verify-email",
            new { userId = Guid.NewGuid(), token = "whatever" },
            Ct
        );
        verify.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Resend_verification_returns_same_response_for_known_and_unknown_emails()
    {
        var client = factory.CreateHttpsClient();
        var (_, email) = await RegisterAsync(client);

        var known = await client.PostAsJsonAsync("/api/auth/resend-verification", new { email }, Ct);
        var unknown = await client.PostAsJsonAsync(
            "/api/auth/resend-verification",
            new { email = $"ghost-{Guid.NewGuid():N}@example.com" },
            Ct
        );

        known.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await known.Content.ReadAsStringAsync(Ct)).ShouldBe(await unknown.Content.ReadAsStringAsync(Ct));
    }

    private async Task<(RegisteredUser User, string Email)> RegisterAsync(HttpClient client)
    {
        var email = $"verify-{Guid.NewGuid():N}@example.com";
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Vera",
            },
            Ct
        );
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // Register no longer returns the user id (anti-enumeration); log in and read the profile instead.
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var me = await client.SendAsync(meRequest, Ct);
        var user = (await me.Content.ReadFromJsonAsync<RegisteredUser>(Ct))!;
        return (user, email);
    }

    private static async Task<AuthResponse> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    private async Task<string> GenerateTokenAsync(Guid userId, Func<UserManager<User>, User, Task<string>> generate)
    {
        using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = await userManager.FindByIdAsync(userId.ToString());
        return await generate(userManager, user!);
    }

    private sealed record RegisteredUser(Guid Id, string Email, string DisplayName, bool EmailConfirmed);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt);
}
