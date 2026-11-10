using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Identity.Contracts;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Security;

/// <summary>
/// Publishes a security event and writes a matching structured log line. Until the audit module
/// consumes the event, logs are the operational trail; never pass tokens or passwords in <c>data</c>.
/// </summary>
public sealed partial class SecurityEventPublisher(
    IEventBus eventBus,
    IClientContext clientContext,
    TimeProvider timeProvider,
    ILogger<SecurityEventPublisher> logger
)
{
    public async Task PublishAsync(
        Guid? userId,
        string action,
        string? email,
        IReadOnlyDictionary<string, string>? data,
        CancellationToken cancellationToken
    )
    {
        var occurredAt = timeProvider.GetUtcNow();
        var ipAddress = clientContext.IpAddress;
        var userAgent = clientContext.UserAgent;

        LogSecurityEvent(logger, action, userId, MaskEmail(email), ipAddress, userAgent);

        await eventBus.PublishAsync(
            new IdentitySecurityEventIntegrationEvent(
                Guid.CreateVersion7(),
                occurredAt,
                userId,
                action,
                ipAddress,
                userAgent,
                data
            ),
            cancellationToken
        );
    }

    private static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "-";
        }

        var at = email.IndexOf('@');
        if (at <= 0 || at == email.Length - 1)
        {
            return "***";
        }

        return $"{(email.Length > 1 ? email[0] : '*')}***{email[at..]}";
    }

    [LoggerMessage(
        EventId = 4000,
        Level = LogLevel.Information,
        Message = "Security event {Action} for user {UserId} ({Email}) from {IpAddress} ({UserAgent})"
    )]
    private static partial void LogSecurityEvent(
        ILogger logger,
        string action,
        Guid? userId,
        string email,
        string? ipAddress,
        string? userAgent
    );
}
