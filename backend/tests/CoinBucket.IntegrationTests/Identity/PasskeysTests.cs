using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Identity;

/// <summary>
/// Passkey endpoint coverage for what a test host can verify without a real authenticator: options
/// generation, auth requirements, challenge validation and uniform failure codes. The cryptographic
/// attestation/assertion paths need a genuine WebAuthn client and are covered by the ceremony design.
/// </summary>
[Collection(ApiCollection.Name)]
public class PasskeysTests(ApiFactory factory)
{
    private const string Password = "Passkey-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_options_require_authentication()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/auth/passkeys/register/options", new { label = "Key" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Register_options_return_webauthn_creation_options()
    {
        var client = factory.CreateHttpsClient();
        var (token, _) = await RegisterAsync(client);

        var options = await GetRegisterOptionsAsync(client, token, "Windows Hello");

        options.Rp.Id.ShouldBe("localhost");
        options.Rp.Name.ShouldBe("CoinBucket");
        options.Attestation.ShouldBe("none");
        options.Timeout.ShouldBe((ulong)180000);
        options.AuthenticatorSelection.ResidentKey.ShouldBe("preferred");
        options.AuthenticatorSelection.UserVerification.ShouldBe("preferred");
        options.ExcludeCredentials.ShouldBeEmpty();
        options.PubKeyCredParams.ShouldContain(p => p.Alg == -7); // ES256
        Base64UrlDecode(options.Challenge).Length.ShouldBeGreaterThanOrEqualTo(32);
        // User handle: 32 ASCII chars of the user id, never the email.
        Base64UrlDecode(options.User.Id).Length.ShouldBe(32);
        options.User.Name.ShouldNotBeNull();
    }

    [Fact]
    public async Task Register_verify_with_unknown_challenge_returns_400_InvalidPasskeyChallenge()
    {
        var client = factory.CreateHttpsClient();
        var (token, _) = await RegisterAsync(client);

        var bogus = new
        {
            attestationResponse = new
            {
                id = "b2Z0ZW4",
                rawId = Base64UrlEncode([1, 2, 3, 4]),
                type = "public-key",
                response = new
                {
                    attestationObject = Base64UrlEncode([5, 6, 7, 8]),
                    clientDataJSON = ClientDataJson(
                        "webauthn.create",
                        Base64UrlEncode(RandomNumberGenerator.GetBytes(32))
                    ),
                    transports = new[] { "usb" },
                },
            },
        };

        var response = await PostAsync(client, token, "/api/auth/passkeys/register/verify", bogus);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("Identity.InvalidPasskeyChallenge");
    }

    [Fact]
    public async Task Register_verify_with_malformed_base64url_returns_400()
    {
        var client = factory.CreateHttpsClient();
        var (token, _) = await RegisterAsync(client);

        var malformed = new
        {
            attestationResponse = new
            {
                id = "b2Z0ZW4",
                rawId = "not+base64url!",
                type = "public-key",
                response = new { attestationObject = "AAAA", clientDataJSON = "AAAA" },
            },
        };

        var response = await PostAsync(client, token, "/api/auth/passkeys/register/verify", malformed);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("Identity.InvalidPasskeyChallenge");
    }

    [Fact]
    public async Task Login_options_with_garbage_ticket_is_401()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/auth/passkeys/login/options", new { ticket = "garbage" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_options_for_2fa_account_without_passkeys_returns_400_PasskeyNotConfigured()
    {
        var client = factory.CreateHttpsClient();
        var (token, email) = await RegisterAsync(client);
        await EnableTwoFactorAsync(client, token);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        var challenge = await login.Content.ReadFromJsonAsync<LoginOutcomeBody>(Ct);
        challenge!.Ticket.ShouldNotBeNullOrWhiteSpace();

        var response = await client.PostAsJsonAsync(
            "/api/auth/passkeys/login/options",
            new { ticket = challenge.Ticket },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("Identity.PasskeyNotConfigured");
    }

    [Fact]
    public async Task Passwordless_options_without_email_offer_discoverable_credentials()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync("/api/auth/passkeys/passwordless/options", new { }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var options = await response.Content.ReadFromJsonAsync<AssertionOptionsBody>(Ct);
        options!.RpId.ShouldBe("localhost");
        options.UserVerification.ShouldBe("preferred");
        options.AllowCredentials.ShouldBeEmpty();
        options.Timeout.ShouldBe((ulong)180000);
        Base64UrlDecode(options.Challenge).Length.ShouldBeGreaterThanOrEqualTo(32);
    }

    [Fact]
    public async Task Passwordless_options_for_unknown_email_return_the_same_discoverable_shape()
    {
        var client = factory.CreateHttpsClient();

        var known = await client.PostAsJsonAsync(
            "/api/auth/passkeys/passwordless/options",
            new { email = "definitely-not-registered@example.com" },
            Ct
        );
        var unknown = await client.PostAsJsonAsync("/api/auth/passkeys/passwordless/options", new { }, Ct);

        // No account enumeration: both responses look identical apart from the random challenge.
        known.StatusCode.ShouldBe(HttpStatusCode.OK);
        var knownBody = await known.Content.ReadFromJsonAsync<AssertionOptionsBody>(Ct);
        var unknownBody = await unknown.Content.ReadFromJsonAsync<AssertionOptionsBody>(Ct);
        knownBody!.AllowCredentials.ShouldBeEmpty();
        knownBody.RpId.ShouldBe(unknownBody!.RpId);
        knownBody.Timeout.ShouldBe(unknownBody.Timeout);
        knownBody.UserVerification.ShouldBe(unknownBody.UserVerification);
    }

    [Fact]
    public async Task Passwordless_verify_with_unknown_challenge_returns_400_InvalidPasskeyChallenge()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/passkeys/passwordless/verify",
            AssertionBody("webauthn.get", Base64UrlEncode(RandomNumberGenerator.GetBytes(32))),
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("Identity.InvalidPasskeyChallenge");
    }

    [Fact]
    public async Task Passwordless_verify_cannot_replay_a_registration_challenge()
    {
        var client = factory.CreateHttpsClient();
        var (token, _) = await RegisterAsync(client);

        // A live registration challenge exists in the store, but under the "register" purpose key.
        var options = await GetRegisterOptionsAsync(client, token);

        var response = await client.PostAsJsonAsync(
            "/api/auth/passkeys/passwordless/verify",
            AssertionBody("webauthn.get", options.Challenge),
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorCodeAsync(response)).ShouldBe("Identity.InvalidPasskeyChallenge");
    }

    [Fact]
    public async Task Passkey_management_requires_authentication_and_reports_unknown_ids()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/auth/passkeys", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.DeleteAsync($"/api/auth/passkeys/{Guid.NewGuid()}", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );

        var (token, _) = await RegisterAsync(client);
        var list = await GetAsync(client, token, "/api/auth/passkeys");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await list.Content.ReadFromJsonAsync<List<PasskeyBody>>(Ct)).ShouldBeEmpty();

