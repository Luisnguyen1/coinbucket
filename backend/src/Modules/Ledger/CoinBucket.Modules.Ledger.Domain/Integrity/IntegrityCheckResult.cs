namespace CoinBucket.Modules.Ledger.Domain.Integrity;

/// <summary>
/// One run of the ledger integrity check (LED-005): per asset, SUM(postings) must equal
/// SUM(account balances). The job writes a row per run (healthy or not) so
/// <c>GET /api/ledger/admin/integrity</c> can show the last result; drift additionally publishes
/// <c>LedgerIntegrityDriftedIntegrationEvent</c> and logs CRITICAL.
/// </summary>
public sealed class IntegrityCheckResult
{
    // Required by EF Core.
    private IntegrityCheckResult() { }

    public Guid Id { get; private set; }

    public DateTimeOffset CheckedAt { get; private set; }

    /// <summary>True when every asset balanced.</summary>
    public bool Healthy { get; private set; }

    /// <summary>Number of active assets compared.</summary>
    public int AssetsChecked { get; private set; }

    /// <summary>Per-asset drift details as JSON: [{"assetCode":"BTC","postingSum":...,"balanceSum":...,"drift":...}].</summary>
    public string? DriftJson { get; private set; }

    /// <summary>Wall-clock duration of the comparison query set.</summary>
    public int DurationMs { get; private set; }

    public static IntegrityCheckResult Create(
        Guid id,
        DateTimeOffset checkedAt,
        bool healthy,
        int assetsChecked,
        string? driftJson,
        int durationMs
    ) =>
        new()
        {
            Id = id,
            CheckedAt = checkedAt,
            Healthy = healthy,
            AssetsChecked = assetsChecked,
            DriftJson = driftJson,
            DurationMs = durationMs,
        };
}
