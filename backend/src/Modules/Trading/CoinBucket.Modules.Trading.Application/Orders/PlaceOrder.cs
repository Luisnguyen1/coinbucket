using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using InsufficientFundsError = CoinBucket.Modules.Trading.Domain.InsufficientFundsError;
using OrderRejectReason = CoinBucket.Modules.Trading.Domain.Orders.OrderRejectReason;
using OrderSide = CoinBucket.Modules.Trading.Domain.Orders.OrderSide;
using OrderStatus = CoinBucket.Modules.Trading.Domain.Orders.OrderStatus;
using OrderType = CoinBucket.Modules.Trading.Domain.Orders.OrderType;
using SelfTradePreventionMode = CoinBucket.Modules.Trading.Domain.Orders.SelfTradePreventionMode;
using TimeInForce = CoinBucket.Modules.Trading.Domain.Orders.TimeInForce;

namespace CoinBucket.Modules.Trading.Application.Orders;

/// <summary>Places an order (TRD-002): validate → lock funds → submit to the engine. Amounts are strings (ADR-0005).</summary>
public sealed record PlaceOrderCommand(
    Guid UserId,
    string Pair,
    string Side,
    string Type,
    string? TimeInForce,
    string Quantity,
    string? Price,
    string? StopPrice,
    string? Stp,
    string? ClientOrderId,
    string? IdempotencyKey
) : ICommand<PlacedOrderDto>;

/// <summary>The 202 body of POST /api/trading/orders (pinned FE contract).</summary>
public sealed record PlacedOrderDto(Guid OrderId, string? ClientOrderId, string Pair, string Status, string? Reason);

internal sealed class PlaceOrderValidator : AbstractValidator<PlaceOrderCommand>
{
    public PlaceOrderValidator()
    {
        RuleFor(c => c.Pair).NotEmpty().MaximumLength(TradingPair.SymbolMaxLength).Matches("^[A-Za-z0-9]+$");
        RuleFor(c => c.Side)
            .Must(s => TradingEnumNames.ReadSide(s) is not null)
            .WithMessage("Side must be 'buy' or 'sell'.");
        RuleFor(c => c.Type)
            .Must(t => TradingEnumNames.ReadType(t) is not null)
            .WithMessage("Type must be 'limit' or 'market'.");
        RuleFor(c => c.TimeInForce)
            .Must(t => t is null || TradingEnumNames.ReadTimeInForce(t) is not null)
            .WithMessage("TimeInForce must be 'gtc', 'ioc' or 'fok'.");
        RuleFor(c => c.Stp)
            .Must(s => s is null || TradingEnumNames.ReadStp(s) is not null)
            .WithMessage("Stp must be 'cancelNewest', 'cancelOldest', 'cancelBoth' or 'none'.");
        RuleFor(c => c.Quantity)
            .Must(q => AmountText.TryParse(q, out var v) && v > 0m)
            .WithMessage("Quantity must be a positive decimal string (e.g. '0.001').");
        RuleFor(c => c.Price)
            .Must(p => p is null || (AmountText.TryParse(p, out var v) && v > 0m))
            .WithMessage("Price must be a positive decimal string.");
        RuleFor(c => c.StopPrice)
            .Must(p => p is null || (AmountText.TryParse(p, out var v) && v > 0m))
            .WithMessage("StopPrice must be a positive decimal string.");
        RuleFor(c => c.ClientOrderId)
            .MaximumLength(OrderRecord.ClientOrderIdMaxLength)
            .Matches("^[A-Za-z0-9._-]*$")
            .When(c => !string.IsNullOrEmpty(c.ClientOrderId));
    }
}

