using CoinBucket.BuildingBlocks.Application.Idempotency;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace CoinBucket.BuildingBlocks.Infrastructure.Idempotency;

/// <summary>
/// PostgreSQL-backed <see cref="IIdempotencyStore"/> (LED-003). Rows live in the shared
/// <c>idempotency.idempotency_keys</c> table keyed by (method, path, key); the table is created lazily
/// (CREATE IF NOT EXISTS) because BuildingBlocks owns no migration context — modules migrate, shared
/// infrastructure self-installs. Concurrent duplicates: the primary key makes the second insert a
/// no-op (ON CONFLICT DO NOTHING), so the caller (the endpoint filter) waits for the winner and
/// replays its stored response.
/// </summary>
internal sealed class IdempotencyKeyService(IConfiguration configuration, TimeProvider timeProvider) : IIdempotencyStore
{
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private volatile bool _initialized;

    private string ConnectionString =>
        configuration.GetConnectionString("Database")
        ?? throw new InvalidOperationException("Connection string 'Database' is missing.");

    public async Task<IdempotencyRecord?> FindAsync(
        string method,
        string path,
        string key,
        CancellationToken cancellationToken
    )
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT status_code, response_json, created_at
            FROM idempotency.idempotency_keys
            WHERE method = @method AND path = @path AND key = @key
            """;
        command.Parameters.AddWithValue("method", method);
        command.Parameters.AddWithValue("path", path);
        command.Parameters.AddWithValue("key", key);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new IdempotencyRecord(
            key,
            method,
            path,
            reader.IsDBNull(0) ? null : reader.GetInt32(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.GetFieldValue<DateTimeOffset>(2)
        );
    }

    public async Task<bool> TryBeginAsync(string method, string path, string key, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO idempotency.idempotency_keys (method, path, key, created_at)
            VALUES (@method, @path, @key, @now)
            ON CONFLICT (method, path, key) DO NOTHING
            """;
        command.Parameters.AddWithValue("method", method);
        command.Parameters.AddWithValue("path", path);
        command.Parameters.AddWithValue("key", key);
        command.Parameters.AddWithValue("now", timeProvider.GetUtcNow());

        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task CompleteAsync(
        string method,
        string path,
        string key,
        int statusCode,
        string? responseJson,
        CancellationToken cancellationToken
    )
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE idempotency.idempotency_keys
            SET status_code = @status_code, response_json = @response_json
            WHERE method = @method AND path = @path AND key = @key
            """;
        command.Parameters.AddWithValue("method", method);
        command.Parameters.AddWithValue("path", path);
        command.Parameters.AddWithValue("key", key);
        command.Parameters.AddWithValue("status_code", statusCode);
        command.Parameters.AddWithValue("response_json", (object?)responseJson ?? DBNull.Value);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task AbandonAsync(string method, string path, string key, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM idempotency.idempotency_keys
            WHERE method = @method AND path = @path AND key = @key AND status_code IS NULL
            """;
        command.Parameters.AddWithValue("method", method);
        command.Parameters.AddWithValue("path", path);
        command.Parameters.AddWithValue("key", key);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        if (!_initialized)
        {
            await _initGate.WaitAsync(cancellationToken);
            try
            {
                if (!_initialized)
                {
                    await EnsureTableAsync(cancellationToken);
                    _initialized = true;
                }
            }
            finally
            {
                _initGate.Release();
            }
        }

        var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private async Task EnsureTableAsync(CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE SCHEMA IF NOT EXISTS idempotency;
            CREATE TABLE IF NOT EXISTS idempotency.idempotency_keys (
                method        text        NOT NULL,
                path          text        NOT NULL,
                key           text        NOT NULL,
                status_code   integer     NULL,
                response_json text        NULL,
                created_at    timestamptz NOT NULL DEFAULT now(),
                PRIMARY KEY (method, path, key)
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
