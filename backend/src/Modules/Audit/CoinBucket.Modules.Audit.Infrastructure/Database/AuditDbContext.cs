using CoinBucket.Modules.Audit.Application.Abstractions;
using CoinBucket.Modules.Audit.Domain.AuditTrail;
using CoinBucket.Modules.Audit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Audit.Infrastructure.Database;

public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options), IAuditDbContext
{
    public const string Schema = "audit";

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<UserAnonymization> UserAnonymizations => Set<UserAnonymization>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<AuditEntry>(entry =>
        {
            entry.ToTable("audit_entries");
            entry.HasKey(e => e.Id);
            entry.Property(e => e.Action).HasMaxLength(AuditEntry.ActionMaxLength).IsRequired();
            entry.Property(e => e.ActorType).HasConversion<string>().HasMaxLength(16);
            entry.Property(e => e.SubjectType).HasMaxLength(AuditEntry.SubjectTypeMaxLength);
            entry.Property(e => e.IpAddress).HasMaxLength(AuditEntry.IpAddressMaxLength);
            entry.Property(e => e.UserAgent).HasMaxLength(AuditEntry.UserAgentMaxLength);
            entry.Property(e => e.BeforeJson).HasColumnType("jsonb");
            entry.Property(e => e.AfterJson).HasColumnType("jsonb");
            entry.Property(e => e.PreviousHash).HasMaxLength(AuditEntry.HashLength).IsRequired();
            entry.Property(e => e.Hash).HasMaxLength(AuditEntry.HashLength).IsRequired();
            // Chain order is "ORDER BY id" (Guid v7 = time ordered; the PK index serves it) plus viewer filters.
            entry.HasIndex(e => e.OccurredAt);
            entry.HasIndex(e => e.ActorUserId);
            entry.HasIndex(e => new { e.SubjectType, e.SubjectId });
            entry.HasIndex(e => e.Action);
        });

        modelBuilder.Entity<UserAnonymization>(anonymization =>
        {
            anonymization.ToTable("user_anonymizations");
            anonymization.HasKey(a => a.Id);
            anonymization.Property(a => a.AnonymousId).IsRequired();
            anonymization.HasIndex(a => a.OriginalUserId).IsUnique();
            anonymization.HasIndex(a => a.AnonymousId).IsUnique();
        });
    }
}
