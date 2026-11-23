namespace CoinBucket.Modules.Wallet.Domain.Reconciliation;

/// <summary>
/// One asset's outcome in a reconciliation run (RCN-001): simulated custody holdings versus the
/// ledger expectation. Rows are append-only; the admin endpoint surfaces the latest run.
/// </summary>
public sealed class ReconciliationCheck
{
    // Required by EF Core.
    private ReconciliationCheck() { }

    public Guid Id { get; private set; }

    /// <summary>Run marker: one shared timestamp for every asset row of a run.</summary>
    public DateTimeOffset CheckedAt { get; private set; }

    public string AssetCode { get; private set; } = string.Empty;

    /// <summary>Simulated custody provider holdings (sum of its tracked movements).</summary>
    public decimal CustodyBalance { get; private set; }

    /// <summary>What the ledger books say custody should hold (credited deposits − settled withdrawals).</summary>
    public decimal LedgerBalance { get; private set; }

    public decimal Drift { get; private set; }

    public bool Healthy { get; private set; }

    public int DurationMs { get; private set; }

    public static ReconciliationCheck Create(
        Guid id,
        DateTimeOffset checkedAt,
        string assetCode,
        decimal custodyBalance,
        decimal ledgerBalance,
        int durationMs
    )
    {
        var drift = custodyBalance - ledgerBalance;

        return new ReconciliationCheck
        {
            Id = id,
            CheckedAt = checkedAt,
            AssetCode = assetCode.Trim().ToUpperInvariant(),
            CustodyBalance = custodyBalance,
            LedgerBalance = ledgerBalance,
            Drift = drift,
            Healthy = drift == 0m,
            DurationMs = durationMs,
        };
    }
}
