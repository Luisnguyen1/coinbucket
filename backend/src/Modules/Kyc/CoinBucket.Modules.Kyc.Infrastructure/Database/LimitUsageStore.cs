using System.Data.Common;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Limits;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CoinBucket.Modules.Kyc.Infrastructure.Database;

/// <summary>
/// Atomic rolling-usage store (KYC-003). Parameterised SQL only. Consumption inserts the idempotency row
/// and bumps both period counters in one transaction; the cap check lives in the UPDATE's WHERE clause so
/// concurrent requests can never push usage past the cap.
/// </summary>
internal sealed class LimitUsageStore(KycDbContext db, TimeProvider timeProvider) : ILimitUsageStore
{
    private const string InsertConsumptionSql = """
        INSERT INTO kyc.limit_consumptions (reference_id, user_id, operation, amount_usd, consumed_at, released_at)
        VALUES (@reference, @user, @operation, @amount, @at, NULL)
        ON CONFLICT (reference_id) DO NOTHING
        """;

    private const string UpsertWithCapSql = """
        INSERT INTO kyc.limit_usages (user_id, operation, period, period_start, used_amount_usd)
        VALUES (@user, @operation, @period, @period_start, @amount)
        ON CONFLICT (user_id, operation, period, period_start)
        DO UPDATE SET used_amount_usd = kyc.limit_usages.used_amount_usd + EXCLUDED.used_amount_usd
        WHERE kyc.limit_usages.used_amount_usd + EXCLUDED.used_amount_usd <= @limit
        RETURNING used_amount_usd
        """;

    private const string UpsertUnlimitedSql = """
        INSERT INTO kyc.limit_usages (user_id, operation, period, period_start, used_amount_usd)
        VALUES (@user, @operation, @period, @period_start, @amount)
        ON CONFLICT (user_id, operation, period, period_start)
        DO UPDATE SET used_amount_usd = kyc.limit_usages.used_amount_usd + EXCLUDED.used_amount_usd
        RETURNING used_amount_usd
        """;

    private const string SelectConsumptionSql = """
        SELECT user_id, operation, amount_usd, consumed_at
        FROM kyc.limit_consumptions
        WHERE reference_id = @reference AND released_at IS NULL
        FOR UPDATE
        """;

    private const string ReleaseConsumptionSql = """
        UPDATE kyc.limit_consumptions SET released_at = @at WHERE reference_id = @reference
        """;

    private const string SubtractUsageSql = """
        UPDATE kyc.limit_usages
        SET used_amount_usd = GREATEST(used_amount_usd - @amount, 0)
        WHERE user_id = @user AND operation = @operation AND period = @period AND period_start = @period_start
        """;

    private static readonly LimitPeriod[] Periods = [LimitPeriod.Daily, LimitPeriod.Monthly];

    public async Task<LimitConsumeOutcome> ConsumeAsync(
        Guid userId,
        LimitOperation operation,
        decimal amountUsd,
        string referenceId,
        decimal? dailyLimit,
        decimal? monthlyLimit,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    )
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        var dbTransaction = transaction.GetDbTransaction();

        var inserted = await ExecuteAsync(
            connection,
            dbTransaction,
            InsertConsumptionSql,
            cancellationToken,
            ("@reference", referenceId),
            ("@user", userId),
            ("@operation", operation.ToString()),
            ("@amount", amountUsd),
            ("@at", now)
        );
        if (inserted == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return new LimitConsumeOutcome(LimitConsumeStatus.AlreadyConsumed);
        }

        foreach (var period in Periods)
        {
            var limit = period == LimitPeriod.Daily ? dailyLimit : monthlyLimit;
            if (limit is { } cap && amountUsd > cap)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new LimitConsumeOutcome(LimitConsumeStatus.LimitExceeded, period, cap);
            }

            var used = await ExecuteScalarDecimalAsync(
                connection,
                dbTransaction,
                limit is null ? UpsertUnlimitedSql : UpsertWithCapSql,
                cancellationToken,
                ("@user", userId),
                ("@operation", operation.ToString()),
                ("@period", period.ToString()),
                ("@period_start", PeriodStart(period, now)),
                ("@amount", amountUsd),
                ("@limit", limit ?? 0m)
            );

            if (limit is not null && used is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return new LimitConsumeOutcome(LimitConsumeStatus.LimitExceeded, period, limit);
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return new LimitConsumeOutcome(LimitConsumeStatus.Consumed);
    }

    public async Task ReleaseAsync(string referenceId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        var dbTransaction = transaction.GetDbTransaction();

        Guid userId;
        LimitOperation operation;
        decimal amount;
        DateTimeOffset consumedAt;

        await using (
            var command = CreateCommand(connection, dbTransaction, SelectConsumptionSql, ("@reference", referenceId))
        )
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                await transaction.CommitAsync(cancellationToken);
                return;
            }

            userId = reader.GetGuid(0);
            operation = Enum.Parse<LimitOperation>(reader.GetString(1));
            amount = reader.GetDecimal(2);
            consumedAt = reader.GetFieldValue<DateTimeOffset>(3);
        }

        await ExecuteAsync(
            connection,
            dbTransaction,
            ReleaseConsumptionSql,
            cancellationToken,
            ("@reference", referenceId),
            ("@at", timeProvider.GetUtcNow())
        );

        foreach (var period in Periods)
        {
            await ExecuteAsync(
                connection,
                dbTransaction,
                SubtractUsageSql,
                cancellationToken,
                ("@user", userId),
                ("@operation", operation.ToString()),
                ("@period", period.ToString()),
                ("@period_start", PeriodStart(period, consumedAt)),
                ("@amount", amount)
            );
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static DateOnly PeriodStart(LimitPeriod period, DateTimeOffset at)
    {
        var date = DateOnly.FromDateTime(at.UtcDateTime);
        return period == LimitPeriod.Monthly ? new DateOnly(date.Year, date.Month, 1) : date;
    }

    private static DbCommand CreateCommand(
        DbConnection connection,
        DbTransaction transaction,
        string sql,
        params (string Name, object? Value)[] parameters
    )
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;

        foreach (var (name, value) in parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name.TrimStart('@');
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }

        return command;
    }

    private static async Task<int> ExecuteAsync(
        DbConnection connection,
        DbTransaction transaction,
        string sql,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameters
    )
    {
        await using var command = CreateCommand(connection, transaction, sql, parameters);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<decimal?> ExecuteScalarDecimalAsync(
        DbConnection connection,
        DbTransaction transaction,
        string sql,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameters
    )
    {
        await using var command = CreateCommand(connection, transaction, sql, parameters);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : Convert.ToDecimal(value);
    }
}
