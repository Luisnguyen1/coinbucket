using System.Text.Json;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Notifications.Infrastructure.Emails;

internal sealed partial class EmailQueue(
    NotificationsDbContext db,
    TimeProvider timeProvider,
    ILogger<EmailQueue> logger
) : IEmailQueue
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task EnqueueAsync(EmailRequest request, CancellationToken cancellationToken = default)
    {
        var message = new EmailMessage(
            request.UserId,
            request.ToEmail,
            request.TemplateKey,
            request.TemplateVersion,
            request.Locale,
            request.Category,
            JsonSerializer.Serialize(request.Model, request.Model.GetType(), Json),
            request.DedupKey,
            timeProvider.GetUtcNow()
        );

        var inserted = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO notifications.email_messages (
                id, user_id, to_email, template_key, template_version, locale, category,
                model_json, dedup_key, status, attempts, next_attempt_at, created_at
            )
            VALUES (
                {message.Id}, {message.UserId}, {message.ToEmail}, {message.TemplateKey},
                {message.TemplateVersion}, {message.Locale}, {message.Category}, {message.ModelJson},
                {message.DedupKey}, {message.Status}, {message.Attempts}, {message.NextAttemptAt},
                {message.CreatedAt}
            )
            ON CONFLICT (dedup_key) DO NOTHING
            """,
            cancellationToken
        );

        if (inserted == 0)
        {
            LogDuplicate(request.DedupKey);
        }
    }

    [LoggerMessage(EventId = 2601, Level = LogLevel.Debug, Message = "Skipped duplicate email dedup key {DedupKey}")]
    private partial void LogDuplicate(string dedupKey);
}