/// <summary>
/// Placement orchestration: pair filters (tick/step/minNotional, exact decimal math) → status check →
/// price band (TRD-009) → ledger lock of the exact requirement (sell: base qty; buy limit: qty·price; buy
/// market: worst-walk estimate + slippage buffer) → durable engine submit, then a short await of the engine's
/// first outcome so rejections can be reported synchronously. The projection service settles fills.
/// </summary>
internal sealed class PlaceOrderHandler(
    ITradingDbContext db,
    ILedgerApi ledger,
    ICommandGateway gateway,
    IExchangeMarketData marketData,
    IEngineOutcomeAwaiter outcomeAwaiter,
    TimeProvider time
) : ICommandHandler<PlaceOrderCommand, PlacedOrderDto>
{
    private static readonly TimeSpan OutcomeWaitTimeout = TimeSpan.FromSeconds(2);

    public async Task<Result<PlacedOrderDto>> Handle(PlaceOrderCommand command, CancellationToken cancellationToken)
    {
        var symbol = command.Pair.Trim().ToUpperInvariant();
        // The validator guarantees valid wire names; these throws are unreachable defense in depth.
        var side =
            TradingEnumNames.ReadSide(command.Side)
            ?? throw new ArgumentException("Invalid side; the validator should have caught this.");
        var type =
            TradingEnumNames.ReadType(command.Type)
            ?? throw new ArgumentException("Invalid type; the validator should have caught this.");
        var tif = TradingEnumNames.ReadTimeInForce(command.TimeInForce) ?? TimeInForce.Gtc;
        var stp = TradingEnumNames.ReadStp(command.Stp) ?? SelfTradePreventionMode.CancelNewest;
        var quantity = AmountText.Parse(command.Quantity, "quantity");
        var price = command.Price is null ? (decimal?)null : AmountText.Parse(command.Price, "price");
        var stopPrice = command.StopPrice is null ? (decimal?)null : AmountText.Parse(command.StopPrice, "stopPrice");

        var pair = await db.Pairs.AsNoTracking().SingleOrDefaultAsync(p => p.Symbol == symbol, cancellationToken);
        if (pair is null)
        {
            return TradingErrors.PairNotFound(symbol);
        }

        if (pair.Status != PairStatus.Trading)
        {
            return TradingErrors.PairNotTrading(symbol);
        }

        // --- Pair filters (TRD-001): amounts must be exact multiples; market orders carry no prices.
        if (!AmountText.IsMultipleOf(quantity, pair.StepSize))
        {
            return TradingErrors.InvalidQuantityStep(quantity, pair.StepSize);
        }

        if (type == OrderType.Market && (price is not null || stopPrice is not null || command.TimeInForce is not null))
        {
            return Error.Failure(
                "Trading.MarketOrderFields",
                "Market orders take no price/stopPrice; timeInForce applies to limit orders only."
            );
        }

        if (type == OrderType.StopLimit && (price is null || stopPrice is null))
        {
            return Error.Failure(
                "Trading.StopLimitRequiresPrices",
                "Stop-limit orders require both price and stopPrice."
            );
        }

        if (price is { } limitPrice && !AmountText.IsMultipleOf(limitPrice, pair.TickSize))
        {
            return TradingErrors.InvalidPriceTick(limitPrice, pair.TickSize);
        }

        if (stopPrice is { } trigger && !AmountText.IsMultipleOf(trigger, pair.TickSize))
        {
            return TradingErrors.InvalidPriceTick(trigger, pair.TickSize);
        }

        // --- Required funds (TRD-002): the single lock covering the whole order.
        var lastTrade = marketData.GetLastTradePrice(symbol);
        var requiredAsset = side == OrderSide.Sell ? pair.BaseAsset : pair.QuoteAsset;
        decimal required;
        decimal? notional;
        switch (side, type)
        {
            case (OrderSide.Sell, _):
                required = quantity;
                notional = lastTrade * quantity;
                break;
            case (OrderSide.Buy, OrderType.Limit or OrderType.StopLimit):
                required = quantity * price!.Value;
                notional = required;
                break;
            default: // buy market: worst-walk the asks (the market state includes the slippage buffer)
                var estimate = marketData.EstimateMarketBuyCost(symbol, quantity);
                if (estimate is null)
                {
                    return TradingErrors.CannotEstimateMarketOrder(symbol);
                }

                required = estimate.Value;
                notional = estimate.Value;
                break;
        }

        // Round the lock UP to the ledger asset's precision (qty·price can carry more decimals than the
        // quote asset allows; the ledger rejects unrepresentable amounts).
        required = AmountText.RoundUp(required, side == OrderSide.Sell ? pair.BasePrecision : pair.QuotePrecision);

        if (notional is { } value && value < pair.MinNotional)
        {
            return TradingErrors.BelowMinNotional(pair.MinNotional);
        }

        // --- Price band (TRD-009): limit/stop prices must stay inside the band around the last trade.
        if (lastTrade is { } last)
        {
            if (price is { } p && DeviationExceeds(p, last, pair.BandPercent))
            {
                return TradingErrors.PriceBandExceeded(symbol, pair.BandPercent);
            }

            if (stopPrice is { } sp && DeviationExceeds(sp, last, pair.BandPercent))
            {
                return TradingErrors.PriceBandExceeded(symbol, pair.BandPercent);
            }
        }

        // --- Duplicate client order id (per user): API-level idempotency (TRD-002).
        var clientOrderId = command.ClientOrderId?.Trim() is { Length: > 0 } trimmed ? trimmed : null;
        if (clientOrderId is not null)
        {
            var exists = await db
                .Orders.AsNoTracking()
                .AnyAsync(o => o.UserId == command.UserId && o.ClientOrderId == clientOrderId, cancellationToken);
            if (exists)
            {
                return TradingErrors.DuplicateClientOrderId(clientOrderId);
            }
        }

        var orderId = Guid.CreateVersion7();
        var commandId = Guid.TryParse(command.IdempotencyKey, out var keyGuid) ? keyGuid : Guid.CreateVersion7();

        await ledger.EnsureAccountsAsync(command.UserId, cancellationToken);

        var lockResult = await ledger.LockFundsAsync(
            command.UserId,
            requiredAsset,
            required,
            "Order",
            orderId,
            cancellationToken
        );
        if (lockResult.IsFailure)
        {
            if (lockResult.Error.Code == "Ledger.InsufficientFunds")
            {
                var available = await AvailableOfAsync(ledger, command.UserId, requiredAsset, cancellationToken);
                return new InsufficientFundsError(requiredAsset, required, available);
            }

            return lockResult.Error;
        }

        // Register the outcome waiter BEFORE submitting so the projection can never complete it first.
        outcomeAwaiter.Register(orderId);
        db.Orders.Add(
            OrderRecord.Create(
                orderId,
                command.UserId,
                symbol,
                clientOrderId,
                side,
                type,
                tif,
                stp,
                price,
                stopPrice,
                quantity,
                side == OrderSide.Buy ? required : 0m,
                side == OrderSide.Sell ? required : 0m,
                time.GetUtcNow()
            )
        );
        await db.SaveChangesAsync(cancellationToken);

        var submit = await gateway.SubmitPlaceAsync(
            new PlaceOrderCommandDto(
                symbol,
                command.UserId,
                (Trading.Contracts.OrderSide)side,
                (Trading.Contracts.OrderType)type,
                (Trading.Contracts.TimeInForce)tif,
                quantity,
                price,
                stopPrice,
                (Trading.Contracts.SelfTradePreventionMode)stp,
                orderId,
                clientOrderId,
                commandId
            ),
            cancellationToken
        );
        if (submit.IsFailure)
        {
            // Host-level failure: the command never entered the log — release the lock and mark the row.
            outcomeAwaiter.Abandon(orderId);
            _ = await ledger.UnlockFundsAsync(command.UserId, requiredAsset, null, "Order", orderId, cancellationToken);
            if (await db.Orders.FindAsync([orderId], cancellationToken) is { } row)
            {
                row.Reject(OrderRejectReason.UnknownOrder, time.GetUtcNow());
                await db.SaveChangesAsync(cancellationToken);
            }

            return submit.Error;
        }

        // The command is durable and applied; the outcome event is on the pump. Report rejections inline.
        var outcome = await outcomeAwaiter.WaitForFirstOutcomeAsync(orderId, OutcomeWaitTimeout, cancellationToken);
        if (outcome is { Status: "rejected" } first)
        {
            return Result.Success(new PlacedOrderDto(orderId, clientOrderId, symbol, "rejected", first.Reason));
        }

        return Result.Success(new PlacedOrderDto(orderId, clientOrderId, symbol, "new", null));
    }

    private static bool DeviationExceeds(decimal candidate, decimal reference, decimal bandPercent) =>
        reference != 0m && Math.Abs(candidate - reference) / reference * 100m > bandPercent;

    private static async Task<decimal> AvailableOfAsync(
        ILedgerApi ledgerApi,
        Guid userId,
        string asset,
        CancellationToken ct
    )
    {
        var balances = await ledgerApi.GetBalancesAsync(userId, ct);
        return balances.FirstOrDefault(b => b.AssetCode == asset)?.Available ?? 0m;
    }
}
