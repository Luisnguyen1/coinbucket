namespace CoinBucket.BuildingBlocks.Application.Abstractions;

/// <summary>Who performed an audited action. Values map 1:1 to Audit module storage.</summary>
public enum AuditActorType
{
    /// <summary>An end user acting on their own account.</summary>
    User = 0,

    /// <summary>A staff member acting through an admin endpoint.</summary>
    Admin = 1,

    /// <summary>A background worker or other automated process.</summary>
    System = 2,

    /// <summary>An external KYC/payment provider reporting a result.</summary>
    Provider = 3,
}

/// <summary>
/// Input for one audit entry. <see cref="BeforeJson"/>/<see cref="AfterJson"/> are opaque JSON documents
/// serialized by the caller; the Audit module hashes the exact stored bytes.
/// </summary>
public sealed record AuditEntryInput(
    string Action,
    AuditActorType ActorType,
    Guid? ActorUserId,
    string? SubjectType,
    Guid? SubjectId,
    string? IpAddress,
    string? UserAgent,
    string? BeforeJson,
    string? AfterJson
);

/// <summary>
/// Append-only audit trail shared by all modules (AUD-001). Implemented by the Audit module's
/// Infrastructure project and registered by <c>AuditModule</c>; every entry is hash-chained to the
/// previous one, making silent edits detectable via <c>GET /api/audit/verify</c>.
///
/// Implementations must be safe to call from any module's handler. Expected failure modes (invalid
/// action name, malformed before/after JSON) are thrown as exceptions because a broken audit write is
/// an infrastructure fault, not a business outcome.
/// </summary>
public interface IAuditLog
{
    /// <summary>
    /// Appends one entry to the audit chain. <paramref name="entry.Action"/> should follow the
    /// "<c>Module.Event</c>" convention (e.g. "<c>Identity.LoginLocked</c>", "<c>Kyc.ReviewDecided</c>").
    /// </summary>
    Task AppendAsync(AuditEntryInput entry, CancellationToken cancellationToken = default);
}
