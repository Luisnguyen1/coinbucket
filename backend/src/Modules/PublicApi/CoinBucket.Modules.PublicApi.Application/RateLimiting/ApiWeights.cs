namespace CoinBucket.Modules.PublicApi.Application.RateLimiting;

/// <summary>
/// Request weights of the /api/v1 endpoints (API-003), Binance-convention: each endpoint costs a number
/// of weight units against the caller's rolling 1-minute budget (per API key when authenticated, per IP
/// otherwise). Pure data so the table is unit-tested and mirrored 1:1 into docs/public-api.md.
/// </summary>
public static class ApiWeights
{
    /// <summary>Weight of an endpoint not in the table (safety default for anything newly mapped).</summary>
    public const int Default = 1;

    public static readonly IReadOnlyDictionary<string, int> FixedWeights = new Dictionary<string, int>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["GET /api/v1/ping"] = 1,
        ["GET /api/v1/time"] = 1,
        ["GET /api/v1/exchangeInfo"] = 10,
        ["GET /api/v1/trades"] = 10,
        ["GET /api/v1/klines"] = 2,
        ["GET /api/v1/account"] = 10,
        ["GET /api/v1/openOrders"] = 3,
        ["GET /api/v1/historyOrders"] = 10,
        ["GET /api/v1/myTrades"] = 10,
        ["POST /api/v1/order"] = 1,
        ["DELETE /api/v1/order"] = 1,
        ["DELETE /api/v1/openOrders"] = 10,
        ["POST /api/v1/userDataStream"] = 1,
        ["PUT /api/v1/userDataStream"] = 1,
        ["DELETE /api/v1/userDataStream"] = 1,
    };

    /// <summary>Weight of GET /api/v1/ticker/24hr: 2 for one symbol, 40 when all symbols are requested.</summary>
    public const int Ticker24hSingle = 2;

    public const int Ticker24hAll = 40;

    /// <summary>Weight of GET /api/v1/ticker/price: 2 with a symbols list, 4 for all symbols.</summary>
    public const int TickerPriceSelected = 2;

    public const int TickerPriceAll = 4;

    /// <summary>Weight of GET /api/v1/depth per limit bucket (deeper snapshots cost more).</summary>
    public const int DepthUpTo50 = 10;

    public const int Depth100 = 25;

    /// <summary>
    /// Resolves the weight of one request. <paramref name="query"/> carries the first value of each query
    /// parameter (the only inputs that change a weight are depth limit and ticker symbol selection).
    /// </summary>
    public static int Resolve(string method, string path, IReadOnlyDictionary<string, string?> query)
    {
        if (path.Equals("/api/v1/depth", StringComparison.OrdinalIgnoreCase))
        {
            if (int.TryParse(query.GetValueOrDefault("limit"), out var limit) && limit > 50)
            {
                return Depth100;
            }

            return DepthUpTo50;
        }

        if (path.Equals("/api/v1/ticker/24hr", StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrWhiteSpace(query.GetValueOrDefault("symbol")) ? Ticker24hAll : Ticker24hSingle;
        }

        if (path.Equals("/api/v1/ticker/price", StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrWhiteSpace(query.GetValueOrDefault("symbols")) ? TickerPriceAll : TickerPriceSelected;
        }

        return FixedWeights.GetValueOrDefault($"{method.ToUpperInvariant()} {path}", Default);
    }
}
