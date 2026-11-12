using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Orders;
using CoinBucket.Modules.Trading.Domain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.PublicApi.Infrastructure.Endpoints;

/// <summary>Maps RFC 7807 problem details like the web API does, enriching insufficient-funds detail (TRD-002).</summary>
internal static class V1Problem
{
    public static IResult ToProblem(Error error) =>
        error is InsufficientFundsError insufficient
            ? Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: insufficient.Description,
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = insufficient.Code,
                    ["asset"] = insufficient.Asset,
                    ["required"] = AmountText.Format(insufficient.Required),
                    ["available"] = AmountText.Format(insufficient.Available),
                }
            )
            : error.ToProblem();
}

/// <summary>
/// POST /api/v1/order (api_trade, weight 1) — Binance-style placement body, delegated 1:1 to the Trading
/// module's placement use case (filters → ledger lock → durable engine submit), so the public API and the
/// web API share one path and one set of error codes. Accepts type LIMIT|MARKET|STOP_LIMIT, side BUY|SELL,
/// timeInForce GTC|IOC|FOK (limits default to GTC; market orders take neither price nor timeInForce).
/// 202 body: {symbol, orderId, clientOrderId, status: "NEW"|"REJECTED", reason?}.
/// </summary>
internal sealed class V1PlaceOrderEndpoint : IEndpoint
{
    public sealed record PlaceOrderRequest(
        string? Symbol,
        string? Side,
        string? Type,
        string? Quantity,
        string? Price,
        string? StopPrice,
        string? TimeInForce,
        string? NewClientOrderId
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/v1/order",
                async (
                    PlaceOrderRequest request,
                    IUserContext user,
                    ICommandHandler<PlaceOrderCommand, PlacedOrderDto> handler,
                    CancellationToken ct
                ) =>
                {
                    var command = Map(user.UserId, request);
                    if (command is null)
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status400BadRequest,
                            title: "Invalid order request.",
                            extensions: new Dictionary<string, object?>
                            {
                                ["code"] = "PublicApi.InvalidOrderRequest",
                                ["detail"] =
                                    "symbol, side (BUY|SELL), type (LIMIT|MARKET|STOP_LIMIT) and quantity are required; "
                                    + "timeInForce must be GTC|IOC|FOK when present.",
                            }
                        );
                    }

                    var result = await handler.Handle(command, ct);
                    return result.IsSuccess
                        ? Results.Accepted(
                            (string?)null,
                            new PlacedOrderV1Dto(
                                result.Value.Pair,
                                result.Value.OrderId,
                                result.Value.ClientOrderId,
                                V1Mapping.OrderStatus(result.Value.Status),
                                result.Value.Reason
                            )
                        )
                        : V1Problem.ToProblem(result.Error);
                }
            )
            .WithName("V1PlaceOrder")
            .WithTags(Tags.Trading)
            .RequireAuthorization(ApiKeyScopes.Trade)
            .Produces<PlacedOrderV1Dto>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

    /// <summary>Translates the Binance-convention names onto Trading's wire names (buy/limit/gtc/stopLimit).
    /// Returns null when a v1-only field is invalid (side/type/timeInForce spelling) so the endpoint
    /// answers 400 instead of silently dropping the value.</summary>
    internal static PlaceOrderCommand? Map(Guid userId, PlaceOrderRequest request)
    {
        var side = request.Side?.Trim().ToUpperInvariant() switch
        {
            "BUY" => "buy",
            "SELL" => "sell",
            _ => null,
        };
        var type = request.Type?.Trim().ToUpperInvariant() switch
        {
            "LIMIT" => "limit",
            "MARKET" => "market",
            "STOP_LIMIT" => "stopLimit",
            _ => null,
        };
        if (
            side is null
            || type is null
            || string.IsNullOrWhiteSpace(request.Symbol)
            || string.IsNullOrWhiteSpace(request.Quantity)
        )
        {
            return null;
        }

        // timeInForce: optional for limits (defaults GTC), must be absent on markets, always one of the three.
        string? timeInForce = null;
        if (!string.IsNullOrWhiteSpace(request.TimeInForce))
        {
            timeInForce = request.TimeInForce.Trim().ToUpperInvariant() switch
            {
                "GTC" => "gtc",
                "IOC" => "ioc",
                "FOK" => "fok",
                _ => null,
            };
            if (timeInForce is null)
            {
                return null;
            }
        }
        else if (type != "market")
        {
            timeInForce = "gtc";
        }

        return new PlaceOrderCommand(
            userId,
            request.Symbol,
            side,
            type,
            timeInForce,
            request.Quantity,
            string.IsNullOrWhiteSpace(request.Price) ? null : request.Price,
            string.IsNullOrWhiteSpace(request.StopPrice) ? null : request.StopPrice,
            null,
            string.IsNullOrWhiteSpace(request.NewClientOrderId) ? null : request.NewClientOrderId,
            null
        );
    }
}

/// <summary>
/// DELETE /api/v1/order?orderId= (api_trade, weight 1). symbol is accepted for Binance compatibility but
/// the order id alone identifies the order; owner checks happen in the Trading use case.
/// </summary>
internal sealed class V1CancelOrderEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/v1/order",
                async (
                    Guid? orderId,
                    string? symbol,
                    IUserContext user,
                    ICommandHandler<CancelOrderCommand, OrderActionDto> handler,
                    CancellationToken ct
                ) =>
                {
                    if (orderId is null)
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status400BadRequest,
                            title: "Query parameter 'orderId' is required.",
                            extensions: new Dictionary<string, object?> { ["code"] = "PublicApi.MissingOrderId" }
                        );
                    }

                    var result = await handler.Handle(new CancelOrderCommand(user.UserId, orderId.Value), ct);
                    return result.Match(action =>
                        Results.Accepted(
                            (string?)null,
                            new CanceledOrderV1Dto(
                                action.Pair,
                                action.OrderId,
                                action.ClientOrderId,
                                V1Mapping.OrderStatus(action.Status)
                            )
                        )
                    );
                }
            )
            .WithName("V1CancelOrder")
            .WithTags(Tags.Trading)
            .RequireAuthorization(ApiKeyScopes.Trade)
            .Produces<CanceledOrderV1Dto>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

/// <summary>
/// DELETE /api/v1/openOrders?symbol= (api_trade, weight 10): cancels every open order (optionally one
/// symbol). 202 body: {requested, orderIds} — final per-order states arrive on the user stream.
/// </summary>
internal sealed class V1CancelAllOrdersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapDelete(
                "api/v1/openOrders",
                async (
                    string? symbol,
                    IUserContext user,
                    ICommandHandler<CancelAllOrdersCommand, CancelAllResultDto> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(new CancelAllOrdersCommand(user.UserId, symbol, null), ct);
                    return result.Match(dto => Results.Accepted((string?)null, dto));
                }
            )
            .WithName("V1CancelAllOrders")
            .WithTags(Tags.Trading)
            .RequireAuthorization(ApiKeyScopes.Trade)
            .Produces<CancelAllResultDto>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}
