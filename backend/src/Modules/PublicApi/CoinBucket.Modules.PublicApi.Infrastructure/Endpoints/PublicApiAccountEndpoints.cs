using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.PublicApi.Application;
using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Application.MarketData;
using CoinBucket.Modules.Trading.Application.Orders;
using CoinBucket.Modules.Trading.Application.Trades;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.PublicApi.Infrastructure.Endpoints;

/// <summary>GET /api/v1/account (api_read, weight 10): spot balances from the ledger (API-001).</summary>
internal sealed class V1AccountEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/account",
                async (IUserContext user, ILedgerApi ledger, CancellationToken ct) =>
                {
                    var balances = await ledger.GetBalancesAsync(user.UserId, ct);
                    return Results.Ok(
                        new AccountV1Dto([
                            .. balances.Select(b => new AccountBalanceV1Dto(
                                b.AssetCode,
                                AmountText.Format(b.Available),
                                AmountText.Format(b.Locked)
                            )),
                        ])
                    );
                }
            )
            .WithName("V1Account")
            .WithTags(Tags.Account)
            .RequireAuthorization(ApiKeyScopes.Read)
            .Produces<AccountV1Dto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

/// <summary>
/// GET /api/v1/ticker/price?symbols=BTCUSDT,ETHUSDT (api_read, weight 2; all symbols and weight 4 when
/// omitted). Falls back to best ask/bid while a pair has not printed its first trade.
/// </summary>
internal sealed class V1TickerPriceEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/ticker/price",
                async (
                    string? symbols,
                    IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>> pairs,
                    IExchangeMarketData market,
                    CancellationToken ct
                ) =>
                {
                    var pairList = await pairs.Handle(new GetPublicPairsQuery(), ct);
                    if (!pairList.IsSuccess)
                    {
                        return V1Requests.ToProblem(pairList.Error);
                    }

                    IReadOnlyList<PublicPairDto> selection;
                    if (string.IsNullOrWhiteSpace(symbols))
                    {
                        selection = pairList.Value;
                    }
                    else
                    {
                        var wanted = symbols
                            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(s => s.ToUpperInvariant())
                            .ToArray();
                        if (wanted.Length == 0)
                        {
                            return V1Requests.ToProblem(PublicApiErrors.InvalidSymbolsParameter());
                        }

                        var unknown = wanted.FirstOrDefault(w => pairList.Value.All(p => p.Symbol != w));
                        if (unknown is not null)
                        {
                            return V1Requests.ToProblem(PublicApiErrors.UnknownSymbol(unknown));
                        }

                        selection = [.. pairList.Value.Where(p => wanted.Contains(p.Symbol))];
                    }

                    return Results.Ok(
                        (IReadOnlyList<TickerPriceV1Dto>)
                            [.. selection.Select(p => new TickerPriceV1Dto(p.Symbol, PriceOf(p.Symbol, market)))]
                    );
                }
            )
            .WithName("V1TickerPrice")
            .WithTags(Tags.Account)
            .RequireAuthorization(ApiKeyScopes.Read)
            .Produces<IReadOnlyList<TickerPriceV1Dto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

    private static string PriceOf(string symbol, IExchangeMarketData market)
    {
        var stats = market.GetTicker(symbol);
        return stats is null ? "0" : AmountText.Format(stats.LastPrice ?? stats.BestAsk ?? stats.BestBid ?? 0m);
    }
}

/// <summary>GET /api/v1/openOrders?symbol= (api_read, weight 3; all pairs when omitted).</summary>
internal sealed class V1OpenOrdersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/openOrders",
                async (
                    string? symbol,
                    IUserContext user,
                    IQueryHandler<GetOpenOrdersQuery, IReadOnlyList<OrderDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(new GetOpenOrdersQuery(user.UserId, symbol), ct);
                    return result.Match(orders =>
                        Results.Ok((IReadOnlyList<OrderV1Dto>)[.. orders.Select(o => o.ToV1())])
                    );
                }
            )
            .WithName("V1OpenOrders")
            .WithTags(Tags.Account)
            .RequireAuthorization(ApiKeyScopes.Read)
            .Produces<IReadOnlyList<OrderV1Dto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

/// <summary>
/// GET /api/v1/historyOrders?symbol=&amp;page= (api_read, weight 10): closed orders, newest first, 20 per
/// page; the total row count rides in the X-CBK-Total-Count header (Binance has no paging on this route).
/// </summary>
internal sealed class V1HistoryOrdersEndpoint : IEndpoint
{
    public const int PageSize = 20;

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/historyOrders",
                async (
                    string? symbol,
                    int? page,
                    IUserContext user,
                    HttpContext http,
                    IQueryHandler<GetOrderHistoryQuery, PagedResult<OrderDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(
                        new GetOrderHistoryQuery(user.UserId, symbol, page ?? 1, PageSize),
                        ct
                    );
                    return result.Match(paged =>
                    {
                        http.Response.Headers["X-CBK-Total-Count"] = paged.TotalCount.ToString(
                            System.Globalization.CultureInfo.InvariantCulture
                        );
                        return Results.Ok((IReadOnlyList<OrderV1Dto>)[.. paged.Items.Select(o => o.ToV1())]);
                    });
                }
            )
            .WithName("V1HistoryOrders")
            .WithTags(Tags.Account)
            .RequireAuthorization(ApiKeyScopes.Read)
            .Produces<IReadOnlyList<OrderV1Dto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

/// <summary>
/// GET /api/v1/myTrades?symbol=&amp;page= (api_read, weight 10): the caller's fills newest first, 20 per
/// page, X-CBK-Total-Count header like historyOrders. quoteQty = price × qty; commission is the settled
/// maker/taker fee in commissionAsset.
/// </summary>
internal sealed class V1MyTradesEndpoint : IEndpoint
{
    public const int PageSize = 20;

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/myTrades",
                async (
                    string? symbol,
                    int? page,
                    IUserContext user,
                    HttpContext http,
                    IQueryHandler<GetMyTradesQuery, PagedResult<MyTradeDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(
                        new GetMyTradesQuery(user.UserId, symbol, page ?? 1, PageSize),
                        ct
                    );
                    return result.Match(paged =>
                    {
                        http.Response.Headers["X-CBK-Total-Count"] = paged.TotalCount.ToString(
                            System.Globalization.CultureInfo.InvariantCulture
                        );
                        return Results.Ok((IReadOnlyList<MyTradeV1Dto>)[.. paged.Items.Select(t => ToV1(t))]);
                    });
                }
            )
            .WithName("V1MyTrades")
            .WithTags(Tags.Account)
            .RequireAuthorization(ApiKeyScopes.Read)
            .Produces<IReadOnlyList<MyTradeV1Dto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

    private static MyTradeV1Dto ToV1(MyTradeDto t)
    {
        var price = AmountText.Parse(t.Price, "price");
        var qty = AmountText.Parse(t.Quantity, "qty");
        return new MyTradeV1Dto(
            t.TradeId,
            t.OrderId,
            t.Price,
            t.Quantity,
            AmountText.Format(price * qty),
            t.Fee,
            t.FeeAsset,
            t.Timestamp.ToUnixTimeMilliseconds(),
            V1Mapping.IsBuyerMakerFromPerspective(
                t.Side,
                string.Equals(t.Role, "maker", StringComparison.OrdinalIgnoreCase)
            ),
            true
        );
    }
}
