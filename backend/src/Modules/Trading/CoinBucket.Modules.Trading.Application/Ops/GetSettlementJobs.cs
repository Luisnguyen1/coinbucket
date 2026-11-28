using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Trading.Application.Ops;

/// <summary>Một job quyết toán giao dịch hiển thị trong trang admin (ADX-002).</summary>
public sealed record SettlementJobDto(
    Guid TradeId,
    string Pair,
    string Price,
    string Quantity,
    DateTimeOffset ExecutedAt,
    DateTimeOffset? SettledAt,
    long AgeSeconds
);

/// <summary>
/// Danh sách job quyết toán. <paramref name="Status"/>: "failed" (mặc định — chưa xong quá ngưỡng),
/// "pending" (mọi job chưa xong), "settled" (đã xong) hoặc "all".
/// </summary>
public sealed record GetSettlementJobsQuery(string? Status, int Page, int PageSize)
    : IQuery<PagedResult<SettlementJobDto>>;

internal sealed class GetSettlementJobsHandler(
    ITradingDbContext db,
    IOptions<OpsAlertOptions> options,
    TimeProvider time
) : IQueryHandler<GetSettlementJobsQuery, PagedResult<SettlementJobDto>>
{
    private const int MaxPageSize = 100;

    public async Task<Result<PagedResult<SettlementJobDto>>> Handle(
        GetSettlementJobsQuery query,
        CancellationToken cancellationToken
    )
    {
        var now = time.GetUtcNow();
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var status = (query.Status ?? "failed").Trim().ToLowerInvariant();

        var trades = db.TradeExecutions.AsNoTracking();
        trades = status switch
        {
            "pending" => trades.Where(t => t.SettledAt == null),
            "settled" => trades.Where(t => t.SettledAt != null),
            "all" => trades,
            // "failed" và mọi giá trị lạ: job chưa xong lâu hơn ngưỡng cấu hình.
            _ => trades.Where(t =>
                t.SettledAt == null && t.ExecutedAt < now.AddSeconds(-options.Value.SettlementFailedAfterSeconds)
            ),
        };

        var total = await trades.CountAsync(cancellationToken);
        var rows = await trades
            .OrderBy(t => t.ExecutedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new
            {
                t.TradeId,
                t.Pair,
                t.Price,
                t.Quantity,
                t.ExecutedAt,
                t.SettledAt,
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(row =>
            {
                var end = row.SettledAt ?? now;
                var age = (long)Math.Max(0, (end - row.ExecutedAt).TotalSeconds);
                return new SettlementJobDto(
                    row.TradeId,
                    row.Pair,
                    AmountText.Format(row.Price),
                    AmountText.Format(row.Quantity),
                    row.ExecutedAt,
                    row.SettledAt,
                    age
                );
            })
            .ToList();

        return Result.Success(new PagedResult<SettlementJobDto>(items, page, pageSize, total));
    }
}
