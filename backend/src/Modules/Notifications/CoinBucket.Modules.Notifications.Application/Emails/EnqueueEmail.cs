using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Notifications.Application.Emails;

/// <summary>Serialized template parameters stored on the outbox row (jsonb). Rendered at send time.</summary>
public sealed record EmailTemplateParams(
    string? DisplayName = null,
    string? Title = null,
    string? Body = null,
    string? ActionUrl = null,
    string? AntiPhishingCode = null
);

public sealed record EnqueueEmailCommand(
    Guid? UserId,
    string ToEmail,
    NotificationCategory Category,
    EmailTemplate Template,
    string Locale = "",
    string DisplayName = "",
    string? Title = null,
    string? Body = null,
    string? ActionUrl = null,
    string? AntiPhishingCode = null
) : ICommand;

internal sealed class EnqueueEmailValidator : AbstractValidator<EnqueueEmailCommand>
{
    public EnqueueEmailValidator()
    {
        RuleFor(c => c.ToEmail).NotEmpty().EmailAddress().MaximumLength(EmailOutbox.ToEmailMaxLength);
        RuleFor(c => c.Category).IsInEnum();
        RuleFor(c => c.Template).IsInEnum();
        RuleFor(c => c.Locale)
            .Must(l => string.IsNullOrWhiteSpace(l) || NotificationEmailTemplates.IsSupportedLocale(l))
            .WithMessage("Locale must be empty (auto), 'vi' or 'en'.");
        RuleFor(c => c.DisplayName).MaximumLength(128);
        RuleFor(c => c.Title).MaximumLength(200);
        RuleFor(c => c.Body).MaximumLength(2000);
        RuleFor(c => c.ActionUrl).MaximumLength(512);
        RuleFor(c => c.AntiPhishingCode).MaximumLength(64);
    }
}

internal sealed class EnqueueEmailHandler(
    INotificationsDbContext db,
    IIdentityApi identityApi,
    TimeProvider timeProvider
) : ICommandHandler<EnqueueEmailCommand>
{
    private static readonly JsonSerializerOptions ParamsJson = new(JsonSerializerDefaults.Web);

    public async Task<Result> Handle(EnqueueEmailCommand command, CancellationToken cancellationToken)
    {
        var locale = NotificationEmailTemplates.NormalizeLocale(command.Locale);
        if (string.IsNullOrWhiteSpace(command.Locale) && command.UserId is { } userId)
        {
            var preferences = await identityApi.GetUserPreferencesAsync(userId, cancellationToken);
            locale = NotificationEmailTemplates.NormalizeLocale(preferences?.Language);
        }

        // NTF-003: never enqueue email the user opted out of (Security bypasses the preference; the worker
        // re-checks at send time in case the user changed their mind while the row was queued).
        if (
            command.UserId is { } owner
            && !await PreferenceChecks.IsChannelEnabledAsync(
                db,
                owner,
                command.Category,
                NotificationChannel.Email,
                cancellationToken
            )
        )
        {
            return Result.Success();
        }

        var parameters = new EmailTemplateParams(
            command.DisplayName,
            command.Title,
            command.Body,
            command.ActionUrl,
            command.AntiPhishingCode
        );

        db.EmailOutbox.Add(
            new EmailOutbox(
                command.UserId,
                command.ToEmail.Trim(),
                command.Category,
                command.Template,
                JsonSerializer.Serialize(parameters, ParamsJson),
                locale,
                timeProvider.GetUtcNow()
            )
        );
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
