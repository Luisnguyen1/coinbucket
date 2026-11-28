using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain.Orders;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Trading.Application.Ops;

/// <summary>Tổng quan vận hành sàn (ADX-002): một lần đọc cho toàn bộ dashboard.</summary>
public sealed record GetExchangeOpsOverviewQuery : IQuery<ExchangeOpsOverviewDto>;

/// <summary>Số liệu engine của một cặp, chép từ bộ đếm in-memory.</summary>
public sealed record EngineOpsStatsDto(
    bool Available,
    bool Recovering,
    long LastSequence,
    long LastSnapshotSequence,
    int QueueDepth,
    double CommandLatencyP50Ms,
    double CommandLatencyP99Ms,
    DateTimeOffset? LastCommandAt
);

/// <summary>Lệnh đang mở của một cặp, tách theo phía mua/bán.</summary>
public sealed record ExchangeOpsOpenOrdersDto(int BidCount, int AskCount, string BidNotional, string AskNotional);

/// <summary>Một cặp trong dashboard: engine + độ trễ chiếu + khối lượng 24h + lệnh mở.</summary>
public sealed record ExchangeOpsPairDto(
    string Symbol,
    string Status,
    EngineOpsStatsDto Engine,
    long ProjectionLag,
    string Volume24h,
    string QuoteVolume24h,
    long TradeCount24h,
    ExchangeOpsOpenOrdersDto OpenOrders
);

/// <summary>Tình trạng quyết toán giao dịch. "Failed" = job chưa xong lâu hơn ngưỡng cấu hình.</summary>
public sealed record ExchangeOpsSettlementDto(int Pending, int Failed, long OldestPendingAgeSeconds);

/// <summary>Toàn bộ dữ liệu dashboard vận hành. Số tiền là chuỗi theo ADR-0005.</summary>
public sealed record ExchangeOpsOverviewDto(
    DateTimeOffset GeneratedAt,
    bool EngineEnabled,
    IReadOnlyList<ExchangeOpsPairDto> Pairs,
    ExchangeOpsSettlementDto Settlement,
    IReadOnlyList<OpsAlertDto> Alerts
);

