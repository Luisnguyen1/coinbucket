using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Logging;
using Microsoft.Extensions.Logging;

namespace CoinBucket.BuildingBlocks.Infrastructure.Email;

internal sealed partial class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        LogSuppressed(logger, message.Category, PiiMasker.MaskEmail(message.To));
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Email suppressed ({Category}) for {Recipient}")]
    private static partial void LogSuppressed(ILogger logger, string category, string recipient);
}
