using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Domain.Notifications;
using CoinBucket.Modules.Notifications.Domain.Preferences;

namespace CoinBucket.Modules.Notifications.UnitTests.Domain;

public class EmailOutboxRetryTests
{
    private static readonly TimeSpan Base = TimeSpan.FromSeconds(30);
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static EmailOutbox NewOutbox() =>
        new(null, "user@example.com", NotificationCategory.Account, EmailTemplate.Welcome, null, "vi", Now);

    [Fact]
    public void New_outbox_row_is_pending_and_due_immediately()
    {
        var row = NewOutbox();

        row.Status.ShouldBe(EmailOutboxStatus.Pending);
        row.Attempts.ShouldBe(0);
        row.IsDue(Now).ShouldBeTrue();
        row.IsDue(Now.AddSeconds(-1)).ShouldBeFalse();
    }

    [Fact]
    public void Claim_for_sending_hides_the_row_for_the_visibility_timeout()
    {
        var row = NewOutbox();

        row.ClaimForSending(Now, TimeSpan.FromMinutes(2));

        row.Status.ShouldBe(EmailOutboxStatus.Sending);
        row.IsDue(Now.AddMinutes(1)).ShouldBeFalse();
        // The row becomes due again after the visibility window: crash recovery for stuck Sending rows.
        row.IsDue(Now.AddMinutes(2)).ShouldBeTrue();
    }

    [Fact]
    public void Failed_attempts_retry_with_exponential_backoff()
    {
        var row = NewOutbox();

        row.MarkAttemptFailed("boom", Now, maxAttempts: 5, baseBackoff: Base);
        row.Status.ShouldBe(EmailOutboxStatus.Pending);
        row.Attempts.ShouldBe(1);
        row.NextAttemptAt.ShouldBe(Now.AddSeconds(30));
        row.LastError.ShouldBe("boom");

        row.MarkAttemptFailed("boom", Now, maxAttempts: 5, baseBackoff: Base);
        row.NextAttemptAt.ShouldBe(Now.AddSeconds(60));

        row.MarkAttemptFailed("boom", Now, maxAttempts: 5, baseBackoff: Base);
        row.NextAttemptAt.ShouldBe(Now.AddSeconds(120));

        row.MarkAttemptFailed("boom", Now, maxAttempts: 5, baseBackoff: Base);
        row.NextAttemptAt.ShouldBe(Now.AddSeconds(240));
        row.Status.ShouldBe(EmailOutboxStatus.Pending);
    }

    [Fact]
    public void Reaching_max_attempts_marks_the_row_failed_for_visibility()
    {
        var row = NewOutbox();

        for (var i = 0; i < 5; i++)
        {
            row.MarkAttemptFailed("boom", Now, maxAttempts: 5, baseBackoff: Base);
        }

        row.Status.ShouldBe(EmailOutboxStatus.Failed);
        row.Attempts.ShouldBe(5);
        row.LastError.ShouldBe("boom");
        row.SentAt.ShouldBeNull();
    }

    [Fact]
    public void Mark_sent_stores_the_sent_time_and_clears_the_error()
    {
        var row = NewOutbox();
        row.MarkAttemptFailed("boom", Now, maxAttempts: 5, baseBackoff: Base);

        row.MarkSent(Now.AddSeconds(5));

        row.Status.ShouldBe(EmailOutboxStatus.Sent);
        row.SentAt.ShouldBe(Now.AddSeconds(5));
        row.LastError.ShouldBeNull();
    }

    [Fact]
    public void Suppressed_rows_fail_with_an_explicit_reason_and_never_retry()
    {
        var row = NewOutbox();

        row.MarkSuppressed("Suppressed: user disabled 'Account' emails.", Now);

        row.Status.ShouldBe(EmailOutboxStatus.Failed);
        row.LastError.ShouldStartWith("Suppressed");
        row.IsDue(Now.AddHours(1)).ShouldBeFalse();
    }

    [Fact]
    public void Long_errors_are_truncated_to_the_column_limit()
    {
        var row = NewOutbox();

        row.MarkAttemptFailed(new string('x', 1000), Now, maxAttempts: 5, baseBackoff: Base);

        row.LastError!.Length.ShouldBe(EmailOutbox.LastErrorMaxLength);
    }

    [Fact]
    public void Backoff_after_is_exponential_and_one_indexed()
    {
        EmailOutbox.BackoffAfter(1, Base).ShouldBe(TimeSpan.FromSeconds(30));
        EmailOutbox.BackoffAfter(2, Base).ShouldBe(TimeSpan.FromSeconds(60));
        EmailOutbox.BackoffAfter(3, Base).ShouldBe(TimeSpan.FromSeconds(120));
        EmailOutbox.BackoffAfter(0, Base).ShouldBe(TimeSpan.FromSeconds(30));
    }
}

public class NotificationTests
{
    [Fact]
    public void Mark_read_is_idempotent()
    {
        var notification = new Notification(
            Guid.NewGuid(),
            "welcome",
            NotificationCategory.Account,
            "Hello",
            "Welcome!",
            null,
            DateTimeOffset.UtcNow
        );

        notification.IsUnread.ShouldBeTrue();

        var first = notification.MarkRead(DateTimeOffset.UtcNow);
        var second = notification.MarkRead(DateTimeOffset.UtcNow.AddMinutes(1));

        first.ShouldBeTrue();
        second.ShouldBeFalse();
        notification.IsUnread.ShouldBeFalse();
    }
}

public class NotificationPreferenceTests
{
    [Fact]
    public void Security_category_is_locked_to_both_channels()
    {
        NotificationCategoryRules.IsLocked(NotificationCategory.Security).ShouldBeTrue();
        NotificationCategoryRules.IsLocked(NotificationCategory.Account).ShouldBeFalse();
        NotificationCategoryRules.IsLocked(NotificationCategory.Trading).ShouldBeFalse();
        NotificationCategoryRules.IsLocked(NotificationCategory.Marketing).ShouldBeFalse();

        NotificationCategoryRules.All.Count.ShouldBe(4);
    }

    [Fact]
    public void Disabling_a_security_channel_is_rejected_by_the_entity()
    {
        var preference = new NotificationPreference(
            Guid.NewGuid(),
            NotificationCategory.Security,
            emailEnabled: true,
            inAppEnabled: true,
            DateTimeOffset.UtcNow
        );

        Should
            .Throw<InvalidOperationException>(() => preference.SetChannels(false, true, DateTimeOffset.UtcNow))
            .Message.ShouldContain("cannot be disabled");

        Should.Throw<InvalidOperationException>(() => preference.SetChannels(true, false, DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Non_security_channels_can_be_toggled()
    {
        var preference = new NotificationPreference(
            Guid.NewGuid(),
            NotificationCategory.Marketing,
            emailEnabled: true,
            inAppEnabled: true,
            DateTimeOffset.UtcNow
        );

        preference.SetChannels(false, false, DateTimeOffset.UtcNow);

        preference.EmailEnabled.ShouldBeFalse();
        preference.InAppEnabled.ShouldBeFalse();
    }
}
