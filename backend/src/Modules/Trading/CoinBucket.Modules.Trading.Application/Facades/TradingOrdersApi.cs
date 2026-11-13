using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using Contracts = CoinBucket.Modules.Trading.Contracts;

namespace CoinBucket.Modules.Trading.Application.Facades;

/// <summary>
/// <see cref="Contracts.ITradingOrdersApi"/> implementation: a thin facade delegating to the module's own
/// command/query handlers, so cross-module callers (the public API) and the web API share one path, one
/// validation pipeline and one set of stable error codes. The only logic here is DTO/error translation at
/// the module boundary.
/// </summary>
public sealed class TradingOrdersApi(
    ICommandHandler<Orders.PlaceOrderCommand, Orders.PlacedOrderDto> place,
    ICommandHandler<Orders.CancelOrderCommand, Orders.OrderActionDto> cancel,
    ICommandHandler<Orders.CancelAllOrdersCommand, Orders.CancelAllResultDto> cancelAll,
    ICommandHandler<Orders.AmendOrderCommand, Orders.OrderActionDto> amend,
    IQueryHandler<Orders.GetOpenOrdersQuery, IReadOnlyList<Orders.OrderDto>> openOrders,
    IQueryHandler<Orders.GetOrderHistoryQuery, PagedResult<Orders.OrderDto>> orderHistory,
    IQueryHandler<Trades.GetMyTradesQuery, PagedResult<Trades.MyTradeDto>> myTrades
) : Contracts.ITradingOrdersApi
{
    public async Task<Result<Contracts.PlacedOrderDto>> PlaceOrderAsync(
        Contracts.PlaceOrderRequestDto request,
        CancellationToken cancellationToken = default
    )
    {
        var result = await place.Handle(
            new Orders.PlaceOrderCommand(
                request.UserId,
                request.Pair,
                request.Side,
                request.Type,
                request.TimeInForce,
                request.Quantity,
                request.Price,
                request.StopPrice,
                request.Stp,
                request.ClientOrderId,
                request.IdempotencyKey
            ),
            cancellationToken
        );
        return result.IsSuccess
            ? Result.Success(ToContract(result.Value))
            : Result.Failure<Contracts.PlacedOrderDto>(ToContract(result.Error));
    }

    public async Task<Result<Contracts.OrderActionDto>> CancelOrderAsync(
        Guid userId,
        Guid orderId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await cancel.Handle(new Orders.CancelOrderCommand(userId, orderId), cancellationToken);
        return result.IsSuccess
            ? Result.Success(ToContract(result.Value))
            : Result.Failure<Contracts.OrderActionDto>(ToContract(result.Error));
    }

    public async Task<Result<Contracts.OrderActionDto>> AmendOrderAsync(
        Guid userId,
        Guid orderId,
        string quantity,
        CancellationToken cancellationToken = default
    )
    {
        var result = await amend.Handle(new Orders.AmendOrderCommand(userId, orderId, quantity), cancellationToken);
        return result.IsSuccess
            ? Result.Success(ToContract(result.Value))
            : Result.Failure<Contracts.OrderActionDto>(ToContract(result.Error));
    }

    public async Task<Result<Contracts.CancelAllResultDto>> CancelAllOrdersAsync(
        Guid userId,
        string? pair = null,
        string? side = null,
        CancellationToken cancellationToken = default
    )
    {
        var result = await cancelAll.Handle(new Orders.CancelAllOrdersCommand(userId, pair, side), cancellationToken);
        return result.IsSuccess
            ? Result.Success(ToContract(result.Value))
            : Result.Failure<Contracts.CancelAllResultDto>(ToContract(result.Error));
    }

    public async Task<Result<IReadOnlyList<Contracts.OrderDto>>> GetOpenOrdersAsync(
        Guid userId,
        string? pair = null,
        CancellationToken cancellationToken = default
    )
    {
        var result = await openOrders.Handle(new Orders.GetOpenOrdersQuery(userId, pair), cancellationToken);
        return result.IsSuccess
            ? Result.Success((IReadOnlyList<Contracts.OrderDto>)[.. result.Value.Select(o => ToContract(o))])
            : Result.Failure<IReadOnlyList<Contracts.OrderDto>>(result.Error);
    }

    public async Task<Result<PagedResult<Contracts.OrderDto>>> GetOrderHistoryAsync(
        Guid userId,
        string? pair = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default
    )
    {
        var result = await orderHistory.Handle(
            new Orders.GetOrderHistoryQuery(userId, pair, page, pageSize),
            cancellationToken
        );
        return result.IsSuccess
            ? Result.Success(
                new PagedResult<Contracts.OrderDto>(
                    [.. result.Value.Items.Select(o => ToContract(o))],
                    result.Value.Page,
                    result.Value.PageSize,
                    result.Value.TotalCount
                )
            )
            : Result.Failure<PagedResult<Contracts.OrderDto>>(result.Error);
    }

    public async Task<Result<PagedResult<Contracts.MyTradeDto>>> GetMyTradesAsync(
        Guid userId,
        string? pair = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default
    )
    {
        var result = await myTrades.Handle(
            new Trades.GetMyTradesQuery(userId, pair, page, pageSize),
            cancellationToken
        );
        return result.IsSuccess
            ? Result.Success(
                new PagedResult<Contracts.MyTradeDto>(
                    [.. result.Value.Items.Select(t => ToContract(t))],
                    result.Value.Page,
                    result.Value.PageSize,
                    result.Value.TotalCount
                )
            )
            : Result.Failure<PagedResult<Contracts.MyTradeDto>>(result.Error);
    }

    // --- boundary translation: Application wire shapes → Contracts wire shapes (field-for-field copies) ---

    private static Contracts.PlacedOrderDto ToContract(Orders.PlacedOrderDto dto) =>
        new(dto.OrderId, dto.ClientOrderId, dto.Pair, dto.Status, dto.Reason);

    private static Contracts.OrderActionDto ToContract(Orders.OrderActionDto dto) =>
        new(dto.OrderId, dto.ClientOrderId, dto.Pair, dto.Status);

    private static Contracts.CancelAllResultDto ToContract(Orders.CancelAllResultDto dto) =>
        new(dto.Requested, dto.OrderIds);

    private static Contracts.OrderDto ToContract(Orders.OrderDto dto) =>
        new(
            dto.OrderId,
            dto.ClientOrderId,
            dto.Pair,
            dto.Side,
            dto.Type,
            dto.TimeInForce,
            dto.Price,
            dto.StopPrice,
            dto.Quantity,
            dto.FilledQuantity,
            dto.AvgFillPrice,
            dto.Status,
            dto.Reason,
            dto.CreatedAt,
            dto.UpdatedAt
        );

    private static Contracts.MyTradeDto ToContract(Trades.MyTradeDto dto) =>
        new(
            dto.TradeId,
            dto.Pair,
            dto.OrderId,
            dto.Role,
            dto.Side,
            dto.Price,
            dto.Quantity,
            dto.Fee,
            dto.FeeAsset,
            dto.Timestamp
        );

    /// <summary>
    /// Errors cross the boundary unchanged except the domain's insufficient-funds detail, which is re-wrapped
    /// in the Contracts error type so callers can enrich their responses without referencing Trading internals.
    /// </summary>
    private static Error ToContract(Error error) =>
        error is Domain.InsufficientFundsError insufficient
            ? new Contracts.InsufficientFundsError(insufficient.Asset, insufficient.Required, insufficient.Available)
            : error;
}
