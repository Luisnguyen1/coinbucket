using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Domain.Accounts;
using CoinBucket.Modules.Ledger.Domain.Adjustments;
using CoinBucket.Modules.Ledger.Domain.Assets;
using CoinBucket.Modules.Ledger.Domain.Entries;
using CoinBucket.Modules.Ledger.Domain.Integrity;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Ledger.Infrastructure.Database;

public sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options), ILedgerDbContext
{
    public const string Schema = "ledger";

    public DbSet<Asset> Assets => Set<Asset>();

    public DbSet<LedgerAccount> Accounts => Set<LedgerAccount>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public DbSet<Posting> Postings => Set<Posting>();

    public DbSet<Adjustment> Adjustments => Set<Adjustment>();

    public DbSet<IntegrityCheckResult> IntegrityChecks => Set<IntegrityCheckResult>();

    public void ClearTrackedChanges() => ChangeTracker.Clear();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // ADR-0005: exact decimal storage for every money amount.
        configurationBuilder.Properties<decimal>().HavePrecision(38, 18);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Asset>(asset =>
        {
            asset.ToTable("assets");
            asset.HasKey(a => a.Code);
            asset.Property(a => a.Code).HasMaxLength(Asset.CodeLength).ValueGeneratedNever();
            asset.Property(a => a.Name).HasMaxLength(64);
            // Seeded (BTC/ETH/USDT/USDC) via InsertData in the initial migration — HasData would need
            // accessible setters on the domain entity.
        });

        modelBuilder.Entity<LedgerAccount>(account =>
        {
            account.ToTable(
                "accounts",
                t =>
                {
                    // LED-002: the projection can never go negative.
                    t.HasCheckConstraint("ck_accounts_balance_non_negative", "balance >= 0");
                }
            );
            account.HasKey(a => a.Id);
            account.Property(a => a.AssetCode).HasMaxLength(Asset.CodeLength);
            account.Property(a => a.Purpose).HasConversion<string>().HasMaxLength(16);
            account
                .HasIndex(a => new
                {
                    a.OwnerUserId,
                    a.Purpose,
                    a.AssetCode,
                })
                .IsUnique();
            account.HasIndex(a => a.OwnerUserId);
            // The unique index must treat NULL owner (system accounts) as equal — see the migration,
            // which creates it with NULLS NOT DISTINCT (system Fees/Revenue/Custody/Adjustment rows).
        });

        modelBuilder.Entity<JournalEntry>(entry =>
        {
            entry.ToTable("journal_entries");
            entry.HasKey(e => e.Id);
            entry.Property(e => e.ReferenceType).HasMaxLength(JournalEntry.ReferenceTypeMaxLength);
            entry.Property(e => e.ReferenceId);
            entry.Property(e => e.IdempotencyKey).HasMaxLength(JournalEntry.IdempotencyKeyMaxLength);
            entry.Property(e => e.Memo).HasMaxLength(JournalEntry.MemoMaxLength);
            entry.Property(e => e.ActorType).HasConversion<string>().HasMaxLength(16);
            entry.HasIndex(e => e.IdempotencyKey).IsUnique();
            entry.HasIndex(e => new { e.ReferenceType, e.ReferenceId });
            entry.HasIndex(e => e.OccurredAt);
            entry
                .HasMany(e => e.Postings)
                .WithOne()
                .HasForeignKey(p => p.JournalEntryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Posting>(posting =>
        {
            posting.ToTable(
                "postings",
                t =>
                {
                    t.HasCheckConstraint("ck_postings_amount_non_zero", "amount <> 0");
                }
            );
            posting.HasKey(p => p.Id);
            posting.Property(p => p.AssetCode).HasMaxLength(Asset.CodeLength);
            posting.HasIndex(p => p.AccountId);
            posting.HasIndex(p => new { p.JournalEntryId, p.AccountId });
        });

        modelBuilder.Entity<Adjustment>(adjustment =>
        {
            adjustment.ToTable("adjustments");
            adjustment.HasKey(a => a.Id);
            adjustment.Property(a => a.AssetCode).HasMaxLength(Asset.CodeLength);
            adjustment.Property(a => a.Status).HasConversion<string>().HasMaxLength(16);
            adjustment.Property(a => a.Reason).HasMaxLength(Adjustment.ReasonMaxLength);
            adjustment.Property(a => a.TicketRef).HasMaxLength(Adjustment.TicketRefMaxLength);
            adjustment.Property(a => a.FailureReason).HasMaxLength(Adjustment.FailureReasonMaxLength);
            adjustment.HasIndex(a => a.Status);
            adjustment.HasIndex(a => a.TargetUserId);
        });

        modelBuilder.Entity<IntegrityCheckResult>(check =>
        {
            check.ToTable("integrity_checks");
            check.HasKey(c => c.Id);
            check.Property(c => c.DriftJson).HasColumnType("jsonb");
            check.HasIndex(c => c.CheckedAt);
        });
    }
}
