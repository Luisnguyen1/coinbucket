using CoinBucket.Modules.Wallet.Domain.Custody;
using CoinBucket.Modules.Wallet.Domain.Deposits;
using CoinBucket.Modules.Wallet.Domain.Networks;
using CoinBucket.Modules.Wallet.Domain.Reconciliation;
using CoinBucket.Modules.Wallet.Domain.Withdrawals;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Abstractions;

/// <summary>EF Core surface the Wallet module's handlers use (schema <c>wallet</c>).</summary>
public interface IWalletDbContext
{
    DbSet<Network> Networks { get; }

    DbSet<AssetNetwork> AssetNetworks { get; }

    DbSet<DepositAddress> DepositAddresses { get; }

    DbSet<Deposit> Deposits { get; }

    DbSet<Withdrawal> Withdrawals { get; }

    DbSet<CustodyMovement> CustodyMovements { get; }

    DbSet<ReconciliationCheck> ReconciliationChecks { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    void ClearTrackedChanges();
}
