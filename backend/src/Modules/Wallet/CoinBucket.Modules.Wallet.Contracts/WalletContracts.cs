using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Wallet.Contracts;

/// <summary>
/// Published by the Wallet reconciliation job (RCN-001) when the simulated custody provider's balance
/// for an asset does not match the ledger expectation. Critical: customer funds may not be fully
/// backed; halt affected-asset movements and investigate before resuming.
/// </summary>
public sealed record WalletReconciliationDriftedIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    string AssetCode,
    decimal CustodyBalance,
    decimal LedgerBalance,
    decimal Drift,
    DateTimeOffset CheckedAt
) : IIntegrationEvent;
