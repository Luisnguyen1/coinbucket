using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Auth.Sessions;

/// <summary>One active refresh-token session as shown in the sessions screen (SEC-002).</summary>
public sealed record SessionDto(
    Guid Id,
    string? DeviceName,
    string? Browser,
    string? Os,
    string? Ip,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastUsedAt,
    DateTimeOffset ExpiresAt,
    bool IsCurrent
);

/// <summary>
/// Lists the user's active sessions. The refresh-token cookie (when present) identifies which row is
/// the current session so the frontend can badge it.
/// </summary>
public sealed record GetSessionsQuery(Guid UserId, string? CurrentRefreshToken = null)
    : IQuery<IReadOnlyList<SessionDto>>;

internal sealed class GetSessionsHandler(ITokenService tokenService, IRefreshTokenRepository refreshTokens)
    : IQueryHandler<GetSessionsQuery, IReadOnlyList<SessionDto>>
{
    public async Task<Result<IReadOnlyList<SessionDto>>> Handle(
        GetSessionsQuery query,
        CancellationToken cancellationToken
    )
    {
        var currentHash = string.IsNullOrWhiteSpace(query.CurrentRefreshToken)
            ? null
            : tokenService.HashRefreshToken(query.CurrentRefreshToken);

        var active = await refreshTokens.GetActiveForUserAsync(query.UserId, cancellationToken);

        return active
            .Select(t => new SessionDto(
                t.Id,
                t.DeviceName,
                t.Browser,
                t.Os,
                t.IpAddress,
                t.CreatedAt,
                t.CreatedAt, // tokens rotate on every refresh; creation of the newest token is the last use
                t.ExpiresAt,
                currentHash is not null && t.TokenHash == currentHash
            ))
            .OrderByDescending(s => s.IsCurrent)
            .ThenByDescending(s => s.LastUsedAt)
            .ToList();
    }
}

/// <summary>Revokes a single session. The caller may revoke their own current session.</summary>
public sealed record RevokeSessionCommand(Guid UserId, Guid SessionId, string? CurrentRefreshToken = null)
    : ICommand<RevokeSessionOutcome>;

public sealed record RevokeSessionOutcome(bool WasCurrent);

internal sealed class RevokeSessionHandler(
    IRefreshTokenRepository refreshTokens,
    IUserSessionRepository userSessions,
    ITokenService tokenService,
    TimeProvider timeProvider
) : ICommandHandler<RevokeSessionCommand, RevokeSessionOutcome>
{
    public async Task<Result<RevokeSessionOutcome>> Handle(
        RevokeSessionCommand command,
        CancellationToken cancellationToken
    )
    {
        var token = await refreshTokens.GetByIdAsync(command.SessionId, cancellationToken);
        if (token is null || token.UserId != command.UserId)
        {
            return IdentityErrors.SessionNotFound;
        }

        var currentHash = string.IsNullOrWhiteSpace(command.CurrentRefreshToken)
            ? null
            : tokenService.HashRefreshToken(command.CurrentRefreshToken);
        var wasCurrent = currentHash is not null && token.TokenHash == currentHash;

        var now = timeProvider.GetUtcNow();
        token.Revoke(now);

        var session = await userSessions.GetAsync(token.SessionId, cancellationToken);
        session?.Revoke(now, RevokedReason.UserRevoked);

        await refreshTokens.SaveChangesAsync(cancellationToken);

        return new RevokeSessionOutcome(wasCurrent);
    }
}

/// <summary>"Log out everywhere" (SEC-002): revokes every session of the user, including the current one.</summary>
public sealed record RevokeAllSessionsCommand(Guid UserId) : ICommand;

internal sealed class RevokeAllSessionsHandler(IRefreshTokenRepository refreshTokens, TimeProvider timeProvider)
    : ICommandHandler<RevokeAllSessionsCommand>
{
    public async Task<Result> Handle(RevokeAllSessionsCommand command, CancellationToken cancellationToken)
    {
        await refreshTokens.RevokeAllForUserAsync(
            command.UserId,
            timeProvider.GetUtcNow(),
            RevokedReason.UserRevoked,
            cancellationToken
        );
        await refreshTokens.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
