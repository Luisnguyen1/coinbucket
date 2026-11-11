using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Infrastructure.Database;

/// <summary>
/// One entry of the per-pair write-ahead command log (TRD-004). The engine appends a batch of these
/// durably BEFORE applying the commands; recovery replays them in sequence order after a crash. The
/// command payload is the serialized domain command (stable polymorphic JSON contract).
/// </summary>
public sealed class CommandLogEntry
{
    public string Pair { get; set; } = string.Empty;

    public long Sequence { get; set; }

    public string CommandJson { get; set; } = string.Empty;

    /// <summary>Wall-clock stamp of the durable append (log rows only — never engine state).</summary>
    public DateTimeOffset AppendedAt { get; set; }
}

/// <summary>
/// A checkpoint of one pair's full matcher state (book + stops + counters). Snapshots are taken every N
/// commands and T seconds (plus graceful shutdown) so recovery replays at most N commands.
/// </summary>
public sealed class EngineSnapshotRow
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string Pair { get; set; } = string.Empty;

    public long LastSequence { get; set; }

    public string StateJson { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class TradingDbContext(DbContextOptions<TradingDbContext> options) : DbContext(options)
{
    public const string Schema = "trading";

    public DbSet<CommandLogEntry> CommandLog => Set<CommandLogEntry>();

    public DbSet<EngineSnapshotRow> EngineSnapshots => Set<EngineSnapshotRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<CommandLogEntry>(entry =>
        {
            entry.ToTable("command_log");
            entry.HasKey(e => new { e.Pair, e.Sequence });
            entry.Property(e => e.Pair).HasMaxLength(32).IsRequired();
            entry.Property(e => e.CommandJson).HasColumnType("jsonb").IsRequired();
            // Index for recovery: replay everything newer than a snapshot in one ordered scan.
            entry.HasIndex(e => new { e.Pair, e.Sequence });
        });

        modelBuilder.Entity<EngineSnapshotRow>(row =>
        {
            row.ToTable("engine_snapshots");
            row.HasKey(r => r.Id);
            row.Property(r => r.Pair).HasMaxLength(32).IsRequired();
            row.Property(r => r.StateJson).HasColumnType("jsonb").IsRequired();
            row.HasIndex(r => new { r.Pair, r.LastSequence }).IsUnique();
        });
    }
}
