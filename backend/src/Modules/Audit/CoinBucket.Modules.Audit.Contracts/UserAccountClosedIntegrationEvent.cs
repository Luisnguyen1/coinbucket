using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Audit.Contracts;

/// <summary>
/// Published after a user closes their account (AUD-003). Consumers must anonymize (or delete where no
/// legal retention applies) every record they hold for <see cref="UserId"/>, replacing the id with
/// <see cref="AnonymousId"/> where references must survive. The audit trail itself is retained and only
/// pseudonymized via the audit schema's tombstone table.
/// </summary>
public sealed record UserAccountClosedIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid UserId,
    Guid AnonymousId,
    DateTimeOffset ClosedAt
) : IIntegrationEvent;
