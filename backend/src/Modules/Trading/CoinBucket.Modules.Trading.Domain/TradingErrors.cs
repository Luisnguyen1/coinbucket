using System.Globalization;
using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Trading.Domain;

/// <summary>
/// Expected failures of the engine host boundary (the engine core itself reports business rejections as
/// OrderRejected events, not Results). Stable codes clients may rely on.
/// </summary>
public static class TradingErrors
{
    public static Error PairNotRegistered(string pair) =>
        Error.Failure("Trading.PairNotRegistered", $"Trading pair '{pair}' is not registered with the engine.");

    public static Error InvalidAmountScaling(string field, string pair) =>
        Error.Failure(
            "Trading.InvalidAmountScaling",
            $"Field '{field}' cannot be represented exactly with the filters configured for pair '{pair}'."
        );

    public static Error PairHalted(string pair) =>
        Error.Failure(
            "Trading.PairHalted",
            $"The command log append for pair '{pair}' failed and the pair loop is halted; commands are rejected until restart."
        );

    public static Error EngineShuttingDown(string pair) =>
        Error.Failure(
            "Trading.EngineShuttingDown",
            $"The trading engine is shutting down; pair '{pair}' no longer accepts commands."
        );

    public static Error CommandLogAppendFailed(string pair, string detail) =>
        Error.Failure(
            "Trading.CommandLogAppendFailed",
            $"Durably appending to the command log for pair '{pair}' failed: {detail}"
        );

    // --- API-facing failures (TRD-001/002/005/008/009) ---

    public static Error PairNotFound(string pair) =>
        Error.NotFound("Trading.PairNotFound", $"Trading pair '{pair}' does not exist.");

    public static Error PairNotTrading(string pair) =>
        Error.Failure("Trading.PairNotTrading", $"Trading pair '{pair}' is halted; orders are not accepted.");

    public static Error DuplicatePair(string pair) =>
        Error.Conflict("Trading.DuplicatePair", $"Trading pair '{pair}' already exists.");

    public static Error DuplicateClientOrderId(string clientOrderId) =>
        Error.Conflict(
            "Trading.DuplicateClientOrderId",
            $"An order with clientOrderId '{clientOrderId}' already exists."
        );

    public static Error InvalidPriceTick(decimal price, decimal tickSize) =>
        Error.Failure(
            "Trading.InvalidPriceTick",
            $"Price {price.ToString("G", CultureInfo.InvariantCulture)} is not a multiple of the tick size {tickSize.ToString("G", CultureInfo.InvariantCulture)}."
        );

    public static Error InvalidQuantityStep(decimal quantity, decimal stepSize) =>
        Error.Failure(
            "Trading.InvalidQuantityStep",
            $"Quantity {quantity.ToString("G", CultureInfo.InvariantCulture)} is not a multiple of the step size {stepSize.ToString("G", CultureInfo.InvariantCulture)}."
        );

    public static Error BelowMinNotional(decimal minNotional) =>
        Error.Failure(
            "Trading.BelowMinNotional",
            $"Order value is below the minimum notional of {minNotional.ToString("G", CultureInfo.InvariantCulture)}."
        );

    public static Error PriceBandExceeded(string pair, decimal bandPercent) =>
        Error.Failure(
            "Trading.PriceBandExceeded",
            $"The order price for '{pair}' is outside the {bandPercent.ToString("G", CultureInfo.InvariantCulture)}% band around the last trade price."
        );

    public static Error CannotEstimateMarketOrder(string pair) =>
        Error.Failure(
            "Trading.CannotEstimateMarketOrder",
            $"Cannot estimate the cost of a market order on '{pair}': the book is empty and no last trade price exists."
        );

    public static Error OrderNotFound(Guid orderId) =>
        Error.NotFound("Trading.OrderNotFound", $"Order '{orderId}' does not exist.");

    public static Error OrderNotOpen(Guid orderId) =>
        Error.Failure("Trading.OrderNotOpen", $"Order '{orderId}' is no longer open.");

    public static Error OrderNotAmendable(Guid orderId) =>
        Error.Failure("Trading.OrderNotAmendable", $"Order '{orderId}' cannot be amended (limit orders only).");

