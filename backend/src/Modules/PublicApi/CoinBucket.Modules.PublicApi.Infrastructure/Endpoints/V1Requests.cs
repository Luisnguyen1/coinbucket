using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.PublicApi.Application;
using CoinBucket.Modules.Trading.Application.MarketData;
using Microsoft.AspNetCore.Http;

namespace CoinBucket.Modules.PublicApi.Infrastructure.Endpoints;

/// <summary>Shared request normalization of the /api/v1 endpoints (API-001).</summary>
internal static class V1Requests
{
    public static readonly int[] DepthLimits = [5, 10, 20, 50, 100];

    /// <summary>Kline intervals → bucket length in milliseconds (also the canonical validation set).</summary>
    public static readonly IReadOnlyDictionary<string, long> IntervalMilliseconds = new Dictionary<string, long>(
        StringComparer.Ordinal
    )
    {
        ["1m"] = 60_000,
        ["5m"] = 300_000,
        ["15m"] = 900_000,
        ["1h"] = 3_600_000,
        ["4h"] = 14_400_000,
        ["1d"] = 86_400_000,
    };

    /// <summary>
    /// Requires the symbol parameter and checks it against the live pair list, reusing Trading's
    /// PairNotFound code so clients see one stable symbol error across both APIs.
    /// </summary>
    public static async Task<Result<string>> NormalizeSymbolAsync(
        string? symbol,
        IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>> pairs,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(symbol))
        {
            return PublicApiErrors.MissingParameter("symbol");
        }

        var normalized = symbol.Trim().ToUpperInvariant();
        var list = await pairs.Handle(new GetPublicPairsQuery(), cancellationToken);
        return list.IsSuccess && list.Value.Any(p => p.Symbol == normalized)
            ? Result.Success(normalized)
            : PublicApiErrors.InvalidSymbol(normalized);
    }

    public static IResult ToProblem(Error error) => error.ToProblem();
}
