using CoinBucket.Modules.Ledger.Domain.Accounts;
using CoinBucket.Modules.Ledger.Domain.Adjustments;
using CoinBucket.Modules.Ledger.Domain.Assets;
using CoinBucket.Modules.Ledger.Domain.Entries;
using CoinBucket.Modules.Ledger.Domain.Integrity;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Ledger.Application.Abstractions;

/// <summary>
/// The Ledger module's unit of work. Balanced postings commit atomically with the balance projection
/// through <see cref="ILedgerPostingService"/> (Infrastructure); this interface stays core-EF only.
/// </summary>
public interface ILedgerDbContext
{
    DbSet<Asset> Assets { get; }

    DbSet<LedgerAccount> Accounts { get; }

    DbSet<JournalEntry> JournalEntries { get; }

    DbSet<Posting> Postings { get; }

    DbSet<Adjustment> Adjustments { get; }

    DbSet<IntegrityCheckResult> IntegrityChecks { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Detaches all tracked entities — used to reset state after a rolled-back attempt.</summary>
    void ClearTrackedChanges();
}
