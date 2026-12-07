using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using CoinBucket.Modules.Kyc.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Infrastructure.Database;

public sealed class KycDbContext(DbContextOptions<KycDbContext> options) : DbContext(options), IKycDbContext
{
    public const string Schema = "kyc";

    public DbSet<KycApplicant> Applicants => Set<KycApplicant>();

    public DbSet<KycVerification> Verifications => Set<KycVerification>();

    public DbSet<KycReview> KycReviews => Set<KycReview>();

    public DbSet<ReviewNote> ReviewNotes => Set<ReviewNote>();

    public DbSet<TierLimit> TierLimits => Set<TierLimit>();

    public DbSet<LimitUsage> LimitUsages => Set<LimitUsage>();

    public DbSet<LimitConsumption> LimitConsumptions => Set<LimitConsumption>();

    public DbSet<KycWebhookEvent> KycWebhookEvents => Set<KycWebhookEvent>();

    public DbSet<KycExpiryReminder> ExpiryReminders => Set<KycExpiryReminder>();

    private static readonly DateTimeOffset SeedTimestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // USD-equivalent caps follow the platform money convention (ADR-0005).
        configurationBuilder.Properties<decimal>().HavePrecision(38, 18);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<KycApplicant>(applicant =>
        {
            applicant.ToTable("applicants");
            applicant.HasKey(a => a.Id);
            applicant.Property(a => a.CurrentTier).HasConversion<string>().HasMaxLength(16);
            applicant.Property(a => a.ProviderApplicantId).HasMaxLength(KycApplicant.ProviderApplicantIdMaxLength);
            applicant.HasIndex(a => a.UserId).IsUnique();
            applicant.HasIndex(a => a.ProviderApplicantId).IsUnique().HasFilter("provider_applicant_id IS NOT NULL");
            applicant.HasIndex(a => a.TierExpiresAt);
            applicant.Property<uint>("xmin").IsRowVersion();
        });

        modelBuilder.Entity<KycVerification>(verification =>
        {
            verification.ToTable("verifications");
            verification.HasKey(v => v.Id);
            verification.Property(v => v.TargetTier).HasConversion<string>().HasMaxLength(16);
            verification.Property(v => v.Status).HasConversion<string>().HasMaxLength(32);
            verification.Property(v => v.Provider).HasMaxLength(KycVerification.ProviderMaxLength);
            verification.Property(v => v.ProviderLevelName).HasMaxLength(KycVerification.ProviderLevelNameMaxLength);
            verification.Property(v => v.ReviewAnswer).HasMaxLength(KycVerification.ReviewAnswerMaxLength);
            verification.Property(v => v.RejectType).HasMaxLength(KycVerification.RejectTypeMaxLength);
            verification.Property(v => v.RejectLabels).HasColumnType("text[]");
            verification.Property(v => v.ProviderComment).HasMaxLength(KycVerification.CommentMaxLength);
            verification.HasIndex(v => new { v.Status, v.SubmittedAt });
            verification.HasIndex(v => v.UserId);
            verification.HasIndex(v => v.ApplicantId);
            verification
                .HasIndex(v => new { v.ApplicantId, v.TargetTier })
                .IsUnique()
                .HasFilter("status IN ('Initiated','Pending','InReview','ResubmissionRequested')");
            verification.Property<uint>("xmin").IsRowVersion();
        });

        modelBuilder.Entity<KycReview>(review =>
        {
            review.ToTable("kyc_reviews");
            review.HasKey(r => r.Id);
            review.Property(r => r.Status).HasConversion<string>().HasMaxLength(16);
            review.Property(r => r.ProviderNote).HasMaxLength(KycReview.NoteMaxLength);
            review.Property(r => r.DecisionNote).HasMaxLength(KycReview.NoteMaxLength);
            review.HasIndex(r => r.Status);
            review.HasIndex(r => r.UserId);
            review.HasIndex(r => r.VerificationId);
        });

        modelBuilder.Entity<ReviewNote>(note =>
        {
            note.ToTable("review_notes");
            note.HasKey(n => n.Id);
            note.Property(n => n.Note).HasMaxLength(ReviewNote.NoteMaxLength).IsRequired();
            note.HasIndex(n => new { n.VerificationId, n.CreatedAt });
            note.HasIndex(n => n.AuthorId);
        });

