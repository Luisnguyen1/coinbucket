namespace CoinBucket.Modules.Trading.Domain.Orders;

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
    /// <summary>Good-til-canceled: unmatched remainder rests on the book.</summary>
    Gtc = 1,

    /// <summary>Immediate-or-cancel: fill whatever crosses now, cancel the remainder.</summary>
    Ioc = 2,

    /// <summary>Fill-or-kill: fill the entire quantity against the book or reject atomically (no partial fills).</summary>
    Fok = 3,

    /// <summary>Resting-only: reject at placement if the order would cross the book.</summary>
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

    /// <summary>Stop-limit parked until the last trade price reaches its trigger.</summary>
    SuspendedPendingTrigger = 7,
}

public enum SelfTradePreventionMode
{
    /// <summary>Cancel the incoming (newest/taker) order when it would match a resting own order.</summary>
    CancelNewest = 1,

    /// <summary>Cancel the resting (oldest/maker) order and continue matching past it.</summary>
    CancelOldest = 2,

    /// <summary>Cancel both the incoming and the resting order.</summary>
    CancelBoth = 3,

    /// <summary>Allow self trades (a user may trade against their own resting order).</summary>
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
