using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Ledger.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Ledger.Application.Balances;

public sealed record GetBalancesQuery(Guid UserId) : IQuery<IReadOnlyList<BalanceDto>>;

/// <summary>Returns the user's available/locked balance per active asset (zeros included).</summary>
internal sealed class GetBalancesHandler(ILedgerDbContext db, AccountProvisioner provisioner)
    : IQueryHandler<GetBalancesQuery, IReadOnlyList<BalanceDto>>
{
    public async Task<Result<IReadOnlyList<BalanceDto>>> Handle(
        GetBalancesQuery query,
        CancellationToken cancellationToken
    )
    {
        await provisioner.EnsureUserAccountsAsync(query.UserId, cancellationToken);

        var balances = await db
            .Accounts.AsNoTracking()
            .Where(a => a.OwnerUserId == query.UserId && a.Purpose == AccountPurpose.Available)
            .OrderBy(a => a.AssetCode)
            .ToDictionaryAsync(a => a.AssetCode, a => a.Balance, cancellationToken);

        var locked = await db
            .Accounts.AsNoTracking()
            .Where(a => a.OwnerUserId == query.UserId && a.Purpose == AccountPurpose.Locked)
            .ToDictionaryAsync(a => a.AssetCode, a => a.Balance, cancellationToken);

        return Result.Success(
            (IReadOnlyList<BalanceDto>)
                [
                    .. balances.Select(available => new BalanceDto(
                        available.Key,
                        available.Value,
                        locked.GetValueOrDefault(available.Key)
                    )),
                ]
        );
    }
}
