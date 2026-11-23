using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Domain;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Notifications.Application.Preferences;

public sealed record NotificationPreferencesDto(IReadOnlyList<NotificationPreferenceItem> Items);

public sealed record GetNotificationPreferencesQuery(Guid UserId) : IQuery<NotificationPreferencesDto>;

internal sealed class GetNotificationPreferencesHandler(INotificationsDbContext db)
    : IQueryHandler<GetNotificationPreferencesQuery, NotificationPreferencesDto>
{
    public async Task<Result<NotificationPreferencesDto>> Handle(
        GetNotificationPreferencesQuery query,
        CancellationToken cancellationToken
    )
    {
        var stored = await db
            .NotificationPreferences.AsNoTracking()
            .Where(p => p.UserId == query.UserId)
            .ToDictionaryAsync(p => p.Category, cancellationToken);

        // Missing rows mean "enabled on both channels" (the database default is true as well).
        var items = NotificationCategoryRules
            .All.Select(category =>
            {
                var preference = stored.GetValueOrDefault(category);
                return new NotificationPreferenceItem(
                    category,
                    preference?.EmailEnabled ?? true,
                    preference?.InAppEnabled ?? true
                );
            })
            .ToList();

        return new NotificationPreferencesDto(items);
    }
}

public sealed record UpdateNotificationPreferencesCommand(Guid UserId, IReadOnlyList<NotificationPreferenceItem> Items)
    : ICommand<NotificationPreferencesDto>;

internal sealed class UpdateNotificationPreferencesValidator : AbstractValidator<UpdateNotificationPreferencesCommand>
{
    public UpdateNotificationPreferencesValidator()
    {
        RuleFor(c => c.Items).NotEmpty();
        RuleForEach(c => c.Items)
            .ChildRules(item =>
            {
                item.RuleFor(i => i.Category).IsInEnum();
            });
        RuleFor(c => c.Items)
            .Must(items =>
                items.Count == NotificationCategoryRules.All.Count
                && items.Select(i => i.Category).Distinct().Count() == NotificationCategoryRules.All.Count
            )
            .WithMessage(
                $"Preferences must cover exactly these categories: {string.Join(", ", NotificationCategoryRules.All)}."
            );
    }
}

internal sealed class UpdateNotificationPreferencesHandler(INotificationsDbContext db, TimeProvider timeProvider)
    : ICommandHandler<UpdateNotificationPreferencesCommand, NotificationPreferencesDto>
{
    public async Task<Result<NotificationPreferencesDto>> Handle(
        UpdateNotificationPreferencesCommand command,
        CancellationToken cancellationToken
    )
    {
        // NTF-003: Security stays forced on for both channels — reject instead of silently keeping it on.
        if (
            command.Items.Any(i =>
                NotificationCategoryRules.IsLocked(i.Category) && (!i.EmailEnabled || !i.InAppEnabled)
            )
        )
        {
            return NotificationsErrors.SecurityNotificationsRequired;
        }

        var now = timeProvider.GetUtcNow();
        var stored = await db
            .NotificationPreferences.Where(p => p.UserId == command.UserId)
            .ToDictionaryAsync(p => p.Category, cancellationToken);

        foreach (var item in command.Items)
        {
            if (stored.TryGetValue(item.Category, out var preference))
            {
                preference.SetChannels(item.EmailEnabled, item.InAppEnabled, now);
            }
            else
            {
                db.NotificationPreferences.Add(
                    new NotificationPreference(command.UserId, item.Category, item.EmailEnabled, item.InAppEnabled, now)
                );
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return new NotificationPreferencesDto(command.Items.OrderBy(i => i.Category).ToList());
    }
}
