using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;

namespace CoinBucket.Modules.Identity.Application.Auth.Logout;

public sealed record LogoutCommand(string? RefreshToken) : ICommand;

internal sealed class LogoutHandler(
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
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
            token.Revoke(timeProvider.GetUtcNow());
            await refreshTokens.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
