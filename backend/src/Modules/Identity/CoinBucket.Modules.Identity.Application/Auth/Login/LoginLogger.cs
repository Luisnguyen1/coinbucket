using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Auth.Login;

/// <summary>Security audit log events for the sign-in flow. No PII beyond user id and remote IP.</summary>
internal static partial class LoginLogger
{
    [LoggerMessage(
        EventId = 1101,
        Level = LogLevel.Warning,
        Message = "Account locked out after repeated failed sign-in attempts (UserId = {UserId}, RemoteIp = {RemoteIp})"
    )]
    public static partial void AccountLockedOut(this ILogger logger, Guid userId, string? remoteIp);
}
