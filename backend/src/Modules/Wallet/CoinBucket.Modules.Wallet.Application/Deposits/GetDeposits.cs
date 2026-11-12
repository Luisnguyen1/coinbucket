using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain;
using CoinBucket.Modules.Wallet.Domain.Deposits;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Deposits;

public sealed record GetDepositsQuery(Guid UserId, string? Status = null) : IQuery<IReadOnlyList<DepositDto>>;

/// <summary>The caller's deposit history (CUS-004), newest first, optionally filtered by status
/// (Pending | Confirmed | Credited — case-insensitive).</summary>
internal sealed class GetDepositsHandler(IWalletDbContext db)
    : IQueryHandler<GetDepositsQuery, IReadOnlyList<DepositDto>>
{
    public async Task<Result<IReadOnlyList<DepositDto>>> Handle(
        GetDepositsQuery query,
        CancellationToken cancellationToken
    )
    {
        var deposits = db.Deposits.AsNoTracking().Where(d => d.UserId == query.UserId);

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (!Enum.TryParse<DepositStatus>(query.Status.Trim(), ignoreCase: true, out var status))
            {
                return Error.Failure(
                    "Wallet.InvalidDepositStatus",
                    "Status must be one of: Pending, Confirmed, Credited."
                );
            }

            deposits = deposits.Where(d => d.Status == status);
        }

        var list = await deposits
            .OrderByDescending(d => d.DetectedAt)
            .ThenByDescending(d => d.Id)
            .Select(d => new DepositDto(
                d.Id,
                d.NetworkCode,
                d.AssetCode,
                d.Amount,
                d.TxHash,
                d.Confirmations,
                d.RequiredConfirmations,
                d.Status.ToString(),
                d.DetectedAt,
                d.CreditedAt
            ))
            .ToListAsync(cancellationToken);

        return Result.Success((IReadOnlyList<DepositDto>)list);
    }
}
