using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.PublicApi.Application.ListenKeys;

/// <summary>Persistence of listen keys (API-002): hashed key → user id, each with a sliding TTL.</summary>
public interface IListenKeyStore
{
    /// <summary>Stores a new key hash with the given time-to-live.</summary>
    Task SaveAsync(string keyHash, Guid userId, TimeSpan timeToLive, CancellationToken cancellationToken = default);

    /// <summary>Slides the key's TTL forward; false when the key does not exist (expired or revoked).</summary>
    Task<bool> ExtendAsync(string keyHash, TimeSpan timeToLive, CancellationToken cancellationToken = default);

    /// <summary>Removes the key; false when it did not exist.</summary>
    Task<bool> RemoveAsync(string keyHash, CancellationToken cancellationToken = default);
}

/// <summary>Issue/keepalive/revoke operations of the listen-key lifecycle (API-002).</summary>
public interface IListenKeyService
{
    /// <summary>Issues a new listen key for the user. The raw key is shown once, exactly like an API key secret.</summary>
    Task<Result<string>> IssueAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Extends the key's sliding expiry (keepalive). Fails with PublicApi.ListenKeyNotFound when unknown.</summary>
    Task<Result> ExtendAsync(string? listenKey, CancellationToken cancellationToken = default);

    /// <summary>Revokes the key immediately.</summary>
    Task<Result> RevokeAsync(string? listenKey, CancellationToken cancellationToken = default);
}

/// <summary>
/// Issue/keepalive/revoke lifecycle of user-data stream listen keys (API-002), Binance-convention:
/// POST creates a key bound to the API key's user with a 24-hour sliding expiry; PUT keeps it alive;
/// DELETE invalidates it. Only the SHA-256 of the key is persisted. The re-broadcast of user events over
/// a listen-key-authenticated stream is deferred (see docs/public-api.md roadmap) — this service is the
/// lifecycle the REST surface needs.
/// </summary>
public sealed class ListenKeyService(IListenKeyStore store) : IListenKeyService
{
    /// <summary>Sliding validity of a listen key; Binance uses 60 minutes, exchanges with a lighter load can afford a day.</summary>
    public static readonly TimeSpan TimeToLive = TimeSpan.FromHours(24);

    private const string Prefix = "cbk_listen_";

    /// <summary>Issues a new listen key for the user. The raw key is shown once, exactly like an API key secret.</summary>
    public async Task<Result<string>> IssueAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var key =
            Prefix
            + Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        await store.SaveAsync(Hash(key), userId, TimeToLive, cancellationToken);
        return Result.Success(key);
    }

    /// <summary>Extends the key's sliding expiry (keepalive). Fails with PublicApi.ListenKeyNotFound when unknown.</summary>
    public async Task<Result> ExtendAsync(string? listenKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(listenKey))
        {
            return PublicApiErrors.MissingParameter("listenKey");
        }

        return await store.ExtendAsync(Hash(listenKey), TimeToLive, cancellationToken)
            ? Result.Success()
            : PublicApiErrors.ListenKeyNotFound();
    }

    /// <summary>Revokes the key immediately.</summary>
    public async Task<Result> RevokeAsync(string? listenKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(listenKey))
        {
            return PublicApiErrors.MissingParameter("listenKey");
        }

        return await store.RemoveAsync(Hash(listenKey), cancellationToken)
            ? Result.Success()
            : PublicApiErrors.ListenKeyNotFound();
    }

    /// <summary>Keys are stored hashed so a Redis dump alone cannot be replayed against the stream.</summary>
    public static string Hash(string listenKey) =>
        Convert
            .ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(listenKey)))
            .ToLowerInvariant();
}
