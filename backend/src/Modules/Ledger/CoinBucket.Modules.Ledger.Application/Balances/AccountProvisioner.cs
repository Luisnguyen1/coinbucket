using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Ledger.Application.Balances;

/// <summary>
/// Creates missing ledger accounts idempotently (LED-002). Users get Available + Locked per active
/// asset; system purposes (Fees/Revenue/Custody/Adjustment) are created on first use by the posting
/// service. Safe under concurrency: the unique (owner, purpose, asset) index makes duplicates
/// impossible; a losing concurrent insert is swallowed because the account then already exists.
/// </summary>
internal sealed class AccountProvisioner(ILedgerDbContext db)
{
    public async Task EnsureUserAccountsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var activeAssets = await db
            .Assets.AsNoTracking()
            .Where(a => a.IsActive)
            .Select(a => a.Code)
            .ToListAsync(cancellationToken);

        var userPurposes = new[] { AccountPurpose.Available, AccountPurpose.Locked };

        await EnsureAccountsAsync(
            activeAssets.SelectMany(code =>
                userPurposes.Select(purpose => (OwnerUserId: (Guid?)userId, Purpose: purpose, AssetCode: code))
            ),
            cancellationToken
        );
    }

    /// <summary>Creates the given (owner, purpose, asset) accounts that do not exist yet.</summary>
    public async Task EnsureAccountsAsync(
        IEnumerable<(Guid? OwnerUserId, AccountPurpose Purpose, string AssetCode)> combos,
        CancellationToken cancellationToken
    )
    {
        var wanted = combos.Distinct().ToArray();
        var codes = wanted.Select(c => c.AssetCode).Distinct().ToArray();
        var purposes = wanted.Select(c => c.Purpose).Distinct().ToArray();
        var owners = wanted
            .Where(c => c.OwnerUserId is not null)
            .Select(c => c.OwnerUserId!.Value)
            .Distinct()
            .ToArray();

        var existing = await db
            .Accounts.AsNoTracking()
            .Where(a =>
                codes.Contains(a.AssetCode)
                && purposes.Contains(a.Purpose)
                && (a.OwnerUserId == null || owners.Contains(a.OwnerUserId!.Value))
            )
            .Select(a => new
            {
                a.OwnerUserId,
                a.Purpose,
                a.AssetCode,
            })
            .ToListAsync(cancellationToken);

        var have = existing.Select(a => (a.OwnerUserId, a.Purpose, a.AssetCode)).ToHashSet();
        var missing = wanted.Where(c => !have.Contains(c)).ToArray();

        foreach (var combo in missing)
        {
            // Per-account save: a concurrent creator winning the unique-index race must not roll
            // back the other creations.
            try
            {
                db.Accounts.Add(
                    LedgerAccount.Create(Guid.CreateVersion7(), combo.OwnerUserId, combo.AssetCode, combo.Purpose)
                );
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                db.ClearTrackedChanges();
            }
        }
    }
}
