using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Application.Emails;
using CoinBucket.Modules.Notifications.Application.Notifications;
using CoinBucket.Modules.Notifications.Application.Preferences;
using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using FluentValidation;

namespace CoinBucket.Modules.Notifications.UnitTests.Application;

public class ValidatorsTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Enqueue_email_rejects_invalid_addresses_and_locales()
    {
        var validator = new EnqueueEmailValidator();

        var invalid = validator.Validate(
            new EnqueueEmailCommand(
                UserId,
                "not-an-email",
                NotificationCategory.Account,
                EmailTemplate.Welcome,
                Locale: "fr"
            )
        );

        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.ShouldContain(e => e.PropertyName == "ToEmail");
        invalid.Errors.ShouldContain(e => e.PropertyName == "Locale");
    }

    [Fact]
    public void Enqueue_email_accepts_an_empty_locale_and_a_valid_address()
    {
        var validator = new EnqueueEmailValidator();

        var valid = validator.Validate(
            new EnqueueEmailCommand(UserId, "user@example.com", NotificationCategory.Account, EmailTemplate.Welcome)
        );

        valid.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Notify_user_rejects_uppercase_or_spaced_types()
    {
        var validator = new NotifyUserValidator();

        validator
            .Validate(new NotifyUserCommand(UserId, "Welcome", NotificationCategory.Security, "t", "b"))
            .IsValid.ShouldBeFalse();
        validator
            .Validate(new NotifyUserCommand(UserId, "trade fill", NotificationCategory.Security, "t", "b"))
            .IsValid.ShouldBeFalse();
        validator
            .Validate(new NotifyUserCommand(UserId, "trade.fill", NotificationCategory.Security, "t", "b"))
            .IsValid.ShouldBeTrue();
        validator
            .Validate(new NotifyUserCommand(UserId, "kyc.status-changed", NotificationCategory.Security, "t", "b"))
            .IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Notify_user_rejects_missing_title_body_and_non_json_data()
    {
        var validator = new NotifyUserValidator();

        var invalid = validator.Validate(
            new NotifyUserCommand(UserId, "welcome", NotificationCategory.Account, "", "body", "not-json")
        );

        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.ShouldContain(e => e.PropertyName == "Title");
        invalid.Errors.ShouldContain(e => e.PropertyName == "Data");

        var valid = validator.Validate(
            new NotifyUserCommand(
                UserId,
                "welcome",
                NotificationCategory.Account,
                "title",
                "body",
                """{"slug":"bitcoin"}"""
            )
        );
        valid.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Get_notifications_rejects_out_of_range_paging()
    {
        var validator = new GetNotificationsValidator();

        validator.Validate(new GetNotificationsQuery(UserId, Page: 0)).IsValid.ShouldBeFalse();
        validator.Validate(new GetNotificationsQuery(UserId, PageSize: 101)).IsValid.ShouldBeFalse();
        validator.Validate(new GetNotificationsQuery(UserId, Page: 2, PageSize: 50)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Update_preferences_requires_every_category_exactly_once()
    {
        var validator = new UpdateNotificationPreferencesValidator();

        var missingOne = new UpdateNotificationPreferencesCommand(
            UserId,
            [
                new NotificationPreferenceItem(NotificationCategory.Security, true, true),
                new NotificationPreferenceItem(NotificationCategory.Account, true, true),
                new NotificationPreferenceItem(NotificationCategory.Trading, true, true),
            ]
        );
        validator.Validate(missingOne).IsValid.ShouldBeFalse();

        var duplicated = new UpdateNotificationPreferencesCommand(
            UserId,
            [
                new NotificationPreferenceItem(NotificationCategory.Security, true, true),
                new NotificationPreferenceItem(NotificationCategory.Security, true, true),
                new NotificationPreferenceItem(NotificationCategory.Account, true, true),
                new NotificationPreferenceItem(NotificationCategory.Trading, true, true),
                new NotificationPreferenceItem(NotificationCategory.Marketing, true, true),
            ]
        );
        validator.Validate(duplicated).IsValid.ShouldBeFalse();

        var complete = new UpdateNotificationPreferencesCommand(
            UserId,
            NotificationCategoryRules.All.Select(c => new NotificationPreferenceItem(c, true, true)).ToList()
        );
        validator.Validate(complete).IsValid.ShouldBeTrue();
    }
}
