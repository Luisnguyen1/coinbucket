using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.Retry;

namespace CoinBucket.BuildingBlocks.Infrastructure.Email;

internal sealed partial class EmailDispatcherWorker(
    ChannelEmailQueue queue,
    IEmailSender sender,
    ILogger<EmailDispatcherWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(25),
    ];

    private static readonly ResiliencePipeline RetryPipeline = new ResiliencePipelineBuilder()
        .AddRetry(
            new RetryStrategyOptions
            {
                MaxRetryAttempts = RetryDelays.Length,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(ex => ex is not OperationCanceledException),
                DelayGenerator = args => new ValueTask<TimeSpan?>(
                    RetryDelays[Math.Min(args.AttemptNumber, RetryDelays.Length - 1)]
                ),
            }
        )
        .Build();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await RetryPipeline.ExecuteAsync(async token => await sender.SendAsync(message, token), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogSendFailed(logger, ex, message.Category, PiiMasker.MaskEmail(message.To));
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to send {Category} email to {Recipient} after retries")]
    private static partial void LogSendFailed(ILogger logger, Exception exception, string category, string recipient);
}