    public static Error InvalidAmendQuantity(decimal newQuantity, decimal filledQuantity) =>
        Error.Failure(
            "Trading.InvalidAmendQuantity",
            $"Amend quantity {newQuantity.ToString("G", CultureInfo.InvariantCulture)} must be at least the filled quantity {filledQuantity.ToString("G", CultureInfo.InvariantCulture)} and below the current quantity (amend-down only)."
        );

    public static Error AssetNotTraded(string assetCode) =>
        Error.NotFound("Trading.AssetNotTraded", $"Asset '{assetCode}' is not traded on any pair.");

    // --- ADX-002: vận hành sàn ---

    public static Error TradeNotFound(Guid tradeId) =>
        Error.NotFound("Trading.TradeNotFound", $"Trade '{tradeId}' does not exist.");

    public static Error SettlementFailed(Guid tradeId) =>
        Error.Failure(
            "Trading.SettlementFailed",
            $"Settlement of trade '{tradeId}' still failed; the background retry worker keeps sweeping it."
        );

    public static Error RetryReasonRequired() =>
        new(
            "Trading.RetryReasonRequired",
            "A reason of at least 10 characters is required when retrying a settlement.",
            ErrorType.Validation
        );

    public static Error RetryReasonTooLong(int maxLength) =>
        new(
            "Trading.RetryReasonTooLong",
            $"The retry reason must be at most {maxLength} characters.",
            ErrorType.Validation
        );

    // --- PRD-001: convert (instant swap) ---

    public static Error ConvertSameAsset(string assetCode) =>
        Error.Failure("Trading.ConvertSameAsset", $"From and to asset are both '{assetCode}'.");

    public static Error ConvertRouteNotFound(string fromAsset, string toAsset) =>
        Error.NotFound(
            "Trading.ConvertRouteNotFound",
            $"No direct pair or USDT-routed path converts '{fromAsset}' to '{toAsset}'."
        );

    public static Error ConvertBookUnavailable(string pair) =>
        Error.Failure(
            "Trading.ConvertBookUnavailable",
            $"The order book for '{pair}' has no liquidity and no last trade price; cannot price the conversion."
        );

    public static Error ConvertAmountNotStepAligned(decimal amount, decimal stepSize) =>
        Error.Failure(
            "Trading.ConvertAmountNotAligned",
            $"Amount {amount.ToString("G", CultureInfo.InvariantCulture)} is not a multiple of the pair's step size {stepSize.ToString("G", CultureInfo.InvariantCulture)}."
        );

    public static Error ConvertBelowMinimum() =>
        Error.Failure("Trading.ConvertBelowMinimum", "The conversion rounds below the pair's minimum order size.");

    public static Error ConvertQuoteNotFound(Guid quoteId) =>
        Error.NotFound("Trading.ConvertQuoteNotFound", $"Convert quote '{quoteId}' does not exist.");

    public static Error ConvertQuoteExpired(Guid quoteId) =>
        Error.Failure("Trading.ConvertQuoteExpired", $"Convert quote '{quoteId}' has expired; request a new quote.");

    public static Error ConvertQuoteInProgress(Guid quoteId) =>
        Error.Conflict(
            "Trading.ConvertQuoteInProgress",
            $"Convert quote '{quoteId}' is already being executed. Retry shortly for the result."
        );

    public static Error ConvertSlippageExceeded(decimal tolerancePercent) =>
        Error.Failure(
            "Trading.ConvertSlippageExceeded",
            $"The price moved more than {tolerancePercent.ToString("G", CultureInfo.InvariantCulture)}% since the quote; request a new quote."
        );

    public static Error ConvertIncomplete(string detail) =>
        Error.Failure(
            "Trading.ConvertIncomplete",
            $"The conversion could not complete: {detail} Any unconverted funds remain available on your balance."
        );
}

/// <summary>
/// Insufficient balance detail for order placement (TRD-002): surfaced as 400 <c>Trading.InsufficientFunds</c>
/// problem details with asset/required/available extension fields so the UI can explain the rejection.
/// </summary>
public sealed record InsufficientFundsError(string Asset, decimal Required, decimal Available)
    : Error(
        "Trading.InsufficientFunds",
        $"Insufficient {Asset}: required {Required.ToString("G", CultureInfo.InvariantCulture)}, available {Available.ToString("G", CultureInfo.InvariantCulture)}.",
        ErrorType.Validation
    );
