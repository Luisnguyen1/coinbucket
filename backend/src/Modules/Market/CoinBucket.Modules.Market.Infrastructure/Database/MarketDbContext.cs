using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Alerts;
using CoinBucket.Modules.Market.Domain.Coins;
using CoinBucket.Modules.Market.Domain.Watchlists;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Infrastructure.Database;

public sealed class MarketDbContext(DbContextOptions<MarketDbContext> options) : DbContext(options), IMarketDbContext
{
    public const string Schema = "market";

    public DbSet<Coin> Coins => Set<Coin>();

    public DbSet<PriceTick> PriceTicks => Set<PriceTick>();

    public DbSet<WatchlistItem> WatchlistItems => Set<WatchlistItem>();

    public DbSet<CoinCategory> CoinCategories => Set<CoinCategory>();

    public DbSet<CoinCategoryLink> CoinCategoryLinks => Set<CoinCategoryLink>();

    public DbSet<CoinViewCount> CoinViewCounts => Set<CoinViewCount>();

    public DbSet<FxRate> FxRates => Set<FxRate>();

    public DbSet<PriceAlert> PriceAlerts => Set<PriceAlert>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // Crypto amounts need many decimal places; see docs/adr/0005-money-and-ledger.md.
        configurationBuilder.Properties<decimal>().HavePrecision(38, 18);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Coin>(coin =>
        {
            coin.ToTable("coins");
            coin.HasKey(c => c.Id);
            coin.Property(c => c.ExternalId).HasMaxLength(128).IsRequired();
            coin.Property(c => c.Slug).HasMaxLength(128).IsRequired();
            coin.Property(c => c.Symbol).HasMaxLength(32).IsRequired();
            coin.Property(c => c.Name).HasMaxLength(128).IsRequired();
            coin.Property(c => c.ImageUrl).HasMaxLength(512);
            coin.HasIndex(c => c.ExternalId).IsUnique();
            coin.HasIndex(c => c.Slug).IsUnique();
            coin.HasIndex(c => c.Rank);
            coin.Ignore(c => c.DomainEvents);
        });

        // TimescaleDB hypertable (created in the migration). The time column must be part of the primary key.
        modelBuilder.Entity<PriceTick>(tick =>
        {
            tick.ToTable("price_ticks");
            tick.HasKey(t => new { t.CoinId, t.Time });
            tick.HasOne<Coin>().WithMany().HasForeignKey(t => t.CoinId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WatchlistItem>(item =>
        {
            item.ToTable("watchlist_items");
            item.HasKey(w => new { w.UserId, w.CoinId });
            item.HasOne<Coin>().WithMany().HasForeignKey(w => w.CoinId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CoinCategory>(category =>
        {
            category.ToTable("coin_categories");
            category.HasKey(c => c.Id);
            category.Property(c => c.ExternalId).HasMaxLength(128).IsRequired();
            category.Property(c => c.Name).HasMaxLength(128).IsRequired();
            category.HasIndex(c => c.ExternalId).IsUnique();
        });

        modelBuilder.Entity<CoinCategoryLink>(link =>
        {
            link.ToTable("coin_category_links");
            link.HasKey(l => new { l.CoinId, l.CategoryId });
            link.HasOne<Coin>().WithMany().HasForeignKey(l => l.CoinId).OnDelete(DeleteBehavior.Cascade);
            link.HasOne<CoinCategory>().WithMany().HasForeignKey(l => l.CategoryId).OnDelete(DeleteBehavior.Cascade);
            link.HasIndex(l => l.CategoryId);
        });

        // Hourly page-view counters powering the trending highlight (LST-003).
        modelBuilder.Entity<CoinViewCount>(view =>
        {
            view.ToTable("coin_view_counts");
            view.HasKey(v => new { v.CoinId, v.Hour });
            view.HasOne<Coin>().WithMany().HasForeignKey(v => v.CoinId).OnDelete(DeleteBehavior.Cascade);
            view.HasIndex(v => v.Hour);
        });

        modelBuilder.Entity<FxRate>(rate =>
        {
            rate.ToTable("fx_rates");
            rate.HasKey(r => r.Currency);
            rate.Property(r => r.Currency).HasMaxLength(3).IsRequired();
        });

        // User price alerts (GRW-001), swept by the evaluator after each sync batch.
        modelBuilder.Entity<PriceAlert>(alert =>
        {
            alert.ToTable("price_alerts");
            alert.HasKey(a => a.Id);
            alert.Property(a => a.Kind).HasConversion<string>().HasMaxLength(16);
            alert.Property(a => a.Status).HasConversion<string>().HasMaxLength(16);
            alert.HasOne<Coin>().WithMany().HasForeignKey(a => a.CoinId).OnDelete(DeleteBehavior.Cascade);
            alert.HasIndex(a => a.UserId);
            // The evaluator's per-batch scan: active alerts of the coins just synced.
            alert.HasIndex(a => new { a.Status, a.CoinId });
            alert.Ignore(a => a.DomainEvents);
        });
    }
}
