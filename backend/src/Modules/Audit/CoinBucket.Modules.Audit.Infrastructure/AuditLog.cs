using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Audit.Domain.AuditTrail;
using CoinBucket.Modules.Audit.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using BuildingBlocksAuditActorType = CoinBucket.BuildingBlocks.Application.Abstractions.AuditActorType;
using DomainAuditActorType = CoinBucket.Modules.Audit.Domain.AuditTrail.AuditActorType;

namespace CoinBucket.Modules.Audit.Infrastructure;

/// <summary>
/// <see cref="IAuditLog"/> implementation (AUD-001): appends one hash-chained entry per call. Appends
/// are serialized with a PostgreSQL transaction-scoped advisory lock so concurrent writers always chain
/// onto the true latest hash; the read-modify-write runs inside one transaction so a crash never leaves
/// a forked chain.
/// </summary>
internal sealed partial class AuditLog(AuditDbContext db, TimeProvider timeProvider, ILogger<AuditLog> logger)
    : IAuditLog
{
    /// <summary>Advisory-lock key for the chain append critical section (any stable bigint works).</summary>
    private const long ChainLockKey = 6_283_185_307_158;

    public async Task AppendAsync(AuditEntryInput input, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Action);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // xact-scoped: held until commit/rollback and released automatically on crash.
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ChainLockKey})", cancellationToken);

        var previousHash = await db
            .AuditEntries.AsNoTracking()
            .OrderByDescending(e => e.Id)
            .Select(e => e.Hash)
            .FirstOrDefaultAsync(cancellationToken);

        var entry = AuditEntry.Create(
            Guid.CreateVersion7(),
            timeProvider.GetUtcNow(),
            ToDomainActorType(input.ActorType),
            input.ActorUserId,
            input.Action,
            input.SubjectType,
            input.SubjectId,
            input.IpAddress,
            input.UserAgent,
            input.BeforeJson,
            input.AfterJson,
            previousHash ?? AuditChainVerifier.GenesisPreviousHash
        );

        db.AuditEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        LogAppended(logger, entry.Id, entry.Action, entry.Hash);
    }

    private static DomainAuditActorType ToDomainActorType(BuildingBlocksAuditActorType actorType) =>
        actorType switch
        {
            BuildingBlocksAuditActorType.User => DomainAuditActorType.User,
            BuildingBlocksAuditActorType.Admin => DomainAuditActorType.Admin,
            BuildingBlocksAuditActorType.System => DomainAuditActorType.System,
            BuildingBlocksAuditActorType.Provider => DomainAuditActorType.Provider,
            _ => throw new ArgumentOutOfRangeException(nameof(actorType), actorType, "Unknown audit actor type."),
        };

    [LoggerMessage(Level = LogLevel.Debug, Message = "Appended audit entry {EntryId} ({Action}) hash {Hash}")]
    private static partial void LogAppended(ILogger logger, Guid entryId, string action, string hash);
}
