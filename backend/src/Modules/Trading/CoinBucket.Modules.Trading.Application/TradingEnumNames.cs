using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.Application;

/// <summary>
/// Wire names of the trading enums: the pinned FE contract uses lowercase camel words ("buy", "limit",
/// "gtc", "cancelNewest"). Centralized so endpoints, hub payloads and validators agree exactly.
/// </summary>
public static class TradingEnumNames
{
    public static string Write(OrderSide side) => side == OrderSide.Buy ? "buy" : "sell";

    public static string Write(OrderType type) =>
        type switch
        {
            OrderType.Limit => "limit",
            OrderType.Market => "market",
            OrderType.StopLimit => "stopLimit",
            _ => type.ToString().ToLowerInvariant(),
        };

    public static string Write(TimeInForce tif) =>
        tif switch
        {
            TimeInForce.Gtc => "gtc",
            TimeInForce.Ioc => "ioc",
            TimeInForce.Fok => "fok",
            TimeInForce.PostOnly => "postOnly",
            _ => tif.ToString().ToLowerInvariant(),
        };

    public static string Write(SelfTradePreventionMode stp) =>
        stp switch
        {
            SelfTradePreventionMode.CancelNewest => "cancelNewest",
            SelfTradePreventionMode.CancelOldest => "cancelOldest",
            SelfTradePreventionMode.CancelBoth => "cancelBoth",
            SelfTradePreventionMode.None => "none",
            _ => stp.ToString().ToLowerInvariant(),
        };

    public static string Write(OrderStatus status) =>
        status switch
        {
            OrderStatus.New => "new",
            OrderStatus.PartiallyFilled => "partiallyFilled",
            OrderStatus.Filled => "filled",
            OrderStatus.Canceled => "canceled",
            OrderStatus.Rejected => "rejected",
            OrderStatus.Expired => "expired",
            OrderStatus.SuspendedPendingTrigger => "pendingTrigger",
            _ => status.ToString().ToLowerInvariant(),
        };

    public static string? Write(OrderRejectReason? reason) =>
        reason is null
            ? null
            : reason.Value switch
            {
                OrderRejectReason.UnknownOrder => "unknownOrder",
                OrderRejectReason.InvalidPrice => "invalidPrice",
                OrderRejectReason.InvalidQuantity => "invalidQuantity",
                OrderRejectReason.MinNotional => "minNotional",
                OrderRejectReason.PostOnlyWouldCross => "postOnlyWouldCross",
                OrderRejectReason.InsufficientLiquidity => "insufficientLiquidity",
                OrderRejectReason.InvalidAmend => "invalidAmend",
                _ => reason.Value.ToString().ToLowerInvariant(),
            };

    public static string? Write(OrderCancelReason? reason) =>
        reason is null
            ? null
            : reason.Value switch
            {
                OrderCancelReason.Requested => "requested",
                OrderCancelReason.IocRemainder => "iocRemainder",
                OrderCancelReason.MarketRemainder => "marketRemainder",
                OrderCancelReason.SelfTrade => "selfTrade",
                _ => reason.Value.ToString().ToLowerInvariant(),
            };

    public static OrderSide? ReadSide(string? text) =>
        string.Equals(text, "buy", StringComparison.OrdinalIgnoreCase) ? OrderSide.Buy
        : string.Equals(text, "sell", StringComparison.OrdinalIgnoreCase) ? OrderSide.Sell
        : null;

    public static OrderType? ReadType(string? text) =>
        string.Equals(text, "limit", StringComparison.OrdinalIgnoreCase) ? OrderType.Limit
        : string.Equals(text, "market", StringComparison.OrdinalIgnoreCase) ? OrderType.Market
        : string.Equals(text, "stopLimit", StringComparison.OrdinalIgnoreCase) ? OrderType.StopLimit
        : null;

    public static TimeInForce? ReadTimeInForce(string? text) =>
        string.Equals(text, "gtc", StringComparison.OrdinalIgnoreCase) ? TimeInForce.Gtc
        : string.Equals(text, "ioc", StringComparison.OrdinalIgnoreCase) ? TimeInForce.Ioc
        : string.Equals(text, "fok", StringComparison.OrdinalIgnoreCase) ? TimeInForce.Fok
        : string.Equals(text, "postOnly", StringComparison.OrdinalIgnoreCase) ? TimeInForce.PostOnly
        : null;

    public static SelfTradePreventionMode? ReadStp(string? text) =>
        string.Equals(text, "cancelNewest", StringComparison.OrdinalIgnoreCase) ? SelfTradePreventionMode.CancelNewest
        : string.Equals(text, "cancelOldest", StringComparison.OrdinalIgnoreCase) ? SelfTradePreventionMode.CancelOldest
        : string.Equals(text, "cancelBoth", StringComparison.OrdinalIgnoreCase) ? SelfTradePreventionMode.CancelBoth
        : string.Equals(text, "none", StringComparison.OrdinalIgnoreCase) ? SelfTradePreventionMode.None
        : null;
}
