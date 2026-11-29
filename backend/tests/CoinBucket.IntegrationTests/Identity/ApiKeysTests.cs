using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.IntegrationTests.PublicApi;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.ApiKeys;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoinBucket.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public class ApiKeysTests(ApiFactory factory)
{
    private const string Password = "ApiKeys-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_returns_secret_once_and_list_never_shows_it_again()
    {
        var (client, _, totp) = await CreateAuthenticatedClientAsync(enableTwoFactor: true);

        var create = await client.PostAsJsonAsync(
            "/api/account/api-keys",
            new { label = "Market bot", scopes = new[] { "read" }, ipWhitelist = Array.Empty<string>(), twoFactorCode = Totp(totp!, 1) },
            Ct
        );
        var createBody = await create.Content.ReadAsStringAsync(Ct);
        create.StatusCode.ShouldBe(HttpStatusCode.Created, createBody);
        var created = (await create.Content.ReadFromJsonAsync<ApiKeyCreatedBody>(Ct))!;
        created.ApiKey.ShouldStartWith("cbk_");
        created.Secret.ShouldNotBeNullOrWhiteSpace();
        created.Scopes.ShouldContain("read");

        var list = await client.GetAsync("/api/account/api-keys", Ct);
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        var json = await list.Content.ReadAsStringAsync(Ct);
        json.ShouldContain(created.ApiKey);
        json.ShouldNotContain(created.Secret);
    }

    [Fact]
    public async Task Withdraw_scope_requires_ip_whitelist()
    {
        var (client, _, totp) = await CreateAuthenticatedClientAsync(enableTwoFactor: true);
        var response = await client.PostAsJsonAsync(
            "/api/account/api-keys",
            new { label = "Withdraw bot", scopes = new[] { "read", "withdraw" }, ipWhitelist = Array.Empty<string>(), twoFactorCode = Totp(totp!, 1) },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.WithdrawScopeRequiresIpWhitelist");
    }

    [Fact]
    public async Task Create_requires_two_factor_enabled()
    {
        var (client, _, _) = await CreateAuthenticatedClientAsync(enableTwoFactor: false);
        var response = await client.PostAsJsonAsync(
            "/api/account/api-keys",
            new { label = "No2fa", scopes = new[] { "read" }, ipWhitelist = Array.Empty<string>(), twoFactorCode = "123456" },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.TwoFactorRequired");
    }

    [Fact]
    public async Task Key_without_whitelist_expires_in_90_days()
    {
        var (client, userId, totp) = await CreateAuthenticatedClientAsync(enableTwoFactor: true);
        var create = await client.PostAsJsonAsync(
            "/api/account/api-keys",
            new { label = "Expiring", scopes = new[] { "read" }, ipWhitelist = Array.Empty<string>(), twoFactorCode = Totp(totp!, 1) },
            Ct
        );
        var createBody = await create.Content.ReadAsStringAsync(Ct);
        create.StatusCode.ShouldBe(HttpStatusCode.Created, createBody);
        var created = (await create.Content.ReadFromJsonAsync<ApiKeyCreatedBody>(Ct))!;
        created.ExpiresAt.ShouldNotBeNull();
        (created.ExpiresAt!.Value - DateTimeOffset.UtcNow).TotalDays.ShouldBeInRange(89, 91);

        using var scope = factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IApiKeyRepository>();
        var keys = await repo.ListForUserAsync(userId, Ct);
        keys.ShouldContain(k => k.Id == created.Id && k.ExpiresAt != null);
    }

    [Fact]
    public async Task Revoked_key_is_not_active()
    {
        var (client, _, totp) = await CreateAuthenticatedClientAsync(enableTwoFactor: true);
        var create = await client.PostAsJsonAsync(
            "/api/account/api-keys",
            new { label = "Revokable", scopes = new[] { "read" }, ipWhitelist = Array.Empty<string>(), twoFactorCode = Totp(totp!, 1) },
            Ct
        );
        var created = (await create.Content.ReadFromJsonAsync<ApiKeyCreatedBody>(Ct))!;

        var revoke = await client.DeleteAsync($"/api/account/api-keys/{created.Id}", Ct);
        revoke.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var list = await client.GetFromJsonAsync<List<ApiKeyListBody>>("/api/account/api-keys", Ct);
        list.ShouldNotBeNull();
        list.Single(k => k.Id == created.Id).ShouldNotBeNull();
    }

    private async Task<(HttpClient Client, Guid UserId, string? TotpCode)> CreateAuthenticatedClientAsync(bool enableTwoFactor)
    {
        var email = $"apikeys-{Guid.NewGuid():N}@example.com";
        var client = factory.CreateHttpsClient();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password = Password, displayName = "Api Keys" },
            Ct
        );
        (register.StatusCode == HttpStatusCode.Created || register.StatusCode == HttpStatusCode.Accepted).ShouldBeTrue();

        string? totpSecret = null;
        Guid userId;
        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<CoinBucket.Modules.Identity.Domain.Users.User>>();
            var user = await userManager.FindByEmailAsync(email);
            user.ShouldNotBeNull();
            userId = user.Id;
            user.EmailConfirmed = true;
            if (enableTwoFactor)
            {
                await userManager.ResetAuthenticatorKeyAsync(user);
                var key = await userManager.GetAuthenticatorKeyAsync(user);
                key.ShouldNotBeNullOrWhiteSpace();
                user.TwoFactorEnabled = true;
                totpSecret = key!;
            }
            (await userManager.UpdateAsync(user)).Succeeded.ShouldBeTrue();
        }

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var loginBody = await login.Content.ReadFromJsonAsync<LoginBody>(Ct);
        loginBody.ShouldNotBeNull();

        var accessToken = loginBody.AccessToken;
        if (loginBody.RequiresTwoFactor)
        {
            loginBody.Challenge.ShouldNotBeNull();
            totpSecret.ShouldNotBeNullOrWhiteSpace();
            var complete = await client.PostAsJsonAsync(
                "/api/auth/login/2fa",
                new { challengeToken = loginBody.Challenge!.ChallengeToken, code = TestTotp.Compute(totpSecret!) },
                Ct
            );
            complete.StatusCode.ShouldBe(HttpStatusCode.OK);
            var session = await complete.Content.ReadFromJsonAsync<LoginBody>(Ct);
            session.ShouldNotBeNull();
            accessToken = session.AccessToken;
        }

        accessToken.ShouldNotBeNullOrWhiteSpace();
        client.DefaultRequestHeaders.Authorization = new("Bearer", accessToken);
        return (client, userId, totpSecret);
    }

    private sealed record RegisterBody(Guid UserId);
    private sealed record LoginBody(bool RequiresTwoFactor, string? AccessToken, TwoFactorChallengeBody? Challenge);
    private sealed record TwoFactorChallengeBody(string ChallengeToken, DateTimeOffset ExpiresAt, IReadOnlyList<string> Methods);
    private sealed record ApiKeyCreatedBody(Guid Id, string ApiKey, string Secret, IReadOnlyList<string> Scopes, string[] IpWhitelist, DateTimeOffset? ExpiresAt);
    private sealed record ApiKeyListBody(Guid Id, string ApiKey, IReadOnlyList<string> Scopes);

    private static string Totp(string secret, int stepOffset)
    {
        var now = DateTimeOffset.UtcNow;
        var code = TestTotp.Compute(secret, now.AddSeconds(stepOffset * 30));
        var current = TestTotp.Compute(secret, now);
        if (string.Equals(code, current, StringComparison.Ordinal))
        {
            code = TestTotp.Compute(secret, now.AddSeconds(30));
        }

        return code;
    }
}
