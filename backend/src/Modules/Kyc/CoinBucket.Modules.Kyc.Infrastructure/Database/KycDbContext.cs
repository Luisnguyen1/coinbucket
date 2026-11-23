using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Infrastructure.Database;

public sealed class KycDbContext(DbContextOptions<KycDbContext> options) : DbContext(options), IKycDbContext
{
    public const string Schema = "kyc";

    public DbSet<KycProfile> KycProfiles => Set<KycProfile>();

    public DbSet<KycReview> KycReviews => Set<KycReview>();

    public DbSet<KycLimit> KycLimits => Set<KycLimit>();

    public DbSet<KycWebhookEvent> KycWebhookEvents => Set<KycWebhookEvent>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // USD-equivalent caps follow the platform money convention (ADR-0005).
        configurationBuilder.Properties<decimal>().HavePrecision(38, 18);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<KycProfile>(profile =>
        {
            profile.ToTable("kyc_profiles");
            profile.HasKey(p => p.Id);
            profile.Property(p => p.Tier).HasConversion<string>().HasMaxLength(16);
            profile.Property(p => p.Status).HasConversion<string>().HasMaxLength(16);
            profile.Property(p => p.ProviderReference).HasMaxLength(128);
            profile.Property(p => p.RejectionReason).HasMaxLength(KycReview.NoteMaxLength);
            profile.HasIndex(p => p.UserId).IsUnique();
            profile.HasIndex(p => p.ProviderReference).IsUnique();
            profile.HasIndex(p => p.RecheckDueAt);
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
            webhook.ToTable("kyc_webhook_events");
            webhook.HasKey(w => w.Id);
            webhook.Property(w => w.Id).HasMaxLength(128);
            webhook.Property(w => w.ProviderReference).HasMaxLength(128).IsRequired();
            webhook.Property(w => w.PayloadJson).HasColumnType("jsonb");
        });
    }
}
