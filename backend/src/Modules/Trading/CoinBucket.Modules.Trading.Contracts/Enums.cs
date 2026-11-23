namespace CoinBucket.Modules.Trading.Contracts;

// Enums mirror the engine's domain enums one-to-one (same names and values). They live here so consumers
// never reference Trading's internals; the host maps between the two at the boundary.

public enum OrderSide
{
    Buy = 1,
    Sell = 2,
}

public enum OrderType
{
    Limit = 1,
    Market = 2,
    StopLimit = 3,
}

public enum TimeInForce
{
    Gtc = 1,
    Ioc = 2,
    Fok = 3,
    PostOnly = 4,
}

public enum OrderStatus
{
    New = 1,
    PartiallyFilled = 2,
    Filled = 3,
    Canceled = 4,
    Rejected = 5,
    Expired = 6,
    SuspendedPendingTrigger = 7,
}

public enum SelfTradePreventionMode
{
    CancelNewest = 1,
    CancelOldest = 2,
    CancelBoth = 3,
    None = 4,
}

public enum OrderRejectReason
{
    UnknownOrder = 1,
    InvalidPrice = 2,
    InvalidQuantity = 3,
    MinNotional = 4,
    PostOnlyWouldCross = 5,
    InsufficientLiquidity = 6,
    InvalidAmend = 7,
}

public enum OrderCancelReason
{
    Requested = 1,
    IocRemainder = 2,
    MarketRemainder = 3,
    SelfTrade = 4,
}
