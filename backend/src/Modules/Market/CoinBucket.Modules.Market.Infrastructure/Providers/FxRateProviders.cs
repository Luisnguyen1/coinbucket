using System.Net.Http.Json;
using CoinBucket.Modules.Market.Application.Abstractions;

namespace CoinBucket.Modules.Market.Infrastructure.Providers;

/// <summary>
/// Live FX rates from open.er-api.com (free, no API key): {base:"USD", rates:{...}}. Every response is
/// "units per 1 USD", exactly what the rates table stores. Failures propagate; the worker falls back to
/// <see cref="FixedFxRateProvider"/> so the site keeps working offline.
/// </summary>
internal sealed class ErApiFxRateProvider(HttpClient httpClient) : IFxRateProvider
{
    private sealed record ErApiRates(string Result, IReadOnlyDictionary<string, decimal> Rates);

    public async Task<IReadOnlyDictionary<string, decimal>> GetRatesPerUsdAsync(CancellationToken cancellationToken)
    {
        var response = await httpClient.GetFromJsonAsync<ErApiRates>("", cancellationToken);
        if (response?.Result is not "success" || response.Rates is null || response.Rates.Count == 0)
        {
            throw new InvalidOperationException("FX rate provider returned an unsuccessful response.");
        }

        return response.Rates;
    }
}

/// <summary>
/// Fixed offline fallback rates (units per 1 USD) used when the Simulated provider is selected or when the
/// live API is unreachable. Close to typical 2026 values; only used for display conversion.
/// </summary>
internal sealed class FixedFxRateProvider : IFxRateProvider
{
    private static readonly IReadOnlyDictionary<string, decimal> Rates = new Dictionary<string, decimal>
    {
        ["USD"] = 1m,
        ["EUR"] = 0.92m,
        ["VND"] = 25_400m,
        ["GBP"] = 0.79m,
        ["JPY"] = 152m,
    };

    public Task<IReadOnlyDictionary<string, decimal>> GetRatesPerUsdAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Rates);
}
