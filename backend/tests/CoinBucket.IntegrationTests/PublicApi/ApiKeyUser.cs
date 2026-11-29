using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.ApiKeys;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CoinBucket.IntegrationTests.PublicApi;

internal sealed class ApiKeyUser(ApiFactory factory, string keyId, string secret, Guid userId)
{
    public Guid UserId { get; } = userId;
    public string KeyId { get; } = keyId;
    public string Secret { get; } = secret;

    public static async Task<ApiKeyUser> CreateAsync(ApiFactory factory, params string[] scopes)
    {
        var email = $"pubapi-{Guid.NewGuid():N}@example.com";
        const string password = "PubApi-Passw0rd!";
        var client = factory.CreateHttpsClient();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password, displayName = "Pub API" },
            TestContext.Current.CancellationToken
        );
        (register.StatusCode == HttpStatusCode.Created || register.StatusCode == HttpStatusCode.Accepted).ShouldBeTrue();

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<CoinBucket.Modules.Identity.Domain.Users.User>>();
        var user = await userManager.FindByEmailAsync(email);
        user.ShouldNotBeNull();
        user.EmailConfirmed = true;
        user.TwoFactorEnabled = true;
        (await userManager.UpdateAsync(user)).Succeeded.ShouldBeTrue();

        if (!ApiKeyScopeNames.TryParse(scopes, out var parsedScopes))
        {
            throw new InvalidOperationException("Invalid scopes");
        }

        var ipWhitelist = parsedScopes.HasFlag(ApiKeyScopes.Withdraw)
            ? new[] { "0.0.0.0/0", "::/0" }
            : Array.Empty<string>();

        var keyId = GenerateKeyId();
        var secret = GenerateSecret();
        var repo = scope.ServiceProvider.GetRequiredService<IApiKeyRepository>();
        var protector = scope.ServiceProvider.GetRequiredService<IApiKeySecretProtector>();
        var now = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        var entity = ApiKey.Create(user.Id, "test", keyId, protector.Protect(secret), parsedScopes, ipWhitelist, now);
        repo.Add(entity);
        await repo.SaveChangesAsync(TestContext.Current.CancellationToken);

        return new ApiKeyUser(factory, keyId, secret, user.Id);
    }

    public Task<HttpResponseMessage> GetAsync(string pathAndQuery) =>
        SignedRequest.SendAsync(factory.CreateHttpsClient(), HttpMethod.Get, pathAndQuery, KeyId, Secret);

    public Task<HttpResponseMessage> PostJsonAsync(string pathAndQuery, object body) =>
        SignedRequest.SendAsync(
            factory.CreateHttpsClient(),
            HttpMethod.Post,
            pathAndQuery,
            KeyId,
            Secret,
            jsonBody: System.Text.Json.JsonSerializer.Serialize(body)
        );

    public Task<HttpResponseMessage> DeleteAsync(string pathAndQuery) =>
        SignedRequest.SendAsync(factory.CreateHttpsClient(), HttpMethod.Delete, pathAndQuery, KeyId, Secret);

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string pathAndQuery, string? jsonBody = null) =>
        SignedRequest.SendAsync(factory.CreateHttpsClient(), method, pathAndQuery, KeyId, Secret, jsonBody: jsonBody);

    public async Task CreditAsync(string asset, decimal amount)
    {
        using var scope = factory.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<CoinBucket.Modules.Ledger.Contracts.ILedgerApi>();
        await ledger.EnsureAccountsAsync(UserId, TestContext.Current.CancellationToken);
        var referenceId = Guid.CreateVersion7();
        var result = await ledger.PostAsync(
            new CoinBucket.Modules.Ledger.Contracts.JournalEntryRequest(
                "Deposit",
                referenceId,
                [
                    new CoinBucket.Modules.Ledger.Contracts.LedgerPostingRequest(null, CoinBucket.Modules.Ledger.Contracts.LedgerAccountPurpose.Custody, asset, -amount),
                    new CoinBucket.Modules.Ledger.Contracts.LedgerPostingRequest(UserId, CoinBucket.Modules.Ledger.Contracts.LedgerAccountPurpose.Available, asset, amount),
                ],
                CoinBucket.Modules.Ledger.Contracts.LedgerActorType.System,
                Memo: "integration test"
            ),
            TestContext.Current.CancellationToken
        );
        if (result.IsFailure)
        {
            throw new InvalidOperationException(result.Error.Description);
        }
    }

    private static string GenerateKeyId()
    {
        const string alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        var chars = new char[32];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = alphabet[bytes[i] % alphabet.Length];
        }

        return "cbk_" + new string(chars);
    }

    private static string GenerateSecret() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private sealed record RegisterBody(Guid UserId);
}
