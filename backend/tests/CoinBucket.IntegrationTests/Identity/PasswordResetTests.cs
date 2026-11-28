using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public class PasswordResetTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private const string NewPassword = "N3wPassword!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Forgot_password_returns_identical_202_for_known_and_unknown_emails()
    {
        var client = factory.CreateHttpsClient();
        var email = $"forgot-{Guid.NewGuid():N}@example.com";
        await RegisterAsync(client, email);

        var known = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email }, Ct);
        var unknown = await client.PostAsJsonAsync(
            "/api/auth/forgot-password",
            new { email = $"ghost-{Guid.NewGuid():N}@example.com" },
            Ct
        );

        known.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await known.Content.ReadAsStringAsync(Ct)).ShouldBe(await unknown.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Reset_password_changes_password_and_revokes_every_session()
    {
        var client = factory.CreateHttpsClient();
        var email = $"reset-{Guid.NewGuid():N}@example.com";
        var user = await RegisterAsync(client, email);

        // An active session exists (refresh cookie on this client).
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);

        var token = await GenerateResetTokenAsync(user.Id);
        var reset = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new
            {
                userId = user.Id,
                token,
                newPassword = NewPassword,
            },
            Ct
        );
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);

        // No tokens are returned; the session is gone.
        (await client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Old password is dead, new password works.
        (await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (
            await client.PostAsJsonAsync("/api/auth/login", new { email, password = NewPassword }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_token_is_single_use()
    {
        var client = factory.CreateHttpsClient();
        var email = $"single-{Guid.NewGuid():N}@example.com";
        var user = await RegisterAsync(client, email);
        var token = await GenerateResetTokenAsync(user.Id);

        var first = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new
            {
                userId = user.Id,
                token,
                newPassword = NewPassword,
            },
            Ct
        );
        first.StatusCode.ShouldBe(HttpStatusCode.OK);

        var replay = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new
            {
                userId = user.Id,
                token,
                newPassword = "Another-Password1",
            },
            Ct
        );
        replay.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Reset_password_with_invalid_token_is_bad_request()
    {
        var client = factory.CreateHttpsClient();
        var email = $"badtoken-{Guid.NewGuid():N}@example.com";
        var user = await RegisterAsync(client, email);

        var reset = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new
            {
                userId = user.Id,
                token = "bogus",
                newPassword = NewPassword,
            },
            Ct
        );
        reset.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task<RegisteredUser> RegisterAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Roger",
            },
            Ct
        );
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // Register no longer returns the user id (anti-enumeration); log in and read the profile instead.
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<LoginResponse>(Ct))!;
        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var me = await client.SendAsync(meRequest, Ct);
        return (await me.Content.ReadFromJsonAsync<RegisteredUser>(Ct))!;
    }

    private async Task<string> GenerateResetTokenAsync(Guid userId)
    {
        using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var user = await userManager.FindByIdAsync(userId.ToString());
        return await userManager.GeneratePasswordResetTokenAsync(user!);
    }

    private sealed record RegisteredUser(Guid Id, string Email, string DisplayName, bool EmailConfirmed);

    private sealed record LoginResponse(string AccessToken);
}