        var delete = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Delete, $"/api/auth/passkeys/{Guid.NewGuid()}")
            {
                Headers = { Authorization = new("Bearer", token) },
            },
            Ct
        );
        delete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<(string Token, string Email)> RegisterAsync(HttpClient client)
    {
        var email = $"passkey-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Passkey User",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // Verify the email so security flows that require a verified address (2FA setup) work.
        using (var scope = factory.Services.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = await userManager.FindByEmailAsync(email);
            var token = await userManager.GenerateEmailConfirmationTokenAsync(user!);
            await client.PostAsJsonAsync("/api/auth/verify-email", new { userId = user!.Id, token }, Ct);
        }

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        var body = await login.Content.ReadFromJsonAsync<LoginOutcomeBody>(Ct);
        return (body!.AccessToken!, email);
    }

    private async Task EnableTwoFactorAsync(HttpClient client, string token)
    {
        var setup = await PostAsync(client, token, "/api/account/2fa/setup", new { password = Password });
        var raw = await setup.Content.ReadAsStringAsync(Ct);
        if (!setup.IsSuccessStatusCode) { throw new Exception($"setup failed {setup.StatusCode}: {raw}"); }
        using var doc = System.Text.Json.JsonDocument.Parse(raw);
        var uri = doc.RootElement.GetProperty("authenticatorUri").GetString()!;
        var secret = TestTotp.SecretFromOtpauthUri(uri);
        var enable = await PostAsync(
            client,
            token,
            "/api/account/2fa/enable",
            new { password = Password, code = TestTotp.Compute(secret) }
        );
        enable.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<CreationOptionsBody> GetRegisterOptionsAsync(
        HttpClient client,
        string token,
        string? label = null
    )
    {
        var response = await PostAsync(client, token, "/api/auth/passkeys/register/options", new { label });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<CreationOptionsBody>(Ct))!;
    }

    private static object AssertionBody(string type, string challenge) =>
        new
        {
            assertionResponse = new
            {
                id = "YXNzZXJ0",
                rawId = Base64UrlEncode([9, 9, 9, 9]),
                type = "public-key",
                response = new
                {
                    authenticatorData = Base64UrlEncode(RandomNumberGenerator.GetBytes(37)),
                    clientDataJSON = ClientDataJson(type, challenge),
                    signature = Base64UrlEncode(RandomNumberGenerator.GetBytes(64)),
                    userHandle = Base64UrlEncode("00000000000000000000000000000000"u8.ToArray()),
                },
            },
        };

    private static string ClientDataJson(string type, string challenge) =>
        Base64UrlEncode(
            JsonSerializer.SerializeToUtf8Bytes(
                new
                {
                    type,
                    challenge,
                    origin = "http://localhost:5173",
                    crossOrigin = false,
                }
            )
        );

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '='));
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string accessToken, string path, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new("Bearer", accessToken);
        return client.SendAsync(request, Ct);
    }

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string accessToken, string path)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new("Bearer", accessToken);
        return await client.SendAsync(request, Ct);
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return doc.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    private sealed record TwoFactorSetupBody(string sharedKey, string authenticatorUri);

    private sealed record LoginOutcomeBody(
        string? AccessToken,
        DateTimeOffset? ExpiresAt,
        object? User,
        bool TwoFactorRequired,
        string? Ticket
    );

    private sealed record RpBody(string Id, string Name);

    private sealed record UserBody(string Id, string Name, string DisplayName);

    private sealed record CredParamBody(string Type, long Alg);

    private sealed record SelectionBody(
        string? AuthenticatorAttachment,
        string ResidentKey,
        bool RequireResidentKey,
        string UserVerification
    );

    private sealed record DescriptorBody(string Type, string Id, IReadOnlyList<string>? Transports);

    private sealed record CreationOptionsBody(
        RpBody Rp,
        UserBody User,
        string Challenge,
        IReadOnlyList<CredParamBody> PubKeyCredParams,
        ulong Timeout,
        string Attestation,
        SelectionBody AuthenticatorSelection,
        IReadOnlyList<DescriptorBody> ExcludeCredentials
    );

    private sealed record AssertionOptionsBody(
        string Challenge,
        ulong Timeout,
        string RpId,
        IReadOnlyList<DescriptorBody> AllowCredentials,
        string UserVerification
    );

    private sealed record PasskeyBody(Guid Id, string Label, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt);
}
