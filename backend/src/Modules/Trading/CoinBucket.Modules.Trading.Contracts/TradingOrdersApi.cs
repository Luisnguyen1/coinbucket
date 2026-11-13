using System.Globalization;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Trading.Contracts;

// ---------------------------------------------------------------------------------------------
// Order surface other modules may call (e.g. the public API's /api/v1 endpoints). The DTOs mirror the
// web API's own wire shapes one-to-one: amounts are exact invariant strings (ADR-0005), enums are the
// lowercase wire names. Implemented by a thin facade over the module's own use cases, so every caller
// gets the same validation pipeline and the same stable error codes.
// ---------------------------------------------------------------------------------------------

/// <summary>Places an order: validate → lock funds → durable engine submit. Mirrors the web API command 1:1.</summary>
public sealed record PlaceOrderRequestDto(
    Guid UserId,
    string Pair,
    string Side,
    string Type,
    string? TimeInForce,
    string Quantity,
    string? Price = null,
    string? StopPrice = null,
    string? Stp = null,
    string? ClientOrderId = null,
    string? IdempotencyKey = null
);

/// <summary>Outcome of a placement: status "new" or "rejected" with the reject reason.</summary>
public sealed record PlacedOrderDto(Guid OrderId, string? ClientOrderId, string Pair, string Status, string? Reason);

/// <summary>Acknowledgment of a cancel/amend submission; final states arrive asynchronously.</summary>
public sealed record OrderActionDto(Guid OrderId, string? ClientOrderId, string Pair, string Status);

/// <summary>Acknowledgment of cancel-all: how many cancels were submitted and their order ids.</summary>
public sealed record CancelAllResultDto(int Requested, IReadOnlyList<Guid> OrderIds);

/// <summary>An order as served by the order endpoints (amounts as strings, enums as lowercase wire names).</summary>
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

/// <summary>One fill from the caller's perspective: their order, their role (maker/taker), their fee.</summary>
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

/// <summary>
/// Insufficient balance detail for order placement (TRD-002): surfaced as 400 <c>Trading.InsufficientFunds</c>
/// problem details with asset/required/available extension fields so callers can explain the rejection.
/// </summary>
public sealed record InsufficientFundsError(string Asset, decimal Required, decimal Available)
    : Error(
        "Trading.InsufficientFunds",
        $"Insufficient {Asset}: required {Required.ToString("G", CultureInfo.InvariantCulture)}, available {Available.ToString("G", CultureInfo.InvariantCulture)}.",
        ErrorType.Validation
    );

/// <summary>
/// Orders facade for other modules: placement, cancellation, amendment and the caller's order/trade
/// queries. Owner-checked per user id; never trust a caller that derives the user id from a request body.
/// </summary>
public interface ITradingOrdersApi
{
    /// <summary>Places a limit, market or stop-limit order (locks funds; rejections are reported inline).</summary>
    Task<Result<PlacedOrderDto>> PlaceOrderAsync(
        PlaceOrderRequestDto request,
        CancellationToken cancellationToken = default
    );

    /// <summary>Cancels one open order by id (owner-checked).</summary>
    Task<Result<OrderActionDto>> CancelOrderAsync(
        Guid userId,
        Guid orderId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Amends an open order's quantity down (limit orders only, owner-checked).</summary>
    Task<Result<OrderActionDto>> AmendOrderAsync(
        Guid userId,
        Guid orderId,
        string quantity,
        CancellationToken cancellationToken = default
    );

    /// <summary>Cancels every open order of the user, optionally narrowed to a pair and/or side.</summary>
    Task<Result<CancelAllResultDto>> CancelAllOrdersAsync(
        Guid userId,
        string? pair = null,
        string? side = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>The user's open orders, newest first.</summary>
    Task<Result<IReadOnlyList<OrderDto>>> GetOpenOrdersAsync(
        Guid userId,
        string? pair = null,
        CancellationToken cancellationToken = default
    );

    /// <summary>The user's closed orders, newest first, paged.</summary>
    Task<Result<PagedResult<OrderDto>>> GetOrderHistoryAsync(
        Guid userId,
        string? pair = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default
    );

    /// <summary>The user's fills (maker or taker), newest first, paged.</summary>
    Task<Result<PagedResult<MyTradeDto>>> GetMyTradesAsync(
        Guid userId,
        string? pair = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default
    );
}
