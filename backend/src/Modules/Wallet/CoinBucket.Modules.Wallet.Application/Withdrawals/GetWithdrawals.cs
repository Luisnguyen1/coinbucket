using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain.Withdrawals;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Withdrawals;

public sealed record GetWithdrawalsQuery(Guid UserId, string? Status = null) : IQuery<IReadOnlyList<WithdrawalDto>>;

/// <summary>The caller's own withdrawals (CUS-005), newest first, optionally filtered by status.</summary>
internal sealed class GetWithdrawalsHandler(IWalletDbContext db)
    : IQueryHandler<GetWithdrawalsQuery, IReadOnlyList<WithdrawalDto>>
{
    public async Task<Result<IReadOnlyList<WithdrawalDto>>> Handle(
        GetWithdrawalsQuery query,
        CancellationToken cancellationToken
    )
    {
        var status = ParseStatus(query.Status);
        if (status is { Invalid: true })
        {
            return InvalidStatusError();
        }

        var withdrawals = db.Withdrawals.AsNoTracking().Where(w => w.UserId == query.UserId);
        if (status is { Value: not null })
        {
            withdrawals = withdrawals.Where(w => w.Status == status.Value);
        }

        // ToDto is a plain method, so materialize first and map in memory (read-side is small + paged).
        var rows = await withdrawals
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.Id)
            .ToListAsync(cancellationToken);

        return Result.Success((IReadOnlyList<WithdrawalDto>)[.. rows.Select(CreateWithdrawalHandler.ToDto)]);
    }

    internal static (WithdrawalStatus? Value, bool Invalid) ParseStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return (null, false);
        }

        return Enum.TryParse<WithdrawalStatus>(status.Trim(), ignoreCase: true, out var parsed)
            ? (parsed, false)
            : (null, true);
    }

    internal static Error InvalidStatusError() =>
        Error.Failure(
            "Wallet.InvalidWithdrawalStatus",
            "Status must be one of: PendingReview, AwaitingSecondApproval, Approved, Broadcasting, Confirmed, Rejected."
        );
}

public sealed record GetWithdrawalQueueQuery(string? Status = null, int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<WithdrawalDto>>;

/// <summary>The admin review queue (CUS-006): all withdrawals, optionally filtered by status.</summary>
internal sealed class GetWithdrawalQueueHandler(IWalletDbContext db)
    : IQueryHandler<GetWithdrawalQueueQuery, PagedResult<WithdrawalDto>>
{
    public async Task<Result<PagedResult<WithdrawalDto>>> Handle(
        GetWithdrawalQueueQuery query,
        CancellationToken cancellationToken
    )
    {
        var status = GetWithdrawalsHandler.ParseStatus(query.Status);
        if (status is { Invalid: true })
        {
            return Result.Failure<PagedResult<WithdrawalDto>>(GetWithdrawalsHandler.InvalidStatusError());
        }

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var withdrawals = db.Withdrawals.AsNoTracking();
        if (status is { Value: not null })
        {
            withdrawals = withdrawals.Where(w => w.Status == status.Value);
        }

        var total = await withdrawals.CountAsync(cancellationToken);
        var rows = await withdrawals
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return Result.Success(
            new PagedResult<WithdrawalDto>([.. rows.Select(CreateWithdrawalHandler.ToDto)], page, pageSize, total)
        );
    }
}
