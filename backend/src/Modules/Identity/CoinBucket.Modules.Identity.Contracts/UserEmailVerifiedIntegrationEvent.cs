using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Identity.Contracts;

/// <summary>
/// Published when an account's email address becomes verified (ACC-003). Consumers: Kyc marks the
/// applicant's email as verified so Tier 1 can be requested.
/// </summary>
public sealed record UserEmailVerifiedIntegrationEvent(Guid Id, DateTimeOffset OccurredAt, Guid UserId)
    : IIntegrationEvent;
