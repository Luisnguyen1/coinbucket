namespace CoinBucket.Modules.Notifications.Application.Templates.Models;

public sealed record NewDeviceLoginEmailModel(
    string? DisplayName,
    string? DeviceName,
    string? IpAddressMasked,
    string? Country,
    string? City,
    string? NotMeUrl,
    string? AntiPhishingCode
);
