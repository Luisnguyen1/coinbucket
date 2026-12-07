using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Kyc.Contracts;

/// <summary>
/// Published when a verification is approved, rejected, expired or otherwise changes status (KYC-001).
/// Consumers must be idempotent: retries and out-of-order deliveries are possible.
/// </summary>
public sealed record KycVerificationStatusChangedIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid UserId,
    Guid VerificationId,
    KycTier TargetTier,
    KycVerificationState Status
) : IIntegrationEvent;
