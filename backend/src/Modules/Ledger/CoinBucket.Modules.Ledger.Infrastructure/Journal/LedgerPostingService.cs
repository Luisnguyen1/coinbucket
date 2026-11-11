using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Ledger.Domain;
using CoinBucket.Modules.Ledger.Domain.Accounts;
using CoinBucket.Modules.Ledger.Domain.Assets;
using CoinBucket.Modules.Ledger.Domain.Entries;
using CoinBucket.Modules.Ledger.Domain.Money;
using CoinBucket.Modules.Ledger.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Ledger.Infrastructure.Journal;

/// <summary>
/// <see cref="ILedgerPostingService"/> implementation (LED-001/002): resolves (creating when missing)
/// the referenced accounts, row-locks them with SELECT ... FOR UPDATE in deterministic id order
/// (deadlock avoidance), validates sufficiency and precision, then commits the immutable journal entry
/// and the balance projection in ONE transaction. Idempotent via a unique idempotency key: a replay
/// returns the original entry without posting again. Lives in Infrastructure because FOR UPDATE and
/// transactions need EF Core's relational API (same pattern as Audit's hash-chain writer).
/// </summary>
internal sealed partial class LedgerPostingService(
    LedgerDbContext db,
    TimeProvider timeProvider,
    ILogger<LedgerPostingService> logger
) : ILedgerPostingService
{
    public async Task<Result<LedgerOperationResult>> PostAsync(
        string referenceType,
        Guid referenceId,
        EntryActorType actorType,
        Guid? actorUserId,
        IReadOnlyList<PostingLeg> legs,
        string? memo,
        string? idempotencyKey,
        CancellationToken cancellationToken
    )
    {
        if (idempotencyKey is not null)
        {
            var replayedId = await FindEntryIdByKeyAsync(idempotencyKey, CancellationToken.None);
            if (replayedId is not null)
            {
                return new LedgerOperationResult(replayedId.Value, Replayed: true);
            }
        }

        var normalizedLegs = legs.Select(l => l with { AssetCode = Asset.Normalize(l.AssetCode) }).ToList();

        // Business-shape validation returns errors (the ILedgerApi contract never throws); the domain
        // factory re-checks everything as defense in depth.
        if (normalizedLegs.Count < 2)
        {
            return Result.Failure<LedgerOperationResult>(LedgerErrors.TooFewPostings);
        }

        if (normalizedLegs.Any(l => l.Amount == 0m))
        {
            return Result.Failure<LedgerOperationResult>(LedgerErrors.ZeroAmountPosting);
        }

        var sumsPerAsset = normalizedLegs.GroupBy(l => l.AssetCode).ToDictionary(g => g.Key, g => g.Sum(l => l.Amount));
        if (sumsPerAsset.Values.Any(sum => sum != 0m))
        {
            return Result.Failure<LedgerOperationResult>(LedgerErrors.UnbalancedEntry);
        }

        var validated = await ValidateAssetsAsync(normalizedLegs, cancellationToken);
        if (validated.IsFailure)
        {
            return Result.Failure<LedgerOperationResult>(validated.Error);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var resolved = await ResolveAccountsAsync(normalizedLegs, cancellationToken);

            // Row-lock the touched accounts; EF materializes the tracked entities with the balances
            // as read under lock (authoritative). Enumerated immediately so the SQL runs verbatim.
            var lockedAccounts = await db
                .Accounts.FromSql(
                    $"SELECT * FROM ledger.accounts WHERE id = ANY({resolved.Select(r => r.AccountId).Distinct().Order().ToArray()}) ORDER BY id FOR UPDATE"
                )
                .ToDictionaryAsync(a => a.Id, cancellationToken);

            var applied = ApplyBalances(resolved, lockedAccounts);
            if (applied.IsFailure)
            {
                return Result.Failure<LedgerOperationResult>(applied.Error);
            }

            var entry = JournalEntry.Create(
                Guid.CreateVersion7(),
                timeProvider.GetUtcNow(),
                referenceType,
                referenceId,
                actorType,
                actorUserId,
                [.. resolved.Select(r => (r.AccountId, r.Amount, r.AssetCode))],
                memo,
                idempotencyKey
            );
            db.JournalEntries.Add(entry);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            LogPosted(logger, entry.Id, entry.ReferenceType, entry.Postings.Count);
            return new LedgerOperationResult(entry.Id, Replayed: false);
        }
        catch (DbUpdateException)
        {
            // A concurrent duplicate (entry idempotency key, or an account created in parallel) won
            // the race: undo, then replay the winner's entry when we carry the same key.
            await transaction.RollbackAsync(CancellationToken.None);
            db.ClearTrackedChanges();

            if (idempotencyKey is not null)
            {
                var winnerId = await FindEntryIdByKeyAsync(idempotencyKey, CancellationToken.None);
                if (winnerId is not null)
                {
                    return new LedgerOperationResult(winnerId.Value, Replayed: true);
                }
            }

            throw;
        }
    }

    public Task<Result<LedgerOperationResult>> LockAsync(
        Guid userId,
        string assetCode,
        decimal amount,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken
    ) =>
        PostAsync(
            referenceType,
            referenceId,
            EntryActorType.System,
            userId,
            [
                new PostingLeg(userId, AccountPurpose.Available, assetCode, -amount),
                new PostingLeg(userId, AccountPurpose.Locked, assetCode, amount),
            ],
            memo: null,
            idempotencyKey: LockKey(userId, assetCode, referenceId),
            cancellationToken
        );

    public async Task<Result<LedgerOperationResult>> UnlockAsync(
        Guid userId,
        string assetCode,
        decimal? amount,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken
    )
    {
        if (amount is null)
        {
            var resolvedAmount = await ResolveFullLockAmountAsync(userId, assetCode, referenceId, cancellationToken);
            if (resolvedAmount.IsFailure)
            {
                return Result.Failure<LedgerOperationResult>(resolvedAmount.Error);
            }

            amount = resolvedAmount.Value;
        }

        return await PostAsync(
            referenceType,
            referenceId,
            EntryActorType.System,
            userId,
            [
                new PostingLeg(userId, AccountPurpose.Locked, assetCode, -amount.Value),
                new PostingLeg(userId, AccountPurpose.Available, assetCode, amount.Value),
            ],
            memo: null,
            idempotencyKey: UnlockKey(userId, assetCode, referenceId),
            cancellationToken
        );
    }

    /// <summary>Deterministic idempotency keys so lock/unlock replays work across calls and processes.</summary>
    private static string LockKey(Guid userId, string assetCode, Guid referenceId) =>
        $"lock:{userId}:{Asset.Normalize(assetCode)}:{referenceId}";

    private static string UnlockKey(Guid userId, string assetCode, Guid referenceId) =>
        $"unlock:{userId}:{Asset.Normalize(assetCode)}:{referenceId}";

    /// <summary>Amount locked by a previous lock: the positive posting on the user's Locked account.</summary>
    private async Task<Result<decimal>> ResolveFullLockAmountAsync(
        Guid userId,
        string assetCode,
        Guid referenceId,
        CancellationToken cancellationToken
    )
    {
        var normalized = Asset.Normalize(assetCode);
        var lockEntryId = await FindEntryIdByKeyAsync(LockKey(userId, normalized, referenceId), cancellationToken);
        if (lockEntryId is null)
        {
            return LedgerErrors.LockReferenceNotFound;
        }

        var lockedAccountId = await db
            .Accounts.AsNoTracking()
            .Where(a => a.OwnerUserId == userId && a.AssetCode == normalized && a.Purpose == AccountPurpose.Locked)
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (lockedAccountId is null)
        {
            return LedgerErrors.LockReferenceNotFound;
        }

        var lockedAmount = await db
            .Postings.AsNoTracking()
            .Where(p => p.JournalEntryId == lockEntryId.Value && p.AccountId == lockedAccountId.Value)
            .Select(p => (decimal?)p.Amount)
            .SingleOrDefaultAsync(cancellationToken);

        return lockedAmount is > 0m
            ? Result.Success(lockedAmount.Value)
            : Result.Failure<decimal>(LedgerErrors.LockReferenceNotFound);
    }

    private async Task<Result> ValidateAssetsAsync(IReadOnlyList<PostingLeg> legs, CancellationToken cancellationToken)
    {
        var assetCodes = legs.Select(l => l.AssetCode).Distinct().ToArray();
        var assets = await db
            .Assets.Where(a => assetCodes.Contains(a.Code))
            .ToDictionaryAsync(a => a.Code, StringComparer.Ordinal, cancellationToken);

        foreach (var code in assetCodes)
        {
            if (!assets.TryGetValue(code, out var asset))
            {
                return LedgerErrors.AssetNotFound;
            }

            if (!asset.IsActive)
            {
                return LedgerErrors.AssetInactive;
            }
        }

        foreach (var leg in legs)
        {
            if (new Money(leg.Amount, leg.AssetCode, assets[leg.AssetCode].Precision).ExceedsPrecision())
            {
                return LedgerErrors.PrecisionExceeded;
            }
        }

        return Result.Success();
    }

    /// <summary>Loads the referenced accounts, creating any missing one (users get Available/Locked lazily).</summary>
    private async Task<List<ResolvedLeg>> ResolveAccountsAsync(
        IReadOnlyList<PostingLeg> legs,
        CancellationToken cancellationToken
    )
    {
        var combos = legs.Select(l => (l.OwnerUserId, l.Purpose, l.AssetCode)).Distinct().ToArray();
        var codes = combos.Select(c => c.AssetCode).Distinct().ToArray();
        var purposes = combos.Select(c => c.Purpose).Distinct().ToArray();
        var owners = combos
            .Where(c => c.OwnerUserId is not null)
            .Select(c => c.OwnerUserId!.Value)
            .Distinct()
            .ToArray();

        var byKey = (
            await db
                .Accounts.Where(a =>
                    codes.Contains(a.AssetCode)
                    && purposes.Contains(a.Purpose)
                    && (a.OwnerUserId == null || owners.Contains(a.OwnerUserId!.Value))
                )
                .ToListAsync(cancellationToken)
        ).ToDictionary(a => (a.OwnerUserId, a.Purpose, a.AssetCode), a => a.Id);

        var created = false;
        foreach (var combo in combos)
        {
            if (byKey.ContainsKey(combo))
            {
                continue;
            }

            var account = LedgerAccount.Create(
                Guid.CreateVersion7(),
                combo.OwnerUserId,
                combo.AssetCode,
                combo.Purpose
            );
            db.Accounts.Add(account);
            byKey[combo] = account.Id;
            created = true;
        }

        if (created)
        {
            // Concurrent creation of the same account loses the unique-index race; PostAsync's
            // DbUpdateException path replays/retries.
            await db.SaveChangesAsync(cancellationToken);
        }

        return
        [
            .. legs.Select(l => new ResolvedLeg(byKey[(l.OwnerUserId, l.Purpose, l.AssetCode)], l.Amount, l.AssetCode)),
        ];
    }

    /// <summary>
    /// Applies signed deltas to the locked accounts. User accounts must stay non-negative (checked
    /// BEFORE mutating anything so a rejected entry leaves no half-applied state); system contra
    /// accounts may go negative (e.g. Adjustment funding user credits — see LedgerAccount.ApplyDelta).
    /// </summary>
    private static Result ApplyBalances(
        IReadOnlyList<ResolvedLeg> legs,
        IReadOnlyDictionary<Guid, LedgerAccount> lockedAccounts
    )
    {
        var deltas = legs.GroupBy(l => l.AccountId).ToDictionary(g => g.Key, g => g.Sum(l => l.Amount));

        foreach (var (accountId, delta) in deltas)
        {
            if (lockedAccounts[accountId].OwnerUserId is not null && lockedAccounts[accountId].Balance + delta < 0m)
            {
                return LedgerErrors.InsufficientFunds;
            }
        }

        foreach (var (accountId, delta) in deltas)
        {
            lockedAccounts[accountId].ApplyDelta(delta);
        }

        return Result.Success();
    }

    private async Task<Guid?> FindEntryIdByKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        await db
            .JournalEntries.AsNoTracking()
            .Where(e => e.IdempotencyKey == idempotencyKey)
            .Select(e => (Guid?)e.Id)
            .SingleOrDefaultAsync(cancellationToken);

    [LoggerMessage(
        Level = LogLevel.Debug,
        Message = "Posted journal entry {EntryId} ({ReferenceType}, {PostingCount} postings)"
    )]
    private static partial void LogPosted(ILogger logger, Guid entryId, string referenceType, int postingCount);

    /// <summary>A posting leg resolved to a concrete (locked) account id.</summary>
    private sealed record ResolvedLeg(Guid AccountId, decimal Amount, string AssetCode);
}