        modelBuilder.Entity<TierLimit>(limit =>
        {
            limit.ToTable("tier_limits");
            limit.HasKey(l => new
            {
                l.Tier,
                l.Operation,
                l.Period,
            });
            limit.Property(l => l.Tier).HasConversion<string>().HasMaxLength(16);
            limit.Property(l => l.Operation).HasConversion<string>().HasMaxLength(16);
            limit.Property(l => l.Period).HasConversion<string>().HasMaxLength(16);
            limit.HasData(SeedTierLimits());
        });

        modelBuilder.Entity<LimitUsage>(usage =>
        {
            usage.ToTable("limit_usages");
            usage.HasKey(u => new
            {
                u.UserId,
                u.Operation,
                u.Period,
                u.PeriodStart,
            });
            usage.Property(u => u.Operation).HasConversion<string>().HasMaxLength(16);
            usage.Property(u => u.Period).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<LimitConsumption>(consumption =>
        {
            consumption.ToTable("limit_consumptions");
            consumption.HasKey(c => c.ReferenceId);
            consumption.Property(c => c.ReferenceId).HasMaxLength(LimitConsumption.ReferenceIdMaxLength);
            consumption.Property(c => c.Operation).HasConversion<string>().HasMaxLength(16);
            consumption.HasIndex(c => c.UserId);
        });

        modelBuilder.Entity<KycWebhookEvent>(webhook =>
        {
            webhook.ToTable("provider_webhook_events");
            webhook.HasKey(w => w.Id);
            webhook.Property(w => w.Id).HasMaxLength(64);
            webhook.Property(w => w.Provider).HasMaxLength(KycWebhookEvent.ProviderMaxLength).IsRequired();
            webhook.Property(w => w.EventType).HasMaxLength(KycWebhookEvent.EventTypeMaxLength).IsRequired();
            webhook.Property(w => w.ProviderApplicantId).HasMaxLength(128);
            webhook.Property(w => w.Status).HasMaxLength(KycWebhookEvent.StatusMaxLength).IsRequired();
            webhook.Property(w => w.Error).HasMaxLength(KycWebhookEvent.ErrorMaxLength);
        });

        modelBuilder.Entity<KycExpiryReminder>(reminder =>
        {
            reminder.ToTable("expiry_reminders");
            reminder.HasKey(r => r.Id);
            reminder.HasIndex(r => new { r.VerificationId, r.DaysBefore }).IsUnique();
            reminder.HasIndex(r => r.SentAt);
        });
    }

    /// <summary>
    /// KYC-003 seed values (USD-equivalent, daily/monthly). Tier 0 is fully blocked; compliance confirms
    /// the numbers before go-live and changes them at runtime through PUT /api/admin/kyc/limits.
    /// </summary>
    private static TierLimit[] SeedTierLimits() =>
        [
            TierLimit.Create(Tier.Tier0, LimitOperation.Trade, LimitPeriod.Daily, 0m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier0, LimitOperation.Trade, LimitPeriod.Monthly, 0m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier0, LimitOperation.Deposit, LimitPeriod.Daily, 0m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier0, LimitOperation.Deposit, LimitPeriod.Monthly, 0m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier0, LimitOperation.Withdrawal, LimitPeriod.Daily, 0m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier0, LimitOperation.Withdrawal, LimitPeriod.Monthly, 0m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier1, LimitOperation.Trade, LimitPeriod.Daily, 50_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier1, LimitOperation.Trade, LimitPeriod.Monthly, 500_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier1, LimitOperation.Deposit, LimitPeriod.Daily, 10_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier1, LimitOperation.Deposit, LimitPeriod.Monthly, 100_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier1, LimitOperation.Withdrawal, LimitPeriod.Daily, 5_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier1, LimitOperation.Withdrawal, LimitPeriod.Monthly, 50_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier2, LimitOperation.Trade, LimitPeriod.Daily, 1_000_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier2, LimitOperation.Trade, LimitPeriod.Monthly, 10_000_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier2, LimitOperation.Deposit, LimitPeriod.Daily, 200_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier2, LimitOperation.Deposit, LimitPeriod.Monthly, 2_000_000m, SeedTimestamp, null),
            TierLimit.Create(Tier.Tier2, LimitOperation.Withdrawal, LimitPeriod.Daily, 100_000m, SeedTimestamp, null),
            TierLimit.Create(
                Tier.Tier2,
                LimitOperation.Withdrawal,
                LimitPeriod.Monthly,
                1_000_000m,
                SeedTimestamp,
                null
            ),
        ];
}
