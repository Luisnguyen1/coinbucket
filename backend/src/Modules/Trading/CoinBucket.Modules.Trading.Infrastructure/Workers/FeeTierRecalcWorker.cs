using CoinBucket.Modules.Trading.Domain.Fees;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using CoinBucket.Modules.Trading.Infrastructure.Locking;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Trading.Infrastructure.Workers;

/// <summary>
/// Recomputes every trader's fee tier daily (TRD-008): 30-day traded volume per user (quote value of fills
/// where they were maker or taker, in USD — quote is USDT ≈ USD) is matched against the tier thresholds and
/// upserted into <c>trading.user_fee_tiers</c>. Leader-gated; settlement reads tier 0 for users without a row.
/// </summary>
internal sealed partial class FeeTierRecalcWorker(
    IDbContextFactory<TradingDbContext> dbFactory,
    IConnectionMultiplexer redis,
    IOptions<TradingEngineOptions> options,
    ILogger<FeeTierRecalcWorker> logger
) : BackgroundService
{
    private const string LockKey = "coinbucket:trading:fee-tier-recalc";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalSeconds = options.Value.FeeTierRecalcIntervalSeconds;
        if (intervalSeconds <= 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Min(intervalSeconds, 3_600)));
        var sinceRun = intervalSeconds; // run on the first tick, then once per interval
        do
        {
            try
            {
                sinceRun += Math.Min(intervalSeconds, 3_600);
                if (sinceRun < intervalSeconds)
                {
                    continue;
                }

                var handle = await TradingLeaderLock.TryAcquireAsync(
                    redis.GetDatabase(),
                    LockKey,
                    TimeSpan.FromMinutes(10),
                    stoppingToken
                );
                if (handle is null)
                {
                    continue;
                }

                await using (handle)
                {
                    sinceRun = 0;
                    await RecalculateAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogRecalcFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RecalculateAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var from = now.AddDays(-30);

        // Volume per user as the union of their maker and taker fills (quote notional).
        // Làm tròn 18 chữ số thập phân: numeric(38,18) × numeric(38,18) cho ra scale 36,
        // vượt quá giới hạn decimal của .NET khi đọc kết quả.
        var makerRows = await db
            .TradeExecutions.AsNoTracking()
            .Where(t => t.ExecutedAt >= from)
            .GroupBy(t => t.MakerUserId)
            .Select(g => new { UserId = g.Key, Volume = g.Sum(t => Math.Round(t.Price * t.Quantity, 18)) })
            .ToListAsync(ct);
        var takerRows = await db
            .TradeExecutions.AsNoTracking()
            .Where(t => t.ExecutedAt >= from)
            .GroupBy(t => t.TakerUserId)
            .Select(g => new { UserId = g.Key, Volume = g.Sum(t => Math.Round(t.Price * t.Quantity, 18)) })
            .ToListAsync(ct);

        var volumes = makerRows
            .Concat(takerRows)
            .GroupBy(r => r.UserId)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Volume));

        var thresholds = await db
            .FeeTiers.AsNoTracking()
            .OrderByDescending(t => t.VolumeThresholdUsd)
            .Select(t => new { t.Tier, t.VolumeThresholdUsd })
            .ToListAsync(ct);

        var assigned = await db.UserFeeTiers.ToDictionaryAsync(u => u.UserId, ct);
        foreach (var (userId, volume) in volumes)
        {
            var tier = thresholds.First(t => volume >= t.VolumeThresholdUsd).Tier;
            if (assigned.TryGetValue(userId, out var existing))
            {
                if (existing.Tier != tier || existing.Volume30dUsd != volume)
                {
                    existing.Update(tier, volume, now);
                }
            }
            else
            {
                db.UserFeeTiers.Add(UserFeeTier.Create(userId, tier, volume, now));
            }
        }

        var updated = await db.SaveChangesAsync(ct);
        if (updated > 0)
        {
            LogTiersUpdated(logger, updated);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Fee tier recomputation failed; retrying on next tick")]
    private static partial void LogRecalcFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Fee tiers updated for {UserCount} user(s)")]
    private static partial void LogTiersUpdated(ILogger logger, int userCount);
}
