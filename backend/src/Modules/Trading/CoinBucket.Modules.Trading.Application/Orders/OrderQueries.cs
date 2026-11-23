using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain.Orders;
using CoinBucket.Modules.Trading.Domain.Projections;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.Orders;

/// <summary>
/// An order as served by every order endpoint (amounts as strings, enums as lowercase wire names per the
/// pinned FE contract; reason is the reject or cancel reason depending on status).
/// </summary>
public sealed record OrderDto(
    Guid OrderId,
    string? ClientOrderId,
    string Pair,
    string Side,
    string Type,
    string TimeInForce,
    string? Price,
    string? StopPrice,
    string Quantity,
    string FilledQuantity,
    string? AvgFillPrice,
    string Status,
    string? Reason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt
);

internal static class OrderMapping
{
    public static OrderDto ToDto(this OrderRecord o) =>
        new(
            o.OrderId,
            o.ClientOrderId,
            o.Pair,
            TradingEnumNames.Write(o.Side),
            TradingEnumNames.Write(o.Type),
            TradingEnumNames.Write(o.TimeInForce),
            o.Price is { } p ? AmountText.Format(p) : null,
            o.StopPrice is { } s ? AmountText.Format(s) : null,
            AmountText.Format(o.Quantity),
            AmountText.Format(o.FilledQuantity),
            o.FilledQuantity > 0m ? AmountText.Format(o.FilledNotional / o.FilledQuantity) : null,
            TradingEnumNames.Write(o.Status),
            o.Status == OrderStatus.Rejected
                ? TradingEnumNames.Write(o.RejectReason)
                : TradingEnumNames.Write(o.CancelReason),
            o.CreatedAt,
            o.UpdatedAt
        );
}

public sealed record GetOpenOrdersQuery(Guid UserId, string? Pair) : IQuery<IReadOnlyList<OrderDto>>;

internal sealed class GetOpenOrdersHandler(ITradingDbContext db)
    : IQueryHandler<GetOpenOrdersQuery, IReadOnlyList<OrderDto>>
{
    public async Task<Result<IReadOnlyList<OrderDto>>> Handle(
        GetOpenOrdersQuery query,
        CancellationToken cancellationToken
    )
    {
        var pair = query.Pair?.Trim().ToUpperInvariant() is { Length: > 0 } symbol ? symbol : null;
        var orders = await db
            .Orders.AsNoTracking()
            .Where(o => o.UserId == query.UserId && (pair == null || o.Pair == pair))
            .Where(o =>
                o.Status == OrderStatus.New
                || o.Status == OrderStatus.PartiallyFilled
                || o.Status == OrderStatus.SuspendedPendingTrigger
            )
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(cancellationToken);
        return Result.Success((IReadOnlyList<OrderDto>)[.. orders.Select(OrderMapping.ToDto)]);
    }
}

public sealed record GetOrderHistoryQuery(Guid UserId, string? Pair, int Page, int PageSize)
    : IQuery<PagedResult<OrderDto>>;

internal sealed class GetOrderHistoryHandler(ITradingDbContext db)
    : IQueryHandler<GetOrderHistoryQuery, PagedResult<OrderDto>>
{
    private const int MaxPageSize = 100;

    public async Task<Result<PagedResult<OrderDto>>> Handle(
        GetOrderHistoryQuery query,
        CancellationToken cancellationToken
    )
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, MaxPageSize);
        var pair = query.Pair?.Trim().ToUpperInvariant() is { Length: > 0 } symbol ? symbol : null;

        var baseQuery = db
            .Orders.AsNoTracking()
            .Where(o => o.UserId == query.UserId && (pair == null || o.Pair == pair))
            .Where(o =>
                o.Status != OrderStatus.New
                && o.Status != OrderStatus.PartiallyFilled
                && o.Status != OrderStatus.SuspendedPendingTrigger
            );

        var total = await baseQuery.CountAsync(cancellationToken);
        var items = await baseQuery
            .OrderByDescending(o => o.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<OrderDto>([.. items.Select(OrderMapping.ToDto)], page, pageSize, total));
    }
}

public sealed record GetOrderByClientOrderIdQuery(Guid UserId, string ClientOrderId) : IQuery<OrderDto?>;

internal sealed class GetOrderByClientOrderIdHandler(ITradingDbContext db)
    : IQueryHandler<GetOrderByClientOrderIdQuery, OrderDto?>
{
    public async Task<Result<OrderDto?>> Handle(GetOrderByClientOrderIdQuery query, CancellationToken cancellationToken)
    {
        var clientOrderId = query.ClientOrderId.Trim();
        var order = await db
            .Orders.AsNoTracking()
            .Where(o => o.UserId == query.UserId && o.ClientOrderId == clientOrderId)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        return Result.Success(order?.ToDto());
    }
}
