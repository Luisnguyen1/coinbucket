using CoinBucket.Modules.Market.Application.Abstractions;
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
    }
}
