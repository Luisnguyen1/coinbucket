using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.Refresh;

public sealed record RefreshSessionCommand(string RefreshToken) : ICommand<AuthResult>;

internal sealed class RefreshSessionHandler(
    UserManager<User> userManager,
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
    ISessionRevocationList revocationList,
    AuthSessionFactory sessions,
    TimeProvider timeProvider
) : ICommandHandler<RefreshSessionCommand, AuthResult>
{
    public async Task<Result<AuthResult>> Handle(RefreshSessionCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var now = timeProvider.GetUtcNow();
        var current = await refreshTokens.GetByHashAsync(
            tokenService.HashRefreshToken(command.RefreshToken),
            cancellationToken
        );

        if (current is null)
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        if (current.IsRevoked)
        {
            // Replaying a ROTATED token means the token was stolen: kill every session of this user.
            // A token revoked explicitly (logout, device management, password reset) is not theft —
            // the client that still holds it simply gets a 401 without a family-wide kill.
            if (current.ReplacedByTokenId is not null)
            {
                var revokedSessionIds = await refreshTokens.RevokeAllForUserAsync(
                    current.UserId,
                    now,
                    RevokedReason.TokenReuse,
                    null,
                    cancellationToken
                );
                await refreshTokens.SaveChangesAsync(cancellationToken);
                await revocationList.RevokeManyAsync(revokedSessionIds, cancellationToken);
            }

            return IdentityErrors.InvalidRefreshToken;
        }

        if (!current.IsActive(now))
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        var user = await userManager.FindByIdAsync(current.UserId.ToString());
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            return IdentityErrors.InvalidRefreshToken;
        }

        // Rotation: the replacement inherits the device metadata captured at sign-in, so the session
        // keeps its identity in the sessions list (SEC-002).
        var device = new DeviceMetadata(
            current.DeviceName,
            current.Browser,
            current.Os,
            current.IpAddress,
            current.UserAgentFingerprint
        );
        var (result, replacement) = await sessions.Create(user, device, current.SessionId, null, cancellationToken);
        current.Revoke(now, replacement.Id);
        await refreshTokens.SaveChangesAsync(cancellationToken);

        return result;
    }
}
