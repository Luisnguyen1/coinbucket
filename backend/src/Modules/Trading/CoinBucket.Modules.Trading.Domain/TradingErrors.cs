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
}
