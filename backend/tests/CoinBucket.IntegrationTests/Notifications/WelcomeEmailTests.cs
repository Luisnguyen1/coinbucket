using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Notifications;

/// <summary>
/// Welcome-email pipeline (NTF-001): registering a user enqueues a templated email in the outbox via the
/// UserRegisteredIntegrationEvent, and the leader-gated worker delivers it through SMTP (Mailpit).
/// Requires the Notifications module to be wired into the API host.
/// </summary>
[Collection(ApiCollection.Name)]
public class WelcomeEmailTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Registering_a_user_enqueues_and_delivers_the_welcome_email()
    {
        var client = factory.CreateHttpsClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = "Sup3rSecret!",
                displayName = "Welcome Tester",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        // The integration event is dispatched in-process, so the outbox row exists right after registration.
        var row = await FindOutboxRowAsync(email);
        row.ShouldNotBeNull();
        row.Template.ShouldBe(EmailTemplate.Welcome);
        row.Locale.ShouldBe("vi"); // Vietnamese-first: new users default to "vi" until they change preferences.
        row.Status.ShouldBe(EmailOutboxStatus.Pending);

        // The leader-gated worker picks the row up within a few polls and delivers via Mailpit.
        var deadline = TestTime.Now.AddSeconds(45);
        while (row!.Status is EmailOutboxStatus.Pending or EmailOutboxStatus.Sending && TestTime.Now < deadline)
        {
            await Task.Delay(1000, Ct);
            row = await FindOutboxRowAsync(email);
        }

        row!.Status.ShouldBe(EmailOutboxStatus.Sent);
        row.SentAt.ShouldNotBeNull();
        row.Subject.ShouldNotBeNull().ShouldStartWith("[CoinBucket] Chào mừng");
        row.Attempts.ShouldBe(0);
    }

    private async Task<EmailOutbox?> FindOutboxRowAsync(string toEmail)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        return await db
            .EmailOutbox.AsNoTracking()
            .Where(o => o.ToEmail == toEmail)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(Ct);
    }

    // TestTime instead of DateTime.Now, mirroring the production rule (TimeProvider everywhere).
    private static class TestTime
    {
        public static DateTimeOffset Now => DateTimeOffset.UtcNow;
    }
}
