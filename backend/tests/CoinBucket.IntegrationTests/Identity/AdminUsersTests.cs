using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Identity;

/// <summary>
/// Admin user management endpoints (ADM-002): search, detail, freeze/unfreeze and force logout.
///
/// Admin auth in tests: the integration factory does NOT set "Admin:SeedAdmins:Emails", so
/// AdminRoleSeeder only ensures the roles exist — no user is granted them. Each test therefore seeds
/// the "users-admin" role assignment directly through UserManager from the factory's service scope
/// and then logs in normally. Role claims are not baked into JWTs: RolesClaimsTransformation enriches
/// them per request (60s HybridCache per user), so the role MUST be granted before the admin's first
/// authenticated request — an earlier request would cache the empty role list and hide it for a minute.
/// </summary>
[Collection(ApiCollection.Name)]
public class AdminUsersTests(ApiFactory factory)
{
    private const string UsersAdminRole = "users-admin";
    private const string Password = "AdminUsers-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Admin_users_endpoints_require_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/auth/admin/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync($"/api/auth/admin/users/{Guid.NewGuid()}", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (
            await client.PostAsJsonAsync($"/api/auth/admin/users/{Guid.NewGuid()}/freeze", new { reason = "x" }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Admin_users_endpoints_forbid_users_without_the_role()
    {
        var (client, _) = await CreateUserAsync($"plain-{Guid.NewGuid():N}@example.com", withAdminRole: false);

        (await client.GetAsync("/api/auth/admin/users", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (
            await client.PostAsJsonAsync($"/api/auth/admin/users/{Guid.NewGuid()}/freeze", new { reason = "x" }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Search_matches_email_case_insensitively()
    {
        var (admin, _) = await CreateUserAsync($"searcher-{Guid.NewGuid():N}@example.com", withAdminRole: true);
        var marker = Guid.NewGuid().ToString("N")[..8];
        var target = await RegisterTargetAsync($"alice-{marker}@example.com", displayName: "Alice Coinbucket");
        await RegisterTargetAsync($"other-{marker}@example.com", displayName: "Someone Else");

        var page = await admin.GetFromJsonAsync<AdminUsersPage>(
            $"/api/auth/admin/users?search=ALICE-{marker.ToUpperInvariant()}&page=1&pageSize=20",
            Ct
        );

        page.ShouldNotBeNull();
        page.TotalCount.ShouldBe(1);
        var row = page.Items.Single();
        row.Id.ShouldBe(target.Id);
        row.Email.ShouldBe(target.Email);
        row.DisplayName.ShouldBe("Alice Coinbucket");
        row.LockedOut.ShouldBeFalse();
        row.CreatedAt.ShouldNotBe(default);
    }

    [Fact]
    public async Task Search_matches_display_name_case_insensitively()
    {
        var (admin, _) = await CreateUserAsync($"searcher-{Guid.NewGuid():N}@example.com", withAdminRole: true);
        var marker = $"Zephyr{Guid.NewGuid():N}"[..16];
        var target = await RegisterTargetAsync($"display-{Guid.NewGuid():N}@example.com", displayName: marker);

        var page = await admin.GetFromJsonAsync<AdminUsersPage>(
            $"/api/auth/admin/users?search={marker.ToLowerInvariant()}&page=1&pageSize=20",
            Ct
        );

        page!.Items.ShouldContain(row => row.Id == target.Id);
    }

    [Fact]
    public async Task Detail_returns_profile_security_summary_and_roles()
    {
        var (admin, _) = await CreateUserAsync($"detail-admin-{Guid.NewGuid():N}@example.com", withAdminRole: true);
        var target = await RegisterTargetAsync($"detail-{Guid.NewGuid():N}@example.com");
        // A login gives the target one active session, a successful login attempt and a bearer token.
        var targetClient = await LoginClientAsync(target.Email);

        var detail = await admin.GetFromJsonAsync<AdminUserDetail>($"/api/auth/admin/users/{target.Id}", Ct);

        detail.ShouldNotBeNull();
        detail.Id.ShouldBe(target.Id);
        detail.Email.ShouldBe(target.Email);
        detail.EmailConfirmed.ShouldBeFalse();
        detail.TwoFactorEnabled.ShouldBeFalse();
        detail.LockedOut.ShouldBeFalse();
        detail.Language.ShouldBe("vi");
        detail.ActiveSessionCount.ShouldBeGreaterThanOrEqualTo(1);
        detail.LastLoginAt.ShouldNotBeNull();
        detail.Roles.ShouldBeEmpty();
    }

    [Fact]
    public async Task Freeze_blocks_login_revokes_sessions_notifies_and_reports_locked_out()
    {
        var (admin, adminId) = await CreateUserAsync($"freezer-{Guid.NewGuid():N}@example.com", withAdminRole: true);
        var target = await RegisterTargetAsync($"freeze-{Guid.NewGuid():N}@example.com");
        var targetClient = await LoginClientAsync(target.Email);

        var freeze = await admin.PostAsJsonAsync(
            $"/api/auth/admin/users/{target.Id}/freeze",
            new { reason = "Suspected account takeover" },
            Ct
        );

        freeze.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await freeze.Content.ReadFromJsonAsync<AdminUserSummary>(Ct))!.LockedOut.ShouldBeTrue();

        // Every device is signed out: the refresh cookie no longer works.
        (await targetClient.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        // Signing back in is blocked by the far-future lockout (403 LockedOut).
        var relogin = await factory
            .CreateHttpsClient()
            .PostAsJsonAsync("/api/auth/login", new { email = target.Email, password = Password }, Ct);
        relogin.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // The access token itself is still valid (15 min), so the target can read the Security
        // notification that tells them (in Vietnamese, the default language) about the freeze.
        var notifications = await targetClient.GetFromJsonAsync<NotificationPage>(
            "/api/notifications?page=1&pageSize=10",
            Ct
        );
        notifications!.Items.ShouldContain(n => n.Title == "Tài khoản bị đóng băng" && n.Category == "Security");

        // Detail confirms the frozen state; the admin's own id differs from the target.
        var detail = await admin.GetFromJsonAsync<AdminUserDetail>($"/api/auth/admin/users/{target.Id}", Ct);
        detail!.LockedOut.ShouldBeTrue();
        detail.LockoutEnd.ShouldNotBeNull();
        detail.Id.ShouldNotBe(adminId);
    }

    [Fact]
    public async Task Freeze_of_the_admin_themselves_is_rejected()
    {
        var (admin, adminId) = await CreateUserAsync($"self-{Guid.NewGuid():N}@example.com", withAdminRole: true);

        var freeze = await admin.PostAsJsonAsync(
            $"/api/auth/admin/users/{adminId}/freeze",
            new { reason = "self lockout attempt" },
            Ct
        );

        freeze.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Freeze_with_a_too_short_reason_is_a_validation_error()
    {
        var (admin, _) = await CreateUserAsync($"reason-{Guid.NewGuid():N}@example.com", withAdminRole: true);
        var target = await RegisterTargetAsync($"short-{Guid.NewGuid():N}@example.com");

        var freeze = await admin.PostAsJsonAsync($"/api/auth/admin/users/{target.Id}/freeze", new { reason = "x" }, Ct);

        freeze.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Freeze_of_an_unknown_user_is_not_found()
    {
        var (admin, _) = await CreateUserAsync($"missing-{Guid.NewGuid():N}@example.com", withAdminRole: true);

        var freeze = await admin.PostAsJsonAsync(
            $"/api/auth/admin/users/{Guid.NewGuid()}/freeze",
            new { reason = "missing user" },
            Ct
        );

        freeze.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unfreeze_clears_the_lockout_so_the_user_can_sign_in_again()
    {
        var (admin, _) = await CreateUserAsync($"unfreezer-{Guid.NewGuid():N}@example.com", withAdminRole: true);
        var target = await RegisterTargetAsync($"unfreeze-{Guid.NewGuid():N}@example.com");
        (
            await admin.PostAsJsonAsync(
                $"/api/auth/admin/users/{target.Id}/freeze",
                new { reason = "temporary hold" },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.OK);

        var unfreeze = await admin.PostAsJsonAsync(
            $"/api/auth/admin/users/{target.Id}/unfreeze",
            new { reason = "Hold released after review" },
            Ct
        );

        unfreeze.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await unfreeze.Content.ReadFromJsonAsync<AdminUserSummary>(Ct))!.LockedOut.ShouldBeFalse();

        var login = await factory
            .CreateHttpsClient()
            .PostAsJsonAsync("/api/auth/login", new { email = target.Email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Force_logout_revokes_all_sessions_without_locking_the_account()
    {
        var (admin, _) = await CreateUserAsync($"forcer-{Guid.NewGuid():N}@example.com", withAdminRole: true);
        var target = await RegisterTargetAsync($"logout-{Guid.NewGuid():N}@example.com");
        var targetClient = await LoginClientAsync(target.Email);

        var forceLogout = await admin.PostAsJsonAsync(
            $"/api/auth/admin/users/{target.Id}/force-logout",
            new { reason = "Compromised device" },
            Ct
        );

        forceLogout.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await forceLogout.Content.ReadFromJsonAsync<AdminUserSummary>(Ct))!.LockedOut.ShouldBeFalse();

        (await targetClient.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var login = await factory
            .CreateHttpsClient()
            .PostAsJsonAsync("/api/auth/login", new { email = target.Email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>
    /// Registers a user through the public API and logs them in. With <paramref name="withAdminRole"/> the
    /// "users-admin" role is granted through the factory's UserManager scope BEFORE the login whose token
    /// the requests will use (see the class comment for the claims-transformation caching rationale).
    /// Returns the authorized client and the user id.
    /// </summary>
    private async Task<(HttpClient Client, Guid UserId)> CreateUserAsync(string email, bool withAdminRole)
    {
        var client = factory.CreateHttpsClient();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Admin Users",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        Guid userId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = await users.FindByEmailAsync(email);
            user.ShouldNotBeNull();
            userId = user.Id;

            if (withAdminRole)
            {
                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                if (!await roles.RoleExistsAsync(UsersAdminRole))
                {
                    (await roles.CreateAsync(new IdentityRole<Guid>(UsersAdminRole))).Succeeded.ShouldBeTrue();
                }

                (await users.AddToRoleAsync(user, UsersAdminRole)).Succeeded.ShouldBeTrue();
            }
        }

        var token = await LoginAsync(client, email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, userId);
    }

    /// <summary>Registers a plain user (no login) and resolves their id through the UserManager scope.</summary>
    private async Task<RegisteredUser> RegisterTargetAsync(string email, string displayName = "Target User")
    {
        var register = await factory
            .CreateHttpsClient()
            .PostAsJsonAsync(
                "/api/auth/register",
                new
                {
                    email,
                    password = Password,
                    displayName,
                },
                Ct
            );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        await using var scope = factory.Services.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<UserManager<User>>().FindByEmailAsync(email);
        user.ShouldNotBeNull();
        return new RegisteredUser(user.Id, email);
    }

    private static async Task<string> LoginAsync(HttpClient client, string email)
    {
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await login.Content.ReadFromJsonAsync<LoginBody>(Ct))!.AccessToken;
    }

    /// <summary>A client holding the target's refresh cookie (from the login) plus its bearer token.</summary>
    private async Task<HttpClient> LoginClientAsync(string email)
    {
        var client = factory.CreateHttpsClient();
        var token = await LoginAsync(client, email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private sealed record RegisteredUser(Guid Id, string Email);

    private sealed record LoginBody(string AccessToken);

    private sealed record AdminUsersPage(IReadOnlyList<AdminUserSummary> Items, int Page, int PageSize, int TotalCount);

    private sealed record AdminUserSummary(
        Guid Id,
        string Email,
        string DisplayName,
        bool EmailConfirmed,
        bool TwoFactorEnabled,
        bool LockedOut,
        DateTimeOffset CreatedAt
    );

    private sealed record AdminUserDetail(
        Guid Id,
        string Email,
        string DisplayName,
        bool EmailConfirmed,
        bool TwoFactorEnabled,
        bool LockedOut,
        DateTimeOffset? LockoutEnd,
        string PreferredCurrency,
        string Language,
        string Theme,
        string TimeZone,
        DateTimeOffset CreatedAt,
        int ActiveSessionCount,
        DateTimeOffset? LastLoginAt,
        IReadOnlyList<string> Roles
    );

    private sealed record NotificationPage(IReadOnlyList<NotificationItem> Items, int TotalCount);

    private sealed record NotificationItem(string Type, string Category, string Title, string Body);
}
