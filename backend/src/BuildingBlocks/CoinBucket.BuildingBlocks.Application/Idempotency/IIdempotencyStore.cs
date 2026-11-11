namespace CoinBucket.BuildingBlocks.Application.Idempotency;

/// <summary>A stored idempotent request: in-flight until <see cref="StatusCode"/> is set.</summary>
/// <param name="Key">Raw <c>Idempotency-Key</c> header value.</param>
/// <param name="Method">HTTP method the key was scoped to.</param>
/// <param name="Path">Request path the key was scoped to.</param>
/// <param name="StatusCode">Response status once completed; null while in flight.</param>
/// <param name="ResponseJson">Serialized response body to replay; null for empty bodies.</param>
/// <param name="CreatedAt">When the in-flight marker was inserted (staleness detection).</param>
public sealed record IdempotencyRecord(
    string Key,
    string Method,
    string Path,
    int? StatusCode,
    string? ResponseJson,
    DateTimeOffset CreatedAt
)
{
    public bool IsCompleted => StatusCode is not null;
}

/// <summary>
/// Idempotency key store (LED-003): lets money-moving endpoints replay the original response when the
/// same client retries with the same <c>Idempotency-Key</c> header. Scoped by (method, path, key) so
/// the same key on different endpoints does not collide. The Postgres implementation lives in
/// BuildingBlocks.Infrastructure.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>The record for this scope+key, completed or in flight; null when unknown.</summary>
    Task<IdempotencyRecord?> FindAsync(string method, string path, string key, CancellationToken cancellationToken);

    /// <summary>Inserts the in-flight marker. False when a record already exists (duplicate or concurrent).</summary>
    Task<bool> TryBeginAsync(string method, string path, string key, CancellationToken cancellationToken);

    /// <summary>Stores the response to replay for later duplicates and marks the request completed.</summary>
    Task CompleteAsync(
        string method,
        string path,
        string key,
        int statusCode,
        string? responseJson,
        CancellationToken cancellationToken
    );

    /// <summary>Removes the in-flight marker (5xx or aborted execution) so a retry executes anew.</summary>
    Task AbandonAsync(string method, string path, string key, CancellationToken cancellationToken);
}
