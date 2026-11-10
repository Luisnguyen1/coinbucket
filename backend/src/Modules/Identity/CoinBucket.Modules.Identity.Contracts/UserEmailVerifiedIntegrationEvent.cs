using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Identity.Contracts;

/// <summary>Published after a user confirms ownership of their email address.</summary>
public sealed record UserEmailVerifiedIntegrationEvent(Guid Id, DateTimeOffset OccurredAt, Guid UserId)
    : IIntegrationEvent;
