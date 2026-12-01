using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Auth.Sessions;

/// <summary>One active sign-in session as shown in the account sessions screen (SEC-002).</summary>
public sealed record SessionDto(
    Guid Id,
    string? DeviceName,
    DeviceType DeviceType,
    string? IpAddress,
    string? Country,
    string? City,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastSeenAt,
    bool IsCurrent
);

/// <summary>
/// Lists the user's active sessions: not revoked and still holding at least one valid refresh token.
/// <paramref name="CurrentSessionId"/> comes from the access token's <c>sid</c> claim and marks the row
/// belonging to the caller.
/// </summary>
public sealed record GetSessionsQuery(Guid UserId, Guid? CurrentSessionId = null) : IQuery<IReadOnlyList<SessionDto>>;

internal sealed class GetSessionsHandler(IUserSessionRepository userSessions)
    : IQueryHandler<GetSessionsQuery, IReadOnlyList<SessionDto>>
{
    public async Task<Result<IReadOnlyList<SessionDto>>> Handle(
        GetSessionsQuery query,
        CancellationToken cancellationToken
    )
    {
        var active = await userSessions.GetActiveForUserAsync(query.UserId, cancellationToken);

        return active
            .Select(s => new SessionDto(
                s.Id,
                s.DeviceName,
                s.DeviceType,
                s.IpAddress,
                s.Country,
                s.City,
                s.CreatedAt,
                s.LastSeenAt,
                query.CurrentSessionId == s.Id
            ))
            .OrderByDescending(s => s.IsCurrent)
            .ThenByDescending(s => s.LastSeenAt)
            .ToList();
    }
}

/// <summary>Revokes one of the caller's sessions. Revoking the current session also signs this client out.</summary>
public sealed record RevokeSessionCommand(Guid UserId, Guid SessionId) : ICommand;

internal sealed class RevokeSessionHandler(
    IRefreshTokenRepository refreshTokens,
    IUserSessionRepository userSessions,
    ISessionRevocationList revocationList,
    SecurityEventPublisher security,
    TimeProvider timeProvider
) : ICommandHandler<RevokeSessionCommand>
{
    public async Task<Result> Handle(RevokeSessionCommand command, CancellationToken cancellationToken)
    {
        var session = await userSessions.GetForUserAsync(command.SessionId, command.UserId, cancellationToken);
        if (session is null)
        {
            return IdentityErrors.SessionNotFound;
        }

        var now = timeProvider.GetUtcNow();
        session.Revoke(now, RevokedReason.UserRevoked);
        await refreshTokens.RevokeForSessionAsync(session.Id, now, cancellationToken);

        // Both repositories share the module DbContext: one SaveChanges covers the session and its tokens.
        await refreshTokens.SaveChangesAsync(cancellationToken);

        // The Redis entry makes the already-issued access token unusable immediately.
        await revocationList.RevokeAsync(session.Id, cancellationToken);
        await security.PublishAsync(
            command.UserId,
            SecurityActions.SessionRevoked,
            null,
            new Dictionary<string, string> { ["sessionId"] = session.Id.ToString() },
            cancellationToken
        );

        return Result.Success();
    }
}

/// <summary>
/// "Log out everywhere" (SEC-002). Revokes every session except the caller's when
/// <paramref name="IncludeCurrent"/> is false.
/// </summary>
public sealed record RevokeAllSessionsCommand(Guid UserId, Guid? CurrentSessionId, bool IncludeCurrent) : ICommand;

internal sealed class RevokeAllSessionsHandler(
    IRefreshTokenRepository refreshTokens,
    ISessionRevocationList revocationList,
    SecurityEventPublisher security,
    TimeProvider timeProvider
) : ICommandHandler<RevokeAllSessionsCommand>
{
    public async Task<Result> Handle(RevokeAllSessionsCommand command, CancellationToken cancellationToken)
    {
        var revokedSessionIds = await refreshTokens.RevokeAllForUserAsync(
            command.UserId,
            timeProvider.GetUtcNow(),
            RevokedReason.RevokeAll,
            command.IncludeCurrent ? null : command.CurrentSessionId,
            cancellationToken
        );
        await refreshTokens.SaveChangesAsync(cancellationToken);

        await revocationList.RevokeManyAsync(revokedSessionIds, cancellationToken);
        await security.PublishAsync(
            command.UserId,
            SecurityActions.SessionRevokedAll,
            null,
            new Dictionary<string, string> { ["count"] = revokedSessionIds.Count.ToString() },
            cancellationToken
        );

        return Result.Success();
    }
}
