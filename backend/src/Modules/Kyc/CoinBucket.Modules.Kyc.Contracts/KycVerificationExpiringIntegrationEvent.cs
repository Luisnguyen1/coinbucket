using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Kyc.Contracts;

namespace CoinBucket.Modules.Kyc.Contracts;

/// <summary>
/// Published when an approved verification is approaching expiry (KYC-005). Consumers (Notifications)
/// must be idempotent: the worker dedupes by reminder row, but deliveries may still be retried.
/// </summary>
public sealed record KycVerificationExpiringIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid UserId,
    Guid VerificationId,
    KycTier Tier,
    DateTimeOffset ExpiresAt,
    int DaysLeft
) : IIntegrationEvent;
