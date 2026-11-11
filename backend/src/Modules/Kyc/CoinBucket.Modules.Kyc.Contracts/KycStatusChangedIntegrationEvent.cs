using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Kyc.Contracts;

/// <summary>
/// Published after every KYC status transition (KYC-001). Consumers: Notifications (user email/in-app),
/// Identity (account level). <see cref="Status"/> is the lowercase API form ("pending", "in_review",
/// "approved", "rejected", "expired").
/// </summary>
public sealed record KycStatusChangedIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid UserId,
    int Tier,
    string Status,
    string? Reason
) : IIntegrationEvent;
