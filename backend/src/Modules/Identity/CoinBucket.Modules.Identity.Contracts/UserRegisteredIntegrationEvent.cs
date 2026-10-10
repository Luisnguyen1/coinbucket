using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Identity.Contracts;

/// <summary>Published after a new account is created. Future consumers: Wallet (open balances), Notifications (welcome email).</summary>
public sealed record UserRegisteredIntegrationEvent(Guid Id, DateTimeOffset OccurredAt, Guid UserId, string Email)
    : IIntegrationEvent;
