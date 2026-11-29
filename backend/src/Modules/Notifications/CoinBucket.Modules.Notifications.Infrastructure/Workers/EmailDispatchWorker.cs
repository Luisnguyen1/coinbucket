using System.Text.Json;
using CoinBucket.BuildingBlocks.Infrastructure.Logging;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Application.Templates;
using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Infrastructure.Database;
using CoinBucket.Modules.Notifications.Infrastructure.Metrics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using DomainEmailMessage = CoinBucket.Modules.Notifications.Domain.Emails.EmailMessage;
using IEmailSender = CoinBucket.BuildingBlocks.Application.Abstractions.Email.IEmailSender;
using SendingEmailMessage = CoinBucket.BuildingBlocks.Application.Abstractions.Email.EmailMessage;

namespace CoinBucket.Modules.Notifications.Infrastructure.Workers;

internal sealed partial class EmailDispatchWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<NotificationsOptions> options,
    TimeProvider timeProvider,
    ILogger<EmailDispatchWorker> logger
) : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan BaseBackoff = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var email = options.Value.Email;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, email.PollIntervalSeconds)));

        do
        {
            try
            {
                await DispatchBatchAsync(email, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogDispatchFailed(exception);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DispatchBatchAsync(EmailDispatchOptions email, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var renderer = scope.ServiceProvider.GetRequiredService<IEmailTemplateRenderer>();
        var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();

        var claimed = await db
            .EmailMessages.FromSqlInterpolated(
                $"""
                UPDATE notifications.email_messages
                SET status = 'Sending', locked_until = now() + interval '2 minutes'
                WHERE id IN (
                    SELECT id FROM notifications.email_messages
                    WHERE (status = 'Pending' AND next_attempt_at <= now())
                       OR (status = 'Sending' AND locked_until < now())
                    ORDER BY next_attempt_at
                    LIMIT {email.BatchSize}
                    FOR UPDATE SKIP LOCKED
                )
                RETURNING *
                """
            )
            .ToListAsync(cancellationToken);

        foreach (var row in claimed)
        {
            await TryDeliverAsync(row, renderer, sender, email.MaxAttempts, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);

        var cutoff = timeProvider.GetUtcNow().AddDays(-email.RetentionDays);
        await db
            .EmailMessages.Where(message => message.Status == EmailMessageStatuses.Sent && message.SentAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task TryDeliverAsync(
        DomainEmailMessage row,
        IEmailTemplateRenderer renderer,
        IEmailSender sender,
        int maxAttempts,
        CancellationToken cancellationToken
    )
    {
        var now = timeProvider.GetUtcNow();
        try
        {
            var definition = TemplateCatalog.Get(row.TemplateKey, row.TemplateVersion);
            var model = row.ModelJson is null
                ? null
                : JsonSerializer.Deserialize(row.ModelJson, definition.ModelType, Json);
            if (model is null)
            {
                throw new InvalidOperationException($"Missing model for '{row.TemplateKey}' v{row.TemplateVersion}.");
            }

            var rendered = await renderer.RenderAsync(
                row.TemplateKey,
                row.TemplateVersion,
                row.Locale,
                model,
                cancellationToken
            );
            var envelope = new SendingEmailMessage(
                row.ToEmail,
                rendered.Subject,
                rendered.HtmlBody,
                rendered.TextBody,
                row.Category
            );
            await sender.SendAsync(envelope, cancellationToken);

            var sentAt = timeProvider.GetUtcNow();
            row.MarkSent(sentAt);
            NotificationsMetrics.RecordSent(sentAt - row.CreatedAt);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            row.MarkFailed(exception.Message, now, maxAttempts, BaseBackoff, Random.Shared);
            var recipient = PiiMasker.MaskEmail(row.ToEmail);
            if (row.Status == EmailMessageStatuses.Failed)
            {
                NotificationsMetrics.RecordFailed();
                LogPermanentlyFailed(row.Id, recipient, row.Attempts);
            }
            else
            {
                NotificationsMetrics.RecordRetry();
                LogRetryScheduled(row.Id, recipient, row.Attempts, row.NextAttemptAt);
            }
        }
    }

    [LoggerMessage(
        EventId = 2701,
        Level = LogLevel.Warning,
        Message = "Email {EmailId} to {Recipient} failed permanently after {Attempts} attempt(s)"
    )]
    private partial void LogPermanentlyFailed(Guid emailId, string recipient, int attempts);

    [LoggerMessage(
        EventId = 2702,
        Level = LogLevel.Warning,
        Message = "Email {EmailId} to {Recipient} retry {Attempts} scheduled at {NextAttemptAt}"
    )]
    private partial void LogRetryScheduled(Guid emailId, string recipient, int attempts, DateTimeOffset nextAttemptAt);

    [LoggerMessage(EventId = 2703, Level = LogLevel.Error, Message = "Email dispatch batch failed")]
    private partial void LogDispatchFailed(Exception exception);
}