/// <summary>
/// Gom số liệu từ ba nguồn: bộ đếm engine (in-memory), trạng thái thị trường (in-memory) và các bảng
/// projection (database). Endpoint chỉ đọc — không thay đổi trạng thái nào.
/// </summary>
internal sealed class GetExchangeOpsOverviewHandler(
    ITradingDbContext db,
    IEngineStatsProvider engineStats,
    IExchangeMarketData market,
    IOptions<OpsAlertOptions> alertOptions,
    TimeProvider time
) : IQueryHandler<GetExchangeOpsOverviewQuery, ExchangeOpsOverviewDto>
{
    public async Task<Result<ExchangeOpsOverviewDto>> Handle(
        GetExchangeOpsOverviewQuery query,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        var options = alertOptions.Value;

        var pairs = await db.Pairs.AsNoTracking().OrderBy(p => p.Symbol).ToListAsync(cancellationToken);
        var statsBySymbol = engineStats.GetPairs().ToDictionary(s => s.Symbol, StringComparer.Ordinal);

        var openOrders = await LoadOpenOrdersAsync(cancellationToken);
        var tradeCounts = await LoadTradeCountsAsync(now, cancellationToken);
        var settlement = await LoadSettlementAsync(now, options, cancellationToken);

        var overviewPairs = pairs
            .Select(pair =>
            {
                var stats = statsBySymbol.GetValueOrDefault(pair.Symbol);
                var ticker = market.GetTicker(pair.Symbol);
                var open = openOrders.GetValueOrDefault(pair.Symbol);

                return new ExchangeOpsPairDto(
                    pair.Symbol,
                    pair.Status == PairStatus.Trading ? "trading" : "halted",
                    new EngineOpsStatsDto(
                        stats?.Available ?? false,
                        stats?.Recovering ?? true,
                        stats?.LastSequence ?? 0,
                        stats?.LastSnapshotSequence ?? 0,
                        stats?.QueueDepth ?? 0,
                        stats?.CommandLatencyP50Ms ?? 0,
                        stats?.CommandLatencyP99Ms ?? 0,
                        stats?.LastCommandAt
                    ),
                    // Engine sequence trừ sequence mà projection thị trường đã xử lý.
                    Math.Max(0, (stats?.LastSequence ?? 0) - market.GetLastSequence(pair.Symbol)),
                    AmountText.Format(ticker?.VolumeBase ?? 0m),
                    AmountText.Format(ticker?.VolumeQuote ?? 0m),
                    tradeCounts.GetValueOrDefault(pair.Symbol),
                    new ExchangeOpsOpenOrdersDto(
                        open?.BidCount ?? 0,
                        open?.AskCount ?? 0,
                        AmountText.Format(open?.BidNotional ?? 0m),
                        AmountText.Format(open?.AskNotional ?? 0m)
                    )
                );
            })
            .ToList();

        var alerts = OpsAlertEvaluator.Evaluate(overviewPairs, settlement, options);
        return Result.Success(
            new ExchangeOpsOverviewDto(now, engineStats.EngineEnabled, overviewPairs, settlement, alerts)
        );
    }

    private async Task<Dictionary<string, OpenOrdersAggregate>> LoadOpenOrdersAsync(CancellationToken cancellationToken)
    {
        var rows = await db
            .Orders.AsNoTracking()
            .Where(o =>
                o.Status == OrderStatus.New
                || o.Status == OrderStatus.PartiallyFilled
                || o.Status == OrderStatus.SuspendedPendingTrigger
            )
            .GroupBy(o => new { o.Pair, o.Side })
            .Select(g => new
            {
                g.Key.Pair,
                g.Key.Side,
                Count = g.Count(),
                // Giá trị còn lại của lệnh: (khối lượng - đã khớp) × giá.
                // Làm tròn 18 chữ số thập phân: numeric(38,18) × numeric(38,18) cho ra scale 36,
                // vượt quá giới hạn decimal của .NET khi đọc kết quả.
                Notional = g.Sum(o => Math.Round((o.Quantity - o.FilledQuantity) * (o.Price ?? 0m), 18)),
            })
            .ToListAsync(cancellationToken);

        var result = new Dictionary<string, OpenOrdersAggregate>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            var aggregate = result.GetValueOrDefault(row.Pair) ?? new OpenOrdersAggregate();
            if (row.Side == OrderSide.Buy)
            {
                aggregate = aggregate with { BidCount = row.Count, BidNotional = row.Notional };
            }
            else
            {
                aggregate = aggregate with { AskCount = row.Count, AskNotional = row.Notional };
            }

            result[row.Pair] = aggregate;
        }

        return result;
    }

    private async Task<Dictionary<string, long>> LoadTradeCountsAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var since = now.AddHours(-24);
        return await db
            .TradeExecutions.AsNoTracking()
            .Where(t => t.ExecutedAt >= since)
            .GroupBy(t => t.Pair)
            .Select(g => new { Pair = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(row => row.Pair, row => row.Count, cancellationToken);
    }

    private async Task<ExchangeOpsSettlementDto> LoadSettlementAsync(
        DateTimeOffset now,
        OpsAlertOptions options,
        CancellationToken cancellationToken
    )
    {
        var unsettled = db.TradeExecutions.AsNoTracking().Where(t => t.SettledAt == null);
        var pending = await unsettled.CountAsync(cancellationToken);
        var failedBefore = now.AddSeconds(-options.SettlementFailedAfterSeconds);
        var failed = await unsettled.CountAsync(t => t.ExecutedAt < failedBefore, cancellationToken);
        var oldest = await unsettled
            .OrderBy(t => t.ExecutedAt)
            .Select(t => (DateTimeOffset?)t.ExecutedAt)
            .FirstOrDefaultAsync(cancellationToken);
        var oldestAge = oldest is null ? 0 : (long)Math.Max(0, (now - oldest.Value).TotalSeconds);

        return new ExchangeOpsSettlementDto(pending, failed, oldestAge);
    }

    private sealed record OpenOrdersAggregate
    {
        public int BidCount { get; init; }

        public int AskCount { get; init; }

        public decimal BidNotional { get; init; }

        public decimal AskNotional { get; init; }
    }
}
