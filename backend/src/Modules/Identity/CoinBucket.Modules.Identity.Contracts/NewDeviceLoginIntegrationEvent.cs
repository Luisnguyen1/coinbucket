using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Identity.Contracts;

public sealed record NewDeviceLoginIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid UserId,
    string Email,
    string DisplayName,
    string? DeviceName,
    string? IpAddressMasked,
    string? Country,
    string? City,
    string NotMeUrl
) : IIntegrationEvent;
