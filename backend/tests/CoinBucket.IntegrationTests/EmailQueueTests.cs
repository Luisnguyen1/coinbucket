using System.Diagnostics;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Email;
using CoinBucket.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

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
}
