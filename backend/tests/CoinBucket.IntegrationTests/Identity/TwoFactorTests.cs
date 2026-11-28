using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public class TwoFactorTests(ApiFactory factory)
{
    private const string Password = "TwoFactor-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Full_totp_flow_setup_enable_challenge_and_complete()
    {
        var client = factory.CreateHttpsClient();
        var token = await RegisterAndLoginAsync(client, $"tfa-{Guid.NewGuid():N}@example.com");

        // Step 1: setup requires the password and returns the otpauth URI for the QR code.
        var setup = await PostAsync(client, token, "/api/auth/2fa/setup", new { password = Password });
        setup.StatusCode.ShouldBe(HttpStatusCode.OK);
        var setupBody = await setup.Content.ReadFromJsonAsync<TwoFactorSetupBody>(Ct);
        setupBody!.OtpauthUri.ShouldStartWith("otpauth://totp/");
        Convert.FromBase64String(setupBody.QrCodePngBase64).Length.ShouldBeGreaterThan(100);

        // Not yet enabled: plain login still returns a full session.
        (await LoginAsync(client, ExtractEmail(token))).AccessToken.ShouldNotBeNullOrWhiteSpace();

        // Step 2: enable with a code from the "authenticator app".
        var secret = TestTotp.SecretFromOtpauthUri(setupBody.OtpauthUri);
        var enable = await PostAsync(
            client,
            token,
            "/api/auth/2fa/enable",
            new { password = Password, code = TestTotp.Compute(secret) }
        );
        enable.StatusCode.ShouldBe(HttpStatusCode.OK);
        var enabled = await enable.Content.ReadFromJsonAsync<TwoFactorEnabledBody>(Ct);
        enabled!.RecoveryCodes.Count.ShouldBe(10);

        // Step 3: login now returns a challenge ticket instead of tokens.
        var challenge = await LoginAsync(client, ExtractEmail(token));
        challenge.AccessToken.ShouldBeNull();
        challenge.Ticket.ShouldNotBeNullOrWhiteSpace();

        var current = TestTotp.Compute(secret);
        var wrongCode = current == "000001" ? "000002" : "000001";
        var wrong = await client.PostAsJsonAsync(
            "/api/auth/login-2fa",
            new { ticket = challenge.Ticket, code = wrongCode },
            Ct
        );
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Step 4: a valid TOTP code completes the sign-in and sets the refresh cookie.
        var complete = await client.PostAsJsonAsync(
            "/api/auth/login-2fa",
            new { ticket = challenge.Ticket, code = TestTotp.Compute(secret) },
            Ct
        );
        complete.StatusCode.ShouldBe(HttpStatusCode.OK);
        var session = await complete.Content.ReadFromJsonAsync<SessionBody>(Ct);
        session!.AccessToken.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Recovery_code_can_complete_login_once_and_only_once()
    {
        var client = factory.CreateHttpsClient();
        var email = $"tfa-recovery-{Guid.NewGuid():N}@example.com";
        var token = await RegisterAndLoginAsync(client, email);
        (_, var codes) = await EnableTwoFactorAsync(client, token);

        var challenge = await LoginAsync(client, email);
        challenge.Ticket.ShouldNotBeNullOrWhiteSpace();

        var used = await client.PostAsJsonAsync(
            "/api/auth/login-2fa",
            new { ticket = challenge.Ticket, code = codes[0] },
            Ct
        );
        used.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Same recovery code is spent; the fresh ticket must fall through to 401.
        var second = await LoginAsync(client, email);
        var replay = await client.PostAsJsonAsync(
            "/api/auth/login-2fa",
            new { ticket = second.Ticket, code = codes[0] },
            Ct
        );
        replay.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Disable_requires_password_and_a_current_code()
    {
        var client = factory.CreateHttpsClient();
        var email = $"tfa-disable-{Guid.NewGuid():N}@example.com";
        var token = await RegisterAndLoginAsync(client, email);
        var (secret, _) = await EnableTwoFactorAsync(client, token);

        var wrongPassword = await PostAsync(
            client,
            token,
            "/api/auth/2fa/disable",
            new { password = "WrongPassword1!", code = TestTotp.Compute(secret) }
        );
        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var wrongCode = await PostAsync(
            client,
            token,
            "/api/auth/2fa/disable",
            new { password = Password, code = "000002" }
        );
        wrongCode.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var disable = await PostAsync(
            client,
            token,
            "/api/auth/2fa/disable",
            new { password = Password, code = TestTotp.Compute(secret) }
        );
        disable.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // 2FA is off: login issues a session directly.
        var login = await LoginAsync(client, email);
        login.AccessToken.ShouldNotBeNullOrWhiteSpace();
        login.Ticket.ShouldBeNull();
    }

    [Fact]
    public async Task Setup_fails_without_authentication_or_with_wrong_password()
    {
        var client = factory.CreateHttpsClient();
        var email = $"tfa-401-{Guid.NewGuid():N}@example.com";
        var token = await RegisterAndLoginAsync(client, email);

        (await client.PostAsJsonAsync("/api/auth/2fa/setup", new { password = Password }, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );

        var wrongPassword = await PostAsync(client, token, "/api/auth/2fa/setup", new { password = "nope" });
        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Enable_with_wrong_code_is_rejected()
    {
        var client = factory.CreateHttpsClient();
        var token = await RegisterAndLoginAsync(client, $"tfa-badcode-{Guid.NewGuid():N}@example.com");

        await PostAsync(client, token, "/api/auth/2fa/setup", new { password = Password });
        var enable = await PostAsync(
            client,
            token,
            "/api/auth/2fa/enable",
            new { password = Password, code = "000003" }
        );
        enable.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_2fa_with_a_garbage_ticket_is_unauthorized()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login-2fa",
            new { ticket = "garbage", code = "123456" },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<string> RegisterAndLoginAsync(HttpClient client, string email)
    {
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Two Factor",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var login = await LoginAsync(client, email);
        login.AccessToken.ShouldNotBeNullOrWhiteSpace();
        return login.AccessToken!;
    }

    private async Task<(string Secret, string[] Codes)> EnableTwoFactorAsync(HttpClient client, string token)
    {
        var setup = await PostAsync(client, token, "/api/auth/2fa/setup", new { password = Password });
        var body = (await setup.Content.ReadFromJsonAsync<TwoFactorSetupBody>(Ct))!;
        var secret = TestTotp.SecretFromOtpauthUri(body.OtpauthUri);
        var enable = await PostAsync(
            client,
            token,
            "/api/auth/2fa/enable",
            new { password = Password, code = TestTotp.Compute(secret) }
        );
        enable.StatusCode.ShouldBe(HttpStatusCode.OK);
        var enabled = (await enable.Content.ReadFromJsonAsync<TwoFactorEnabledBody>(Ct))!;
        return (secret, [.. enabled.RecoveryCodes]);
    }

    private static async Task<LoginOutcomeBody> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<LoginOutcomeBody>(Ct))!;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string accessToken, string path, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new("Bearer", accessToken);
        return client.SendAsync(request, Ct);
    }

    /// <summary>Decodes the user's email out of the access token (only for test bookkeeping).</summary>
    private static string ExtractEmail(string accessToken)
    {
        var payload = accessToken.Split('.')[1];
        payload = payload.Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        var bytes = Convert.FromBase64String(payload);
        using var doc = System.Text.Json.JsonDocument.Parse(bytes);
        return doc.RootElement.GetProperty("email").GetString()!;
    }

    private sealed record TwoFactorSetupBody(string OtpauthUri, string QrCodePngBase64);

    private sealed record TwoFactorEnabledBody(IReadOnlyList<string> RecoveryCodes);

    private sealed record LoginOutcomeBody(
        string? AccessToken,
        DateTimeOffset? ExpiresAt,
        LoginOutcomeUser? User,
        bool TwoFactorRequired,
        string? Ticket
    );

    private sealed record LoginOutcomeUser(Guid Id, string Email, string DisplayName, bool EmailConfirmed);

    private sealed record SessionBody(string AccessToken, DateTimeOffset ExpiresAt, LoginOutcomeUser User);
}
