using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Auth.Logout;

public sealed record LogoutCommand(string? RefreshToken) : ICommand;

internal sealed class LogoutHandler(
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
    IUserSessionRepository userSessions,
    ISessionRevocationList revocationList,
    TimeProvider timeProvider
) : ICommandHandler<LogoutCommand>
{
    public async Task<Result> Handle(LogoutCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return Result.Success();
        }

        var token = await refreshTokens.GetByHashAsync(
            tokenService.HashRefreshToken(command.RefreshToken),
            cancellationToken
        );

        if (token is not null)
        {
            var now = timeProvider.GetUtcNow();
            token.Revoke(now);

            var session = await userSessions.GetAsync(token.SessionId, cancellationToken);
            session?.Revoke(now, RevokedReason.Logout);

            await refreshTokens.SaveChangesAsync(cancellationToken);
            await revocationList.RevokeAsync(token.SessionId, cancellationToken);
        }

        return Result.Success();
    }
}
