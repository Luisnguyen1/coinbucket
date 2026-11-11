using System.Linq.Expressions;
using CoinBucket.Modules.Audit.Domain.AuditTrail;

namespace CoinBucket.Modules.Audit.Application.AuditTrail;

/// <summary>Read model of one audit entry (shared by search, CSV export and the user data export).</summary>
public sealed record AuditEntryDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string ActorType,
    Guid? ActorUserId,
    string Action,
    string? SubjectType,
    Guid? SubjectId,
    string? IpAddress,
    string? UserAgent,
    string? BeforeJson,
    string? AfterJson,
    string PreviousHash,
    string Hash
)
{
    public static readonly Expression<Func<AuditEntry, AuditEntryDto>> Projection = e =>
        new(
            e.Id,
            e.OccurredAt,
            e.ActorType.ToString().ToLowerInvariant(),
            e.ActorUserId,
            e.Action,
            e.SubjectType,
            e.SubjectId,
            e.IpAddress,
            e.UserAgent,
            e.BeforeJson,
            e.AfterJson,
            e.PreviousHash,
            e.Hash
        );
}

/// <summary>Result of <c>GET /api/audit/verify</c>: head hash plus chain integrity.</summary>
public sealed record AuditChainVerificationDto(
    bool IsValid,
    string? HeadHash,
    int EntryCount,
    Guid? FirstBrokenEntryId,
    string? ExpectedHash,
    string? ActualHash
);

/// <summary>Filters shared by the audit search and CSV export endpoints (AUD-001/AUD-002).</summary>
public sealed record AuditEntryFilter(
    Guid? ActorUserId = null,
    string? SubjectType = null,
    Guid? SubjectId = null,
    string? ActionPrefix = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null
);
