using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Infrastructure.Authentication;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// Redis denylist for revoked sessions (SEC-002). One key per session, with a TTL long enough to
/// outlive any access token issued before the revocation, so the list never grows without bound.
/// </summary>
internal sealed class RedisSessionRevocationList(IConnectionMultiplexer redis, IOptions<JwtOptions> jwtOptions)
    : ISessionRevocationList
{
    private const string Prefix = "coinbucket:revoked-session:";

    private readonly TimeSpan _ttl = TimeSpan.FromMinutes(jwtOptions.Value.AccessTokenMinutes * 60 + 60);

    public Task RevokeAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        redis.GetDatabase().StringSetAsync(Key(sessionId), "1", _ttl);

    public Task RevokeManyAsync(IEnumerable<Guid> sessionIds, CancellationToken cancellationToken = default) =>
        Task.WhenAll(sessionIds.Select(id => RevokeAsync(id, cancellationToken)));

    public Task<bool> IsRevokedAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        redis.GetDatabase().KeyExistsAsync(Key(sessionId));

    private static RedisKey Key(Guid sessionId) => $"{Prefix}{sessionId}";
}
