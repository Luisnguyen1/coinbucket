using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Market.Infrastructure.Database;

/// <summary>
/// Applies configurable TimescaleDB policies that cannot live in an EF migration because they depend on
/// runtime configuration (MKT-006): the raw-tick retention policy. Idempotent — safe to run on every leader
/// startup. Continuous aggregates and compression are created by the migration.
/// </summary>
internal sealed partial class TimescaleMaintenance(MarketDbContext db, ILogger<TimescaleMaintenance> logger)
{
    public async Task ApplyRetentionAsync(int rawTickRetentionDays, CancellationToken cancellationToken)
    {
        if (rawTickRetentionDays <= 0)
        {
            await db.Database.ExecuteSqlAsync(
                $"SELECT remove_retention_policy('market.price_ticks', if_exists => TRUE)",
                cancellationToken
            );
            LogRetentionDisabled(logger);
            return;
        }

        // Replacing the policy on every startup keeps the configured value authoritative (idempotent).
        // make_interval keeps the day count a real bind parameter; interpolating into `INTERVAL '.. days'`
        // would emit `INTERVAL '@p0 days'`, which Postgres cannot parse.
        await db.Database.ExecuteSqlAsync(
            $"SELECT remove_retention_policy('market.price_ticks', if_exists => TRUE)",
            cancellationToken
        );
        await db.Database.ExecuteSqlAsync(
            $"SELECT add_retention_policy('market.price_ticks', make_interval(days => {rawTickRetentionDays}), if_not_exists => TRUE)",
            cancellationToken
        );

        LogRetentionApplied(logger, rawTickRetentionDays);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applied raw tick retention of {Days} days")]
    private static partial void LogRetentionApplied(ILogger logger, int days);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Raw tick retention disabled (MarketData:Retention:RawTickRetentionDays=0)"
    )]
    private static partial void LogRetentionDisabled(ILogger logger);
}
