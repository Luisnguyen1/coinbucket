namespace CoinBucket.Modules.Wallet.Application.Abstractions;

/// <summary>A freshly generated deposit address (CUS-003). Memo only for tag-based networks.</summary>
public sealed record GeneratedAddress(string Address, string? Memo);

/// <summary>Status of a broadcast transaction as reported by the custody provider.</summary>
public enum CustodyTransactionStatus
{
    Pending = 0,
    Confirmed = 1,
    Failed = 2,
}

/// <summary>
/// The custody adapter port (ADR-0007): the ONLY place chain-specific behavior lives. The simulated
/// implementation (night build) keeps everything in-process; swapping in Fireblocks/BitGo replaces the
/// implementation, not the ledger legs, confirmation tracking or the review flow.
/// </summary>
public interface ICustodyProvider
{
    /// <summary>Deterministically derives (in simulation) a per-user deposit address for a network.</summary>
    Task<GeneratedAddress> GenerateAddressAsync(
        Guid userId,
        string networkCode,
        CancellationToken cancellationToken = default
    );

    /// <summary>Signs and broadcasts a withdrawal; returns the on-chain transaction hash.</summary>
    Task<string> BroadcastWithdrawalAsync(
        Guid withdrawalId,
        string networkCode,
        string assetCode,
        decimal amount,
        string address,
        string? memo,
        CancellationToken cancellationToken = default
    );

    /// <summary>Current confirmation state of a broadcast transaction.</summary>
    Task<CustodyTransactionStatus> GetTransactionStatusAsync(
        string networkCode,
        string txHash,
        CancellationToken cancellationToken = default
    );
}
