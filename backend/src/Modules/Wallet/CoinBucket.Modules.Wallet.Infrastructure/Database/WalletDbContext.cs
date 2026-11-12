using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain.Custody;
using CoinBucket.Modules.Wallet.Domain.Deposits;
using CoinBucket.Modules.Wallet.Domain.Networks;
using CoinBucket.Modules.Wallet.Domain.Reconciliation;
using CoinBucket.Modules.Wallet.Domain.Withdrawals;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Infrastructure.Database;

public sealed class WalletDbContext(DbContextOptions<WalletDbContext> options) : DbContext(options), IWalletDbContext
{
    public const string Schema = "wallet";

    public DbSet<Network> Networks => Set<Network>();

    public DbSet<AssetNetwork> AssetNetworks => Set<AssetNetwork>();

    public DbSet<DepositAddress> DepositAddresses => Set<DepositAddress>();

    public DbSet<Deposit> Deposits => Set<Deposit>();

    public DbSet<Withdrawal> Withdrawals => Set<Withdrawal>();

    public DbSet<CustodyMovement> CustodyMovements => Set<CustodyMovement>();

    public DbSet<ReconciliationCheck> ReconciliationChecks => Set<ReconciliationCheck>();

    public void ClearTrackedChanges() => ChangeTracker.Clear();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // ADR-0005: exact decimal storage for every money amount.
        configurationBuilder.Properties<decimal>().HavePrecision(38, 18);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Network>(network =>
        {
            network.ToTable("networks");
            network.HasKey(n => n.Code);
            network.Property(n => n.Code).HasMaxLength(Network.CodeMaxLength).ValueGeneratedNever();
            network.Property(n => n.Name).HasMaxLength(Network.NameMaxLength);
            network.Property(n => n.BlockExplorerUrlTemplate).HasMaxLength(Network.ExplorerTemplateMaxLength);
            // Seeded (BTC/ETH/BSC/TRON + mappings) via InsertData in the initial migration — HasData
            // would need accessible setters on the domain entity.
        });

        modelBuilder.Entity<AssetNetwork>(assetNetwork =>
        {
            assetNetwork.ToTable("asset_networks");
            assetNetwork.HasKey(an => an.Id);
            assetNetwork.Property(an => an.AssetCode).HasMaxLength(AssetNetwork.AssetCodeMaxLength);
            assetNetwork.Property(an => an.NetworkCode).HasMaxLength(Network.CodeMaxLength);
            assetNetwork.Property(an => an.ContractAddress).HasMaxLength(AssetNetwork.ContractAddressMaxLength);
            assetNetwork.HasIndex(an => new { an.AssetCode, an.NetworkCode }).IsUnique();
            assetNetwork.HasIndex(an => an.NetworkCode);
        });

        modelBuilder.Entity<DepositAddress>(address =>
        {
            address.ToTable("deposit_addresses");
            address.HasKey(a => a.Id);
            address.Property(a => a.NetworkCode).HasMaxLength(Network.CodeMaxLength);
            address.Property(a => a.Address).HasMaxLength(DepositAddress.AddressMaxLength);
            address.Property(a => a.Memo).HasMaxLength(DepositAddress.MemoMaxLength);
            // CUS-003: one address per user per network; an address is never reused across users.
            address.HasIndex(a => new { a.UserId, a.NetworkCode }).IsUnique();
            address.HasIndex(a => new { a.NetworkCode, a.Address }).IsUnique();
        });

        modelBuilder.Entity<Deposit>(deposit =>
        {
            deposit.ToTable("deposits");
            deposit.HasKey(d => d.Id);
            deposit.Property(d => d.NetworkCode).HasMaxLength(Network.CodeMaxLength);
            deposit.Property(d => d.AssetCode).HasMaxLength(AssetNetwork.AssetCodeMaxLength);
            deposit.Property(d => d.TxHash).HasMaxLength(Deposit.TxHashMaxLength);
            deposit.HasIndex(d => new { d.TxHash, d.OutputIndex }).IsUnique(); // CUS-004: idempotent by hash + output index
            deposit.HasIndex(d => new { d.UserId, d.Status });
            deposit.HasIndex(d => new { d.Status, d.DetectedAt });
        });

        modelBuilder.Entity<Withdrawal>(withdrawal =>
        {
            withdrawal.ToTable("withdrawals");
            withdrawal.HasKey(w => w.Id);
            withdrawal.Property(w => w.NetworkCode).HasMaxLength(Network.CodeMaxLength);
            withdrawal.Property(w => w.AssetCode).HasMaxLength(AssetNetwork.AssetCodeMaxLength);
            withdrawal.Property(w => w.Address).HasMaxLength(Withdrawal.AddressMaxLength);
            withdrawal.Property(w => w.Memo).HasMaxLength(Withdrawal.MemoMaxLength);
            withdrawal.Property(w => w.TxHash).HasMaxLength(Withdrawal.TxHashMaxLength);
            withdrawal.Property(w => w.RejectionReason).HasMaxLength(Withdrawal.RejectionReasonMaxLength);
            withdrawal.Property(w => w.Status).HasConversion<string>().HasMaxLength(24);
            withdrawal.HasIndex(w => w.Status);
            withdrawal.HasIndex(w => new { w.UserId, w.CreatedAt });
        });

        modelBuilder.Entity<CustodyMovement>(movement =>
        {
            movement.ToTable("custody_movements");
            movement.HasKey(m => m.Id);
            movement.Property(m => m.AssetCode).HasMaxLength(AssetNetwork.AssetCodeMaxLength);
            movement.Property(m => m.Kind).HasConversion<string>().HasMaxLength(24);
            movement.HasIndex(m => m.AssetCode);
            movement.HasIndex(m => m.ReferenceId);
        });

        modelBuilder.Entity<ReconciliationCheck>(check =>
        {
            check.ToTable("reconciliation_checks");
            check.HasKey(c => c.Id);
            check.Property(c => c.AssetCode).HasMaxLength(AssetNetwork.AssetCodeMaxLength);
            check.HasIndex(c => c.CheckedAt);
        });
    }
}
