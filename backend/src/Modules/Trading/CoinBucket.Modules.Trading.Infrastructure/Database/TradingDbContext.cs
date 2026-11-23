using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain.Fees;
using CoinBucket.Modules.Trading.Domain.Portfolio;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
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

public sealed class TradingDbContext(DbContextOptions<TradingDbContext> options) : DbContext(options), ITradingDbContext
{
    public const string Schema = "trading";

    public DbSet<CommandLogEntry> CommandLog => Set<CommandLogEntry>();

    public DbSet<EngineSnapshotRow> EngineSnapshots => Set<EngineSnapshotRow>();

    public DbSet<TradingPair> Pairs => Set<TradingPair>();

    public DbSet<FeeTier> FeeTiers => Set<FeeTier>();

    public DbSet<UserFeeTier> UserFeeTiers => Set<UserFeeTier>();

    public DbSet<OrderRecord> Orders => Set<OrderRecord>();

    public DbSet<TradeExecutionRecord> TradeExecutions => Set<TradeExecutionRecord>();

    public DbSet<PortfolioSnapshot> PortfolioSnapshots => Set<PortfolioSnapshot>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // ADR-0005: exact decimal storage for every money amount.
        configurationBuilder.Properties<decimal>().HavePrecision(38, 18);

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

        modelBuilder.Entity<TradingPair>(pair =>
        {
            pair.ToTable("pairs");
            pair.HasKey(p => p.Symbol);
            pair.Property(p => p.Symbol).HasMaxLength(TradingPair.SymbolMaxLength).ValueGeneratedNever();
            pair.Property(p => p.BaseAsset).HasMaxLength(TradingPair.AssetCodeMaxLength).IsRequired();
            pair.Property(p => p.QuoteAsset).HasMaxLength(TradingPair.AssetCodeMaxLength).IsRequired();
            pair.Property(p => p.Status).HasConversion<string>().HasMaxLength(16);
            // Seeded (BTCUSDT/ETHUSDT/BNBUSDT) via InsertData in the migration — HasData would need
            // accessible setters on the domain entity.
        });

        modelBuilder.Entity<FeeTier>(tier =>
        {
            tier.ToTable("fee_tiers");
            tier.HasKey(t => t.Tier);
            tier.Property(t => t.Tier).ValueGeneratedNever();
            tier.Property(t => t.VolumeThresholdUsd).HasPrecision(38, 18);
            // Seeded with the default schedule (tiers 0..9) via InsertData in the migration.
        });

        modelBuilder.Entity<UserFeeTier>(userTier =>
        {
            userTier.ToTable("user_fee_tiers");
            userTier.HasKey(u => u.UserId);
            userTier.Property(u => u.Volume30dUsd).HasPrecision(38, 18);
        });

        modelBuilder.Entity<OrderRecord>(order =>
        {
            order.ToTable("orders");
            order.HasKey(o => o.OrderId);
            order.Property(o => o.Pair).HasMaxLength(OrderRecord.PairMaxLength).IsRequired();
            order.Property(o => o.ClientOrderId).HasMaxLength(OrderRecord.ClientOrderIdMaxLength);
            order.Property(o => o.Side).HasConversion<string>().HasMaxLength(16);
            order.Property(o => o.Type).HasConversion<string>().HasMaxLength(24);
            order.Property(o => o.TimeInForce).HasConversion<string>().HasMaxLength(24);
            order.Property(o => o.StpMode).HasConversion<string>().HasMaxLength(24);
            order.Property(o => o.Status).HasConversion<string>().HasMaxLength(32);
            order.Property(o => o.RejectReason).HasConversion<string>().HasMaxLength(32);
            order.Property(o => o.CancelReason).HasConversion<string>().HasMaxLength(32);
            // Client order ids are unique per user (TRD-002 idempotency).
            order.HasIndex(o => new { o.UserId, o.ClientOrderId }).IsUnique();
            order.HasIndex(o => new { o.UserId, o.Status });
            order.HasIndex(o => new
            {
                o.UserId,
                o.Pair,
                o.UpdatedAt,
            });
            // Open orders per pair: admin halt / circuit breaker cancel-all scans.
            order.HasIndex(o => new { o.Pair, o.Status });
        });

        modelBuilder.Entity<TradeExecutionRecord>(trade =>
        {
            trade.ToTable("trade_executions");
            trade.HasKey(t => t.TradeId);
            trade.Property(t => t.Pair).HasMaxLength(TradeExecutionRecord.PairMaxLength).IsRequired();
            trade.Property(t => t.AggressorSide).HasConversion<string>().HasMaxLength(8);
            trade.Property(t => t.MakerFeeAsset).HasMaxLength(TradingPair.AssetCodeMaxLength);
            trade.Property(t => t.TakerFeeAsset).HasMaxLength(TradingPair.AssetCodeMaxLength);
            // Public trades feed + candles (aggregated on the fly with time_bucket — documented choice).
            trade.HasIndex(t => new { t.Pair, t.ExecutedAt });
            // Fee-tier volume recomputation (TRD-008) and trade history per user.
            trade.HasIndex(t => new { t.MakerUserId, t.ExecutedAt });
            trade.HasIndex(t => new { t.TakerUserId, t.ExecutedAt });
            // Unsettled sweep by the settlement retry worker.
            trade.HasIndex(t => t.SettledAt).HasFilter("settled_at is null");
        });

        // Hourly portfolio valuations (GRW-003) powering the value chart and the 24h change read.
        modelBuilder.Entity<PortfolioSnapshot>(snapshot =>
        {
            snapshot.ToTable("portfolio_snapshots");
            snapshot.HasKey(s => s.Id);
            snapshot.Property(s => s.AssetsJson).HasColumnType("jsonb").IsRequired();
            snapshot.HasIndex(s => new { s.UserId, s.TakenAt });
        });
    }
}
