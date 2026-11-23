using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Market.Contracts;
using CoinBucket.Modules.Trading.Application.Abstractions;

namespace CoinBucket.Modules.Trading.Application.Assets;

public sealed record AssetBalanceDto(string AssetCode, string Available, string Locked, string EstimatedUsd);

/// <summary>The /api/trading/my/assets response (TUI-004-BE): balances plus USD valuation via the Market module.</summary>
public sealed record MyAssetsDto(
    IReadOnlyList<AssetBalanceDto> Balances,
    string EstimatedUsdTotal,
    IReadOnlyDictionary<string, string> EstimatedUsdPerAsset
);

public sealed record GetMyAssetsQuery(Guid UserId) : IQuery<MyAssetsDto>;

internal sealed class GetMyAssetsHandler(ILedgerApi ledger, IMarketApi market)
    : IQueryHandler<GetMyAssetsQuery, MyAssetsDto>
{
    public async Task<Result<MyAssetsDto>> Handle(GetMyAssetsQuery query, CancellationToken cancellationToken)
    {
        await ledger.EnsureAccountsAsync(query.UserId, cancellationToken);
        var balances = await ledger.GetBalancesAsync(query.UserId, cancellationToken);

        var prices = await market.GetPricesBySymbolUsdAsync([.. balances.Select(b => b.AssetCode)], cancellationToken);

        var perAsset = new Dictionary<string, string>();
        var rows = new List<AssetBalanceDto>(balances.Count);
        decimal total = 0m;
        foreach (var balance in balances)
        {
            prices.TryGetValue(balance.AssetCode, out var price); // missing symbols price at 0
            var estimated = (balance.Available + balance.Locked) * price;
            total += estimated;
            perAsset[balance.AssetCode] = AmountText.Format(estimated);
            rows.Add(
                new AssetBalanceDto(
                    balance.AssetCode,
                    AmountText.Format(balance.Available),
                    AmountText.Format(balance.Locked),
                    AmountText.Format(estimated)
                )
            );
        }

        return Result.Success(new MyAssetsDto(rows, AmountText.Format(total), perAsset));
    }
}
