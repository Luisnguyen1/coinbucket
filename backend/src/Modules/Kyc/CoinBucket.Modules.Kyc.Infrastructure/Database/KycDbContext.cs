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

    public DbSet<KycLimit> KycLimits => Set<KycLimit>();

    public DbSet<KycWebhookEvent> KycWebhookEvents => Set<KycWebhookEvent>();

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

        modelBuilder.Entity<KycLimit>(limit =>
        {
            limit.ToTable("kyc_limits");
            limit.HasKey(l => new
            {
                l.Tier,
                l.Action,
                l.Period,
            });
            limit.Property(l => l.Tier).HasConversion<string>().HasMaxLength(16);
            limit.Property(l => l.Action).HasConversion<string>().HasMaxLength(16);
            limit.Property(l => l.Period).HasConversion<string>().HasMaxLength(16);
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
    }
}
