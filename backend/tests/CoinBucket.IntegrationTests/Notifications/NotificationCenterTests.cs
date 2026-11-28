using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Notifications.Domain.Notifications;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using CoinBucket.Modules.Notifications.Infrastructure.Database;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Notifications;

/// <summary>
/// In-app notification center (NTF-002): paged listing with unread-first ordering, mark read / read-all and
/// the unread count, plus authorization. Requires the Notifications module to be wired into the API host.
/// </summary>
[Collection(ApiCollection.Name)]
public class NotificationCenterTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Notification_endpoints_require_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/notifications", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/notifications/unread-count", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsync("/api/notifications/read-all", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (await client.PostAsync($"/api/notifications/{Guid.NewGuid():N}/read", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    [Fact]
    public async Task List_returns_notifications_unread_first_then_newest()
    {
        var (client, userId) = await RegisterAsync();

        var older = new Notification(
            userId,
            "price.alert",
            NotificationCategory.Trading,
            "BTC up",
            "BTC rose 5%",
            null,
            DateTimeOffset.UtcNow.AddHours(-2)
        );
        var newestUnread = new Notification(
            userId,
            "kyc.status",
            NotificationCategory.Security,
            "Verified",
            "Your KYC passed",
            null,
            DateTimeOffset.UtcNow.AddMinutes(-5)
        );
        var readOne = new Notification(
            userId,
            "welcome",
            NotificationCategory.Account,
            "Welcome",
            "Hello!",
            null,
            DateTimeOffset.UtcNow.AddMinutes(-1)
        );
        readOne.MarkRead(DateTimeOffset.UtcNow);
        await SeedAsync(older, newestUnread, readOne);

        var page = await client.GetFromJsonAsync<NotificationPage>("/api/notifications?page=1&pageSize=10", Ct);

        page!.TotalCount.ShouldBe(3);
        page.Items.Count.ShouldBe(3);
        // Unread first (newest unread on top), read items last regardless of age.
        page.Items[0].Id.ShouldBe(newestUnread.Id);
        page.Items[1].Id.ShouldBe(older.Id);
        page.Items[2].Id.ShouldBe(readOne.Id);
        page.Items[0].Category.ShouldBe("Security");
    }

    [Fact]
    public async Task Read_single_and_read_all_clear_the_unread_count()
    {
        var (client, userId) = await RegisterAsync();

        var first = new Notification(
            userId,
            "trade.fill",
            NotificationCategory.Trading,
            "Order filled",
            "BTC/USDT buy filled",
            """{"orderId":42}""",
            DateTimeOffset.UtcNow
        );
        var second = new Notification(
            userId,
            "price.alert",
            NotificationCategory.Trading,
            "ETH alert",
            "ETH crossed 4000",
            null,
            DateTimeOffset.UtcNow.AddSeconds(-1)
        );
        await SeedAsync(first, second);

        var unread = await client.GetFromJsonAsync<UnreadCount>("/api/notifications/unread-count", Ct);
        unread!.Count.ShouldBe(2);

        // Marking an unknown id 404s; marking someone else's notification is the same 404.
        (await client.PostAsync($"/api/notifications/{Guid.NewGuid():N}/read", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.NotFound
        );

        (await client.PostAsync($"/api/notifications/{first.Id}/read", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.NoContent
        );
        // Idempotent: marking it again still succeeds.
        (await client.PostAsync($"/api/notifications/{first.Id}/read", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.NoContent
        );

        unread = await client.GetFromJsonAsync<UnreadCount>("/api/notifications/unread-count", Ct);
        unread!.Count.ShouldBe(1);

        var unreadOnly = await client.GetFromJsonAsync<NotificationPage>("/api/notifications?unreadOnly=true", Ct);
        unreadOnly!.Items.ShouldHaveSingleItem();

        (await client.PostAsync("/api/notifications/read-all", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        unread = await client.GetFromJsonAsync<UnreadCount>("/api/notifications/unread-count", Ct);
        unread!.Count.ShouldBe(0);
    }

    [Fact]
    public async Task Bad_paging_parameters_return_validation_errors()
    {
        var (client, _) = await RegisterAsync();

        var response = await client.GetAsync("/api/notifications?page=0", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private async Task<(HttpClient Client, Guid UserId)> RegisterAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Ntf Tester",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth.User.Id);
    }

    private async Task SeedAsync(params Notification[] notifications)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        foreach (var notification in notifications)
        {
            db.Notifications.Add(notification);
        }

        await db.SaveChangesAsync(Ct);
    }

    private sealed record AuthResponse(string AccessToken, AuthUser User);

    private sealed record AuthUser(Guid Id, string Email);

    private sealed record NotificationPage(
        IReadOnlyList<NotificationItem> Items,
        int Page,
        int PageSize,
        int TotalCount
    );

    private sealed record NotificationItem(
        Guid Id,
        string Type,
        string Category,
        string Title,
        string Body,
        string? Data,
        DateTimeOffset? ReadAt,
        DateTimeOffset CreatedAt
    );

    private sealed record UnreadCount(int Count);
}
