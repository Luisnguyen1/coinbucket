using System.Diagnostics;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Email;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Notifications.Application.Templates.Models;
using CoinBucket.Modules.Notifications.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NotificationEmailQueue = CoinBucket.Modules.Notifications.Application.Abstractions.IEmailQueue;
using NotificationEmailRequest = CoinBucket.Modules.Notifications.Application.Abstractions.EmailRequest;

namespace CoinBucket.IntegrationTests;

[Collection(ApiCollection.Name)]
public class EmailQueueTests(ApiFactory factory)
{
    [Fact]
    public async Task EnqueueAsync_is_delivered_by_background_dispatcher()
    {
        var queue = factory.Services.GetRequiredService<IEmailQueue>();
        var sender = factory.Services.GetRequiredService<InMemoryEmailSender>();
        var message = new EmailMessage("alice@example.com", "Welcome", "<p>Hello</p>", "Hello", "test");

        await queue.EnqueueAsync(message, TestContext.Current.CancellationToken);

        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(10) && !sender.Messages.Any(m => m.Category == "test"))
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        sender.Messages.ShouldContain(message);
    }

    [Fact]
    public async Task Notifications_queue_is_idempotent_and_dispatches_rendered_email()
    {
        await using var queueScope = factory.Services.CreateAsyncScope();
        var queue = queueScope.ServiceProvider.GetRequiredService<NotificationEmailQueue>();
        var sender = factory.Services.GetRequiredService<InMemoryEmailSender>();
        var toEmail = $"notify-{Guid.NewGuid():N}@example.com";
        var dedupKey = $"test:{Guid.NewGuid():N}:welcome";
        var request = new NotificationEmailRequest(
            null,
            toEmail,
            "welcome",
            1,
            "vi",
            "Account",
            new WelcomeEmailModel("Queue Tester", "CODE-123"),
            dedupKey
        );

        await queue.EnqueueAsync(request, TestContext.Current.CancellationToken);
        await queue.EnqueueAsync(request, TestContext.Current.CancellationToken);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var rows = await db
            .EmailMessages.AsNoTracking()
            .Where(message => message.DedupKey == dedupKey)
            .ToListAsync(TestContext.Current.CancellationToken);
        rows.Count.ShouldBe(1);

        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(20) && !sender.Messages.Any(message => message.To == toEmail))
        {
            await Task.Delay(200, TestContext.Current.CancellationToken);
        }

        var stored = await db
            .EmailMessages.AsNoTracking()
            .SingleAsync(message => message.DedupKey == dedupKey, TestContext.Current.CancellationToken);
        var delivered = sender.Messages.SingleOrDefault(message => message.To == toEmail);
        delivered.ShouldNotBeNull(stored.LastError);
        delivered.Subject.ShouldBe("[CoinBucket] Chào mừng bạn đến với CoinBucket");
        delivered.HtmlBody.ShouldContain("Queue Tester");
        delivered.HtmlBody.ShouldContain("CODE-123");
        delivered.TextBody.ShouldContain("CODE-123");
    }
}
