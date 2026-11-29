using System.Net;
using System.Security.Cryptography;
using System.Text;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Security;

public sealed record LoginAuditContext(
    string Email,
    string? IpAddress,
    string? UserAgent,
    string? Country,
    string? City,
    Guid? SessionId
);

public interface ILoginAuditor
{
    Task RecordFailureAsync(
        Guid? userId,
        string email,
        LoginAuditContext context,
        string method,
        string failureReason,
        CancellationToken cancellationToken
    );

    Task RecordSuccessAsync(User user, LoginAuditContext context, string method, CancellationToken cancellationToken);
}

public sealed class LoginAuditor(
    ILoginAttemptRepository loginAttempts,
    IKnownDeviceRepository knownDevices,
    IEventBus eventBus,
    INotMeService notMeService,
    TimeProvider timeProvider
) : ILoginAuditor
{
    public async Task RecordFailureAsync(
        Guid? userId,
        string email,
        LoginAuditContext context,
        string method,
        string failureReason,
        CancellationToken cancellationToken
    )
    {
        var now = timeProvider.GetUtcNow();
        var deviceName = UserAgentInfo.Parse(context.UserAgent).DeviceName;
        loginAttempts.Add(
            LoginAttempt.Create(
                userId,
                email,
                succeeded: false,
                failureReason: failureReason,
                method: method,
                ipAddress: context.IpAddress,
                userAgent: context.UserAgent,
                deviceName: deviceName,
                country: context.Country,
                city: context.City,
                sessionId: context.SessionId,
                occurredAt: now
            )
        );
        await loginAttempts.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordSuccessAsync(
        User user,
        LoginAuditContext context,
        string method,
        CancellationToken cancellationToken
    )
    {
        var now = timeProvider.GetUtcNow();
        var info = UserAgentInfo.Parse(context.UserAgent);
        var deviceName = info.DeviceName;
        var deviceHash = KnownDevice.ComputeHash(info.Browser, info.Os, DeviceTypeName(info), context.Country ?? "unknown");

        var hasAny = await knownDevices.HasAnyForUserAsync(user.Id, cancellationToken);
        var known = await knownDevices.GetAsync(user.Id, deviceHash, cancellationToken);
        var isNewDevice = hasAny && known is null;

        if (known is null)
        {
            knownDevices.Add(KnownDevice.Create(user.Id, deviceHash, now));
        }
        else
        {
            known.Touch(now);
        }

        loginAttempts.Add(
            LoginAttempt.Create(
                user.Id,
                user.Email ?? context.Email,
                succeeded: true,
                failureReason: null,
                method: method,
                ipAddress: context.IpAddress,
                userAgent: context.UserAgent,
                deviceName: deviceName,
                country: context.Country,
                city: context.City,
                sessionId: context.SessionId,
                occurredAt: now
            )
        );
        await knownDevices.SaveChangesAsync(cancellationToken);

        if (!isNewDevice || context.SessionId is null || string.IsNullOrWhiteSpace(user.Email))
        {
            return;
        }

        var notMeUrl = notMeService.CreateToken(user.Id, context.SessionId.Value);
        await eventBus.PublishAsync(
            new NewDeviceLoginIntegrationEvent(
                Guid.CreateVersion7(),
                now,
                user.Id,
                user.Email,
                user.DisplayName,
                deviceName,
                MaskIp(context.IpAddress),
                context.Country,
                context.City,
                notMeUrl
            ),
            cancellationToken
        );
    }

    private static string DeviceTypeName(UserAgentInfo info)
    {
        var device = info.DeviceName.ToLowerInvariant();
        if (device.Contains("iphone") || device.Contains("android"))
        {
            return "mobile";
        }

        if (device.Contains("ipad") || device.Contains("tablet"))
        {
            return "tablet";
        }

        if (device.Contains("unknown"))
        {
            return "unknown";
        }

        return "desktop";
    }

    private static string? MaskIp(string? ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
        {
            return null;
        }

        if (IPAddress.TryParse(ip, out var parsed))
        {
            var bytes = parsed.GetAddressBytes();
            if (bytes.Length == 4)
            {
                bytes[3] = 0;
                return new IPAddress(bytes).ToString();
            }

            if (bytes.Length == 16)
            {
                for (var i = 8; i < 16; i++)
                {
                    bytes[i] = 0;
                }

                return new IPAddress(bytes).ToString();
            }
        }

        return ip;
    }
}
