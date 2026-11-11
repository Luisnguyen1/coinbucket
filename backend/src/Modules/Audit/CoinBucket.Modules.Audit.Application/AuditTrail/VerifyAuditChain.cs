using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Audit.Application.Abstractions;
using CoinBucket.Modules.Audit.Domain.AuditTrail;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Audit.Application.AuditTrail;

public sealed record VerifyAuditChainQuery : IQuery<AuditChainVerificationDto>;

/// <summary>
/// Walks the whole chain in insertion order (Guid v7) and recomputes every hash (AUD-001). Streams
/// rows so memory stays flat with a long trail; verification is pure domain logic in
/// <see cref="AuditChainIncrementalVerifier"/>.
/// </summary>
internal sealed class VerifyAuditChainHandler(IAuditDbContext db)
    : IQueryHandler<VerifyAuditChainQuery, AuditChainVerificationDto>
{
    public async Task<Result<AuditChainVerificationDto>> Handle(
        VerifyAuditChainQuery query,
        CancellationToken cancellationToken
    )
    {
        var verifier = new AuditChainIncrementalVerifier();
        var count = 0;

        await foreach (
            var entry in db
                .AuditEntries.AsNoTracking()
                .OrderBy(e => e.Id)
                .AsAsyncEnumerable()
                .WithCancellation(cancellationToken)
        )
        {
            count++;
            if (verifier.VerifyNext(entry) is { IsValid: false } broken)
            {
                return ToDto(broken with { EntryCount = count });
            }
        }

        return ToDto(verifier.Finish(count));
    }

    private static AuditChainVerificationDto ToDto(AuditChainVerification verification) =>
        new(
            verification.IsValid,
            verification.HeadHash,
            verification.EntryCount,
            verification.FirstBrokenEntryId,
            verification.ExpectedHash,
            verification.ActualHash
        );
}

/// <summary>
/// Incremental variant of <see cref="AuditChainVerifier"/> for streaming: verify one entry at a time
/// while carrying only the running hash, instead of materializing the whole chain.
/// </summary>
internal sealed class AuditChainIncrementalVerifier
{
    private string _expectedPrevious = AuditChainVerifier.GenesisPreviousHash;
    private string? _headHash;

    public AuditChainVerification VerifyNext(AuditEntry entry)
    {
        if (entry.PreviousHash != _expectedPrevious)
        {
            return new AuditChainVerification(false, _headHash, 0, entry.Id, _expectedPrevious, entry.PreviousHash);
        }

        var computed = AuditChainVerifier.ComputeHash(entry.PreviousHash, entry);
        if (computed != entry.Hash)
        {
            return new AuditChainVerification(false, _headHash, 0, entry.Id, computed, entry.Hash);
        }

        _expectedPrevious = entry.Hash;
        _headHash = entry.Hash;
        return new AuditChainVerification(true, _headHash, 0, null, null, null);
    }

    public AuditChainVerification Finish(int entryCount) => new(true, _headHash, entryCount, null, null, null);
}
