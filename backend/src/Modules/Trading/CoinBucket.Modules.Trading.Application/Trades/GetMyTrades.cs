using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain.Projections;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.Trades;

/// <summary>One fill from the caller's perspective: their order, their role, their fee (TRD-005/006).</summary>
public sealed record MyTradeDto(
    Guid TradeId,
    string Pair,
    Guid OrderId,
    string Role,
    string Side,
    string Price,
    string Quantity,
    string Fee,
    string FeeAsset,
    DateTimeOffset Timestamp
);

public sealed record GetMyTradesQuery(Guid UserId, string? Pair, int Page, int PageSize)
    : IQuery<PagedResult<MyTradeDto>>;

/// <summary>
/// The user's trade history: every trade_executions row where they were maker or taker, newest first.
/// Maker/taker fees are copied from the settled trade record (0 until settlement completes).
/// </summary>
internal sealed class GetMyTradesHandler(ITradingDbContext db)
    : IQueryHandler<GetMyTradesQuery, PagedResult<MyTradeDto>>
{
    private const int MaxPageSize = 100;

    public async Task<Result<PagedResult<MyTradeDto>>> Handle(
        GetMyTradesQuery query,
        CancellationToken cancellationToken
    )
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var pair = query.Pair?.Trim().ToUpperInvariant() is { Length: > 0 } symbol ? symbol : null;

        var baseQuery = db
            .TradeExecutions.AsNoTracking()
            .Where(t =>
                (t.MakerUserId == query.UserId || t.TakerUserId == query.UserId) && (pair == null || t.Pair == pair)
            );

        var total = await baseQuery.CountAsync(cancellationToken);
        var trades = await baseQuery
            .OrderByDescending(t => t.ExecutedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = trades
            .Select(t =>
            {
                var isMaker = t.MakerUserId == query.UserId;
                var (role, orderId, side, fee) = isMaker
                    ? ("maker", t.MakerOrderId, AggressorSideInverted(t.AggressorSide), t.MakerFee)
                    : ("taker", t.TakerOrderId, TradingEnumNames.Write(t.AggressorSide), t.TakerFee);
                var feeAsset = isMaker ? t.MakerFeeAsset : t.TakerFeeAsset;
                return new MyTradeDto(
                    t.TradeId,
                    t.Pair,
                    orderId,
                    role,
                    side,
                    AmountText.Format(t.Price),
                    AmountText.Format(t.Quantity),
                    AmountText.Format(fee),
                    feeAsset,
                    t.ExecutedAt
                );
            })
            .ToList();

        return Result.Success(new PagedResult<MyTradeDto>(items, page, pageSize, total));
    }

    private static string AggressorSideInverted(Domain.Orders.OrderSide aggressor) =>
        TradingEnumNames.Write(
            aggressor == Domain.Orders.OrderSide.Buy ? Domain.Orders.OrderSide.Sell : Domain.Orders.OrderSide.Buy
        );
}
