using CoinBucket.Modules.Trading.Application;
using CoinBucket.Modules.Trading.Application.Orders;
using CoinBucket.Modules.Trading.Application.Trades;

namespace CoinBucket.Modules.PublicApi.Infrastructure.Endpoints;

// ---------------------------------------------------------------------------------------------
// Wire shapes of /api/v1 (API-001), Binance-convention names. Deviations from Binance, all documented
// in docs/public-api.md: numeric ids are GUID strings (our engine ids are GUIDs), amounts are always
// strings (ADR-0005), stop-limit type is "STOP_LIMIT" and pending-trigger status is "PENDING_TRIGGER".
// ---------------------------------------------------------------------------------------------

/// <summary>GET /api/v1/time.</summary>
public sealed record ServerTimeDto(long ServerTime);

/// <summary>One entry of GET /api/v1/exchangeInfo's symbols array.</summary>
public sealed record ExchangeInfoSymbolDto(
    string Symbol,
    string Status,
    string BaseAsset,
    string QuoteAsset,
    string TickSize,
    string StepSize,
    string MinNotional,
    string[] Permissions
);

public sealed record ExchangeInfoDto(IReadOnlyList<ExchangeInfoSymbolDto> Symbols);

/// <summary>GET /api/v1/depth; bids descend, asks ascend, entries are [price, qty] strings.</summary>
public sealed record DepthV1Dto(long LastUpdateId, string[][] Bids, string[][] Asks);

/// <summary>One entry of GET /api/v1/trades; id is the engine trade id (GUID string).</summary>
public sealed record TradeV1Dto(string Id, string Price, string Qty, bool IsBuyerMaker, long Time);

/// <summary>GET /api/v1/ticker/24hr for one symbol (or an array over all symbols when symbol is omitted).</summary>
public sealed record Ticker24hV1Dto(
    string Symbol,
    string? LastPrice,
    string? PriceChangePercent,
    string? HighPrice,
    string? LowPrice,
    string Volume,
    string QuoteVolume,
    string? BidPrice,
    string? AskPrice
);

/// <summary>GET /api/v1/ticker/price entry.</summary>
public sealed record TickerPriceV1Dto(string Symbol, string Price);

/// <summary>GET /api/v1/account.</summary>
public sealed record AccountV1Dto(IReadOnlyList<AccountBalanceV1Dto> Balances);

public sealed record AccountBalanceV1Dto(string Asset, string Free, string Locked);

/// <summary>GET /api/v1/openOrders and /api/v1/historyOrders entry (Binance order report names).</summary>
public sealed record OrderV1Dto(
    string Symbol,
    Guid OrderId,
    string? ClientOrderId,
    string Price,
    string StopPrice,
    string OrigQty,
    string ExecutedQty,
    string CumulativeQuoteQty,
    string Status,
    string Type,
    string Side,
    string TimeInForce,
    long Time,
    long UpdateTime
);

/// <summary>GET /api/v1/myTrades entry.</summary>
public sealed record MyTradeV1Dto(
    Guid Id,
    Guid OrderId,
    string Price,
    string Qty,
    string QuoteQty,
    string Commission,
    string CommissionAsset,
    long Time,
    bool IsBuyerMaker,
    bool IsBestMatch
);

/// <summary>202 body of POST /api/v1/order.</summary>
public sealed record PlacedOrderV1Dto(
    string Symbol,
    Guid OrderId,
    string? ClientOrderId,
    string Status,
    string? Reason
);

/// <summary>Body of DELETE /api/v1/order (cancel ack; final state arrives on the user stream).</summary>
public sealed record CanceledOrderV1Dto(string Symbol, Guid OrderId, string? ClientOrderId, string Status);

/// <summary>GET /api/v1/userDataStream body (POST only; PUT/DELETE return an empty object).</summary>
public sealed record ListenKeyDto(string ListenKey);

/// <summary>Maps Trading's wire names (lowercase camel) to the v1 conventions (Binance uppercase).</summary>
internal static class V1Mapping
{
    public static OrderV1Dto ToV1(this OrderDto o)
    {
        var filled = AmountText.Parse(o.FilledQuantity, "filledQuantity");
        var avg = o.AvgFillPrice is null ? 0m : AmountText.Parse(o.AvgFillPrice, "avgFillPrice");
        return new OrderV1Dto(
            o.Pair,
            o.OrderId,
            o.ClientOrderId,
            o.Price ?? "0",
            o.StopPrice ?? "0",
            o.Quantity,
            o.FilledQuantity,
            AmountText.Format(filled * avg),
            OrderStatus(o.Status),
            OrderType(o.Type),
            Side(o.Side),
            TimeInForce(o.TimeInForce),
            o.CreatedAt.ToUnixTimeMilliseconds(),
            o.UpdatedAt.ToUnixTimeMilliseconds()
        );
    }

    public static string OrderStatus(string status) =>
        status switch
        {
            "new" => "NEW",
            "partiallyFilled" => "PARTIALLY_FILLED",
            "filled" => "FILLED",
            "canceled" => "CANCELED",
            "rejected" => "REJECTED",
            "expired" => "EXPIRED",
            "pendingTrigger" => "PENDING_TRIGGER",
            _ => status.ToUpperInvariant(),
        };

    public static string OrderType(string type) =>
        type switch
        {
            "limit" => "LIMIT",
            "market" => "MARKET",
            "stopLimit" => "STOP_LIMIT",
            _ => type.ToUpperInvariant(),
        };

    public static string Side(string side) => side.ToUpperInvariant();

    public static string TimeInForce(string tif) => tif.ToUpperInvariant();

    /// <summary>Aggressor side → Binance's isBuyerMaker (the buyer was the passive side).</summary>
    public static bool IsBuyerMaker(string aggressorSide) =>
        !string.Equals(aggressorSide, "buy", StringComparison.OrdinalIgnoreCase);

    /// <summary>The user's own perspective on a fill → isBuyerMaker for myTrades.</summary>
    public static bool IsBuyerMakerFromPerspective(string mySide, bool iAmMaker) =>
        string.Equals(mySide, "buy", StringComparison.OrdinalIgnoreCase) == iAmMaker;
}
