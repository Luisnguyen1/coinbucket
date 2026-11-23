using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.PublicApi.Application;

/// <summary>Expected failures of the public API module (API-001/002). Stable codes clients may rely on.</summary>
public static class PublicApiErrors
{
    /// <summary>ErrorType.Validation maps to RFC 7807 400 in the shared result-to-problem conversion.</summary>
    private static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);

    public static Error MissingParameter(string name) =>
        Validation($"PublicApi.Missing{ToUpperFirst(name)}", $"Query parameter '{name}' is required.");

    public static Error InvalidParameter(string name, string detail) =>
        Validation($"PublicApi.Invalid{ToUpperFirst(name)}", detail);

    private static string ToUpperFirst(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToUpperInvariant(name[0]) + name[1..];

    public static Error InvalidSymbol(string symbol) =>
        Validation("Trading.PairNotFound", $"Trading pair '{symbol}' does not exist.");

    public static Error InvalidDepthLimit(int limit) =>
        Validation(
            "PublicApi.InvalidDepthLimit",
            $"Depth limit must be one of 5, 10, 20, 50, 100 (got {limit.ToString(System.Globalization.CultureInfo.InvariantCulture)})."
        );

    public static Error InvalidInterval(string interval) =>
        Validation("PublicApi.InvalidInterval", "Interval must be one of 1m, 5m, 15m, 1h, 4h, 1d.");

    public static Error InvalidSymbolsParameter() =>
        Validation(
            "PublicApi.InvalidSymbols",
            "Parameter 'symbols' must be a comma-separated list of trading symbols, e.g. symbols=BTCUSDT,ETHUSDT."
        );

    public static Error UnknownSymbol(string symbol) =>
        Validation("PublicApi.UnknownSymbol", $"Symbol '{symbol}' is not a known trading pair.");

    public static Error ListenKeyNotFound() =>
        Error.NotFound("PublicApi.ListenKeyNotFound", "The listen key does not exist or has expired.");
}
