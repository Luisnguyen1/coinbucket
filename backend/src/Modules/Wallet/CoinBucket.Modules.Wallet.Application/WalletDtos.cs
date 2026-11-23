namespace CoinBucket.Modules.Wallet.Application;

/// <summary>Wallet DTOs. Money crosses the API boundary per ADR-0005: request bodies carry strings,
/// responses carry exact decimals (JSON numbers, scale-normalized by the API's serializer).</summary>
/// <summary>One network with the assets enabled on it (CUS-002 public registry view).</summary>
public sealed record NetworkAssetDto(
    string AssetCode,
    decimal MinWithdraw,
    decimal WithdrawFee,
    int Confirmations,
    bool DepositEnabled,
    bool WithdrawEnabled
);

public sealed record NetworkDto(string Code, string Name, IReadOnlyList<NetworkAssetDto> Assets);

/// <summary>The caller's deposit address on one network (CUS-003).</summary>
public sealed record DepositAddressDto(string Network, string Address, string? Memo);

/// <summary>One tracked deposit (CUS-004). Status: Pending | Confirmed | Credited.</summary>
public sealed record DepositDto(
    Guid Id,
    string Network,
    string AssetCode,
    decimal Amount,
    string TxHash,
    int Confirmations,
    int Required,
    string Status,
    DateTimeOffset DetectedAt,
    DateTimeOffset? CreditedAt
);

/// <summary>One withdrawal (CUS-005/006/007). Status: PendingReview | AwaitingSecondApproval | Approved |
/// Broadcasting | Confirmed | Rejected.</summary>
public sealed record WithdrawalDto(
    Guid Id,
    string Network,
    string AssetCode,
    decimal Amount,
    decimal Fee,
    string Address,
    string? Memo,
    decimal AmountUsd,
    string Status,
    int RequiredApprovals,
    Guid? FirstApprovedBy,
    Guid? SecondApprovedBy,
    string? TxHash,
    DateTimeOffset CreatedAt,
    DateTimeOffset? BroadcastAt,
    DateTimeOffset? ConfirmedAt,
    Guid? RejectedBy,
    DateTimeOffset? RejectedAt,
    string? RejectionReason
);

/// <summary>Latest reconciliation run (RCN-001).</summary>
public sealed record ReconciliationItemDto(
    string AssetCode,
    decimal CustodyBalance,
    decimal LedgerBalance,
    decimal Drift,
    bool Healthy
);

public sealed record ReconciliationReportDto(
    DateTimeOffset CheckedAt,
    bool Healthy,
    int DurationMs,
    IReadOnlyList<ReconciliationItemDto> Items
);
