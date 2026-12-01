using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Trading.Application.Orders;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Trading.Infrastructure.Endpoints;

/// <summary>
/// Order placement (TRD-002, PINNED FE CONTRACT): body fields pair/side/type/timeInForce/quantity/price/
/// stopPrice/stp/clientOrderId with amounts as strings; Idempotency-Key header supported. 202 body:
/// { orderId, clientOrderId, pair, status: "new"|"rejected", reason? }.
/// </summary>
internal sealed class PlaceOrderEndpoint : IEndpoint
{
    public sealed record PlaceOrderRequest(
        string Pair,
        string Side,
        string Type,
        string? TimeInForce,
        string Quantity,
        string? Price,
        string? StopPrice,
        string? Stp,
        string? ClientOrderId
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/trading/orders",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] PlaceOrderRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<PlaceOrderCommand, PlacedOrderDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var idempotencyKey = http.Request.Headers[IdempotencyKeyFilter.HeaderName].ToString().Trim();
                    var result = await handler.Handle(
                        new PlaceOrderCommand(
                            user.UserId,
                            request.Pair,
                            request.Side,
                            request.Type,
                            request.TimeInForce,
                            request.Quantity,
                            request.Price,
                            request.StopPrice,
                            request.Stp,
                            request.ClientOrderId,
                            idempotencyKey.Length == 0 ? null : idempotencyKey
                        ),
                        cancellationToken
                    );
                    return result.IsSuccess
                        ? Results.Accepted((string?)null, result.Value)
                        : TradingProblem.ToProblem(result.Error); // enriches Trading.InsufficientFunds detail
                }
            )
            .WithName("PlaceOrder")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .AddEndpointFilter<IdempotencyKeyFilter>()
            .Produces<PlacedOrderDto>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>Cancel one open order (TRD-006), owner-checked; outcomes arrive on the user stream.</summary>
internal sealed class CancelOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/trading/orders/{orderId:guid}",
                async (
                    Guid orderId,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CancelOrderCommand, OrderActionDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new CancelOrderCommand(user.UserId, orderId), cancellationToken);
                    return result.Match(dto => Results.Accepted((string?)null, dto));
                }
            )
            .WithName("CancelOrder")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<OrderActionDto>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

/// <summary>Cancel all open orders, optionally narrowed by pair and side (TRD-006).</summary>
internal sealed class CancelAllOrdersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/trading/orders",
                async (
                    string? pair,
                    string? side,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CancelAllOrdersCommand, CancelAllResultDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new CancelAllOrdersCommand(user.UserId, pair, side),
                        cancellationToken
                    );
                    return result.Match(dto => Results.Accepted((string?)null, dto));
                }
            )
            .WithName("CancelAllOrders")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<CancelAllResultDto>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>Amend an open order's quantity down (TRD-006).</summary>
internal sealed class AmendOrderEndpoint : IEndpoint
{
    public sealed record AmendOrderRequest(string Quantity);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPatch(
                "api/trading/orders/{orderId:guid}",
                async (
                    Guid orderId,
                    [Microsoft.AspNetCore.Mvc.FromBody] AmendOrderRequest request,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<AmendOrderCommand, OrderActionDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new AmendOrderCommand(user.UserId, orderId, request.Quantity),
                        cancellationToken
                    );
                    return result.Match(dto => Results.Accepted((string?)null, dto));
                }
            )
            .WithName("AmendOrder")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<OrderActionDto>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class GetOpenOrdersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/orders/open",
                async (
                    string? pair,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetOpenOrdersQuery, IReadOnlyList<OrderDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetOpenOrdersQuery(user.UserId, pair), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetOpenOrders")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<IReadOnlyList<OrderDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

internal sealed class GetOrderHistoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/orders/history",
                async (
                    string? pair,
                    int? page,
                    int? pageSize,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetOrderHistoryQuery, PagedResult<OrderDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetOrderHistoryQuery(user.UserId, pair, page ?? 1, pageSize ?? 20),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetOrderHistory")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<PagedResult<OrderDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>Resolve an order by client order id (then cancel it with the normal DELETE if desired).</summary>
internal sealed class GetOrderByClientOrderIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/trading/orders/by-client-id/{clientOrderId}",
                async (
                    string clientOrderId,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetOrderByClientOrderIdQuery, OrderDto?> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetOrderByClientOrderIdQuery(user.UserId, clientOrderId),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetOrderByClientOrderId")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<OrderDto?>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
