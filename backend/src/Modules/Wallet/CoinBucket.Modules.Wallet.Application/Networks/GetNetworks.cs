using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Networks;

public sealed record GetNetworksQuery : IQuery<IReadOnlyList<NetworkDto>>;

/// <summary>
/// The public chain &amp; asset registry (CUS-002): every active network with the assets enabled on it.
/// Both the network-level and the asset-level toggles must allow a direction for it to show as enabled.
/// </summary>
internal sealed class GetNetworksHandler(IWalletDbContext db)
    : IQueryHandler<GetNetworksQuery, IReadOnlyList<NetworkDto>>
{
    public async Task<Result<IReadOnlyList<NetworkDto>>> Handle(
        GetNetworksQuery query,
        CancellationToken cancellationToken
    )
    {
        var mappings = await db
            .AssetNetworks.AsNoTracking()
            .Where(an => an.DepositEnabled || an.WithdrawEnabled)
            .Join(
                db.Networks.AsNoTracking().Where(n => n.IsActive),
                an => an.NetworkCode,
                n => n.Code,
                (an, n) =>
                    new
                    {
                        n.Code,
                        n.Name,
                        NetworkDepositEnabled = n.DepositEnabled,
                        NetworkWithdrawEnabled = n.WithdrawEnabled,
                        n.ConfirmationsRequired,
                        n.WithdrawFee,
                        n.MinWithdrawAmount,
                        an.AssetCode,
                        AssetDepositEnabled = an.DepositEnabled,
                        AssetWithdrawEnabled = an.WithdrawEnabled,
                    }
            )
            .OrderBy(row => row.Code)
            .ThenBy(row => row.AssetCode)
            .ToListAsync(cancellationToken);

        var networks = mappings
            .GroupBy(row => (row.Code, row.Name))
            .Select(group => new NetworkDto(
                group.Key.Code,
                group.Key.Name,
                [
                    .. group.Select(row => new NetworkAssetDto(
                        row.AssetCode,
                        row.MinWithdrawAmount,
                        row.WithdrawFee,
                        row.ConfirmationsRequired,
                        row.NetworkDepositEnabled && row.AssetDepositEnabled,
                        row.NetworkWithdrawEnabled && row.AssetWithdrawEnabled
                    )),
                ]
            ))
            .ToList();

        return Result.Success((IReadOnlyList<NetworkDto>)networks);
    }
}
