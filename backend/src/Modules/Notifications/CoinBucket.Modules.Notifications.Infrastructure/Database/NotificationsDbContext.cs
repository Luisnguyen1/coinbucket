using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Domain.Notifications;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using Microsoft.EntityFrameworkCore;
using OutboxEntity = CoinBucket.Modules.Notifications.Domain.Emails.EmailOutbox;

namespace CoinBucket.Modules.Notifications.Infrastructure.Database;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options)
    : DbContext(options),
        INotificationsDbContext
{
    public const string Schema = "notifications";

    public DbSet<EmailOutbox> EmailOutbox => Set<EmailOutbox>();

    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // Keep money-like precision conventions uniform across modules; see docs/adr/0005-money-and-ledger.md.
        configurationBuilder.Properties<decimal>().HavePrecision(38, 18);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<EmailMessage>(email =>
        {
            email.ToTable("email_messages");
            email.HasKey(e => e.Id);
            email.Property(e => e.ToEmail).HasMaxLength(EmailMessage.ToEmailMaxLength).IsRequired();
            email.Property(e => e.TemplateKey).HasMaxLength(EmailMessage.TemplateKeyMaxLength).IsRequired();
            email.Property(e => e.Locale).HasMaxLength(EmailMessage.LocaleMaxLength).IsRequired();
            email.Property(e => e.Category).HasMaxLength(EmailMessage.CategoryMaxLength).IsRequired();
            email.Property(e => e.ModelJson).HasColumnType("text");
            email.Property(e => e.DedupKey).HasMaxLength(EmailMessage.DedupKeyMaxLength).IsRequired();
            email.HasIndex(e => e.DedupKey).IsUnique();
            email.Property(e => e.Status).HasMaxLength(EmailMessage.StatusMaxLength).IsRequired();
            email.Property(e => e.LastError).HasMaxLength(EmailMessage.LastErrorMaxLength);
            email.HasIndex(e => new { e.Status, e.NextAttemptAt });
        });

        // Durable email outbox (NTF-001).
        modelBuilder.Entity<EmailOutbox>(email =>
        {
            email.ToTable("email_outbox");
            email.HasKey(e => e.Id);
            email.Property(e => e.ToEmail).HasMaxLength(OutboxEntity.ToEmailMaxLength).IsRequired();
            email.Property(e => e.Category).HasConversion<string>().HasMaxLength(16).IsRequired();
            email.Property(e => e.Template).HasConversion<string>().HasMaxLength(32).IsRequired();
            email.Property(e => e.TemplateParams).HasColumnType("jsonb");
            email.Property(e => e.Locale).HasMaxLength(8).IsRequired();
            email.Property(e => e.Subject).HasMaxLength(500);
            email.Property(e => e.BodyText);
            email.Property(e => e.BodyHtml);
            email.Property(e => e.Status).HasConversion<string>().HasMaxLength(8).IsRequired();
            email.Property(e => e.LastError).HasMaxLength(OutboxEntity.LastErrorMaxLength);
            // The worker's due-row query: pending/sending rows ordered by next attempt time.
            email.HasIndex(e => new { e.Status, e.NextAttemptAt });
            email.HasIndex(e => e.UserId);
        });

        // In-app notification center (NTF-002).
        modelBuilder.Entity<Notification>(notification =>
        {
            notification.ToTable("notifications");
            notification.HasKey(n => n.Id);
            notification.Property(n => n.Type).HasMaxLength(Notification.TypeMaxLength).IsRequired();
            notification.Property(n => n.Category).HasConversion<string>().HasMaxLength(16).IsRequired();
            notification.Property(n => n.Title).HasMaxLength(Notification.TitleMaxLength).IsRequired();
            notification.Property(n => n.Body).HasMaxLength(Notification.BodyMaxLength).IsRequired();
            notification.Property(n => n.Data).HasMaxLength(Notification.DataMaxLength).HasColumnType("jsonb");
            notification.HasIndex(n => new
            {
                n.UserId,
                n.ReadAt,
                n.CreatedAt,
            });
        });

        // Per-user per-category channel opt-ins (NTF-003). Security rows stay true at the DB level as well.
        modelBuilder.Entity<NotificationPreference>(preference =>
        {
            preference.ToTable("notification_preferences");
            preference.HasKey(p => new { p.UserId, p.Category });
            preference.Property(p => p.Category).HasConversion<string>().HasMaxLength(16).IsRequired();
            preference.Property(p => p.EmailEnabled).HasDefaultValue(true);
            preference.Property(p => p.InAppEnabled).HasDefaultValue(true);
        });
    }
}
