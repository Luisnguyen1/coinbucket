using System.Text.Json;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Notifications.Application.Emails;

/// <summary>
/// Sends due outbox emails (NTF-001): claims due rows with a visibility timeout, renders the localized
/// template at SEND time from the stored locale, re-checks the Email-channel preference (Security bypasses),
/// delivers over SMTP and applies the retry policy — exponential backoff, then Failed with the last error for
/// visibility. Called by the leader-gated worker in Infrastructure.
/// </summary>
public sealed partial class EmailOutboxProcessor(
    INotificationsDbContext db,
    INotificationEmailSender emailSender,
    TimeProvider timeProvider,
    NotificationLinks links,
    ILogger<EmailOutboxProcessor> logger
)
{
    private static readonly JsonSerializerOptions ParamsJson = new(JsonSerializerDefaults.Web);

    /// <returns>How many emails were delivered in this batch.</returns>
    public async Task<int> ProcessDueBatchAsync(
        int batchSize,
        int maxAttempts,
        TimeSpan baseBackoff,
        TimeSpan visibilityTimeout,
        CancellationToken cancellationToken
    )
    {
        var now = timeProvider.GetUtcNow();

        var dueIds = await db
            .EmailOutbox.AsNoTracking()
            .Where(o => o.Status == EmailOutboxStatus.Pending || o.Status == EmailOutboxStatus.Sending)
            .Where(o => o.NextAttemptAt <= now)
            .OrderBy(o => o.NextAttemptAt)
            .Select(o => o.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (dueIds.Count == 0)
        {
            return 0;
        }

        // Claim the batch. The visibility timeout lets a row stuck in Sending (worker crash) become due again
        // instead of blocking forever; the Redis leader lock keeps a single worker claiming at a time.
        var visibleAt = now + visibilityTimeout;
        await db
            .EmailOutbox.Where(o => dueIds.Contains(o.Id))
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(o => o.Status, EmailOutboxStatus.Sending)
                        .SetProperty(o => o.NextAttemptAt, visibleAt),
                cancellationToken
            );

        var claimed = await db
            .EmailOutbox.Where(o => dueIds.Contains(o.Id))
            .OrderBy(o => o.NextAttemptAt)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var row in claimed)
        {
            if (await TryDeliverAsync(row, maxAttempts, baseBackoff, cancellationToken))
            {
                sent++;
            }

            // Persist progress per row so a mid-batch crash only replays unprocessed rows.
            await db.SaveChangesAsync(cancellationToken);
        }

        return sent;
    }

    private async Task<bool> TryDeliverAsync(
        EmailOutbox row,
        int maxAttempts,
        TimeSpan baseBackoff,
        CancellationToken cancellationToken
    )
    {
        var now = timeProvider.GetUtcNow();

        try
        {
            // Template resolution happens here, at send time, from the locale stored at enqueue (NTF-001).
            if (row.Subject is null)
            {
                var content = RenderContent(row);
                row.ApplyRenderedContent(content.Subject, content.TextBody, content.HtmlBody);
            }

            // NTF-003: the sender re-checks preferences before delivering; Security bypasses the email opt-out.
            if (
                row.UserId is { } userId
                && !await PreferenceChecks.IsChannelEnabledAsync(
                    db,
                    userId,
                    row.Category,
                    NotificationChannel.Email,
                    cancellationToken
                )
            )
            {
                row.MarkSuppressed($"Suppressed: user disabled '{row.Category}' emails.", now);
                LogSuppressed(row.Id, row.Category.ToString());
                return false;
            }

            var email = new EmailContent(row.Subject!, row.BodyText!, row.BodyHtml!);
            await emailSender.SendAsync(row.ToEmail, email, cancellationToken);
            row.MarkSent(now);
            LogDelivered(row.Id, row.Attempts);

            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            row.MarkAttemptFailed(exception.Message, now, maxAttempts, baseBackoff);
            // No recipient address or body in the log: id + attempt count + error only.
            LogAttemptFailed(row.Id, row.Attempts, row.Status == EmailOutboxStatus.Failed, exception);
            return false;
        }
    }

    private EmailContent RenderContent(EmailOutbox row)
    {
        var p = row.TemplateParams is null
            ? null
            : JsonSerializer.Deserialize<EmailTemplateParams>(row.TemplateParams, ParamsJson);
        var displayName = p?.DisplayName;
        var title = p?.Title ?? string.Empty;
        var body = p?.Body ?? string.Empty;
        var antiPhishingCode = p?.AntiPhishingCode;

        return row.Template switch
        {
            EmailTemplate.Welcome => NotificationEmailTemplates.Welcome(
                row.Locale,
                displayName,
                antiPhishingCode,
                links.AppUrl
            ),
            EmailTemplate.SecurityAlert => NotificationEmailTemplates.SecurityAlert(
                row.Locale,
                displayName,
                title,
                body,
                antiPhishingCode
            ),
            EmailTemplate.KycStatusChanged => NotificationEmailTemplates.KycStatusChanged(
                row.Locale,
                displayName,
                title,
                body,
                antiPhishingCode
            ),
            EmailTemplate.PriceAlert => NotificationEmailTemplates.PriceAlert(
                row.Locale,
                displayName,
                title,
                body,
                antiPhishingCode
            ),
            EmailTemplate.KycExpiring => NotificationEmailTemplates.KycExpiring(
                row.Locale,
                displayName,
                title,
                body,
                antiPhishingCode
            ),
            EmailTemplate.KycExpired => NotificationEmailTemplates.KycExpired(
                row.Locale,
                displayName,
                title,
                body,
                antiPhishingCode
            ),
            _ => throw new InvalidOperationException($"Unknown email template '{row.Template}'."),
        };
    }

    [LoggerMessage(
        EventId = 2401,
        Level = LogLevel.Information,
        Message = "Email outbox row {OutboxId} delivered (attempts made so far: {Attempts})"
    )]
    private partial void LogDelivered(Guid outboxId, int attempts);

    [LoggerMessage(
        EventId = 2402,
        Level = LogLevel.Warning,
        Message = "Email outbox row {OutboxId} attempt {Attempts} failed; terminal: {Terminal}"
    )]
    private partial void LogAttemptFailed(Guid outboxId, int attempts, bool terminal, Exception exception);

    [LoggerMessage(
        EventId = 2403,
        Level = LogLevel.Information,
        Message = "Email outbox row {OutboxId} suppressed: user opted out of '{Category}' emails"
    )]
    private partial void LogSuppressed(Guid outboxId, string category);
}
