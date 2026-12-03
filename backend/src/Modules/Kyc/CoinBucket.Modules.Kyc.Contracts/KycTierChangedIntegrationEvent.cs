using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Kyc.Contracts;

/// <summary>Published when the granted tier changes, either up after approval or down after expiry (KYC-001/005).</summary>
public sealed record KycTierChangedIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid UserId,
    KycTier PreviousTier,
    KycTier NewTier,
    string Reason
) : IIntegrationEvent;
