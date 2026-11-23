using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Application.Balances;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Ledger.Domain.Accounts;
using CoinBucket.Modules.Ledger.Domain.Entries;

namespace CoinBucket.Modules.Ledger.Application;

/// <summary>
/// <see cref="ILedgerApi"/> implementation: the in-process surface other modules (Trading, Wallet)
/// use to move and read money. Thin — the transactional guarantees live in
/// <see cref="ILedgerPostingService"/>. Never throws for business failures (ADR-0005).
/// </summary>
internal sealed class LedgerApi(
    ILedgerPostingService posting,
    AccountProvisioner provisioner,
    GetBalancesHandler balances
) : ILedgerApi
{
    public Task<Result<LedgerOperationResult>> PostAsync(
        JournalEntryRequest request,
        CancellationToken cancellationToken = default
    ) =>
        posting.PostAsync(
            request.ReferenceType,
            request.ReferenceId,
            ToDomainActor(request.ActorType),
            request.ActorUserId,
            [
                .. request.Postings.Select(p => new PostingLeg(
                    p.OwnerUserId,
                    ToDomainPurpose(p.Purpose),
                    p.AssetCode,
                    p.Amount
                )),
            ],
            request.Memo,
            request.IdempotencyKey,
            cancellationToken
        );

    public Task<Result<LedgerOperationResult>> LockFundsAsync(
        Guid userId,
        string assetCode,
        decimal amount,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken = default
    ) => posting.LockAsync(userId, assetCode, amount, referenceType, referenceId, cancellationToken);

    public Task<Result<LedgerOperationResult>> UnlockFundsAsync(
        Guid userId,
        string assetCode,
        decimal? amount,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken = default
    ) => posting.UnlockAsync(userId, assetCode, amount, referenceType, referenceId, cancellationToken);

    public async Task<IReadOnlyList<BalanceDto>> GetBalancesAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var result = await balances.Handle(new GetBalancesQuery(userId), cancellationToken);
        return result.IsSuccess ? result.Value : [];
    }

    public Task EnsureAccountsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        provisioner.EnsureUserAccountsAsync(userId, cancellationToken);

    private static EntryActorType ToDomainActor(LedgerActorType actor) =>
        actor switch
        {
            LedgerActorType.User => EntryActorType.User,
            LedgerActorType.Admin => EntryActorType.Admin,
            LedgerActorType.System => EntryActorType.System,
            _ => throw new ArgumentOutOfRangeException(nameof(actor), actor, "Unknown actor type."),
        };

    private static AccountPurpose ToDomainPurpose(LedgerAccountPurpose purpose) =>
        purpose switch
        {
            LedgerAccountPurpose.Available => AccountPurpose.Available,
            LedgerAccountPurpose.Locked => AccountPurpose.Locked,
            LedgerAccountPurpose.Fees => AccountPurpose.Fees,
            LedgerAccountPurpose.Revenue => AccountPurpose.Revenue,
            LedgerAccountPurpose.Custody => AccountPurpose.Custody,
            LedgerAccountPurpose.Adjustment => AccountPurpose.Adjustment,
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, "Unknown account purpose."),
        };
}
