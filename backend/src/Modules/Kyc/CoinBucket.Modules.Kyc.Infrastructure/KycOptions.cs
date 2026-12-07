using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Kyc.Infrastructure;

public enum KycProviderKind
{
    /// <summary>Offline provider for dev/test: applicant references are local ids and decisions are driven by POST /api/kyc/simulate/decision (KYC-002).</summary>
    Simulated,

    /// <summary>Sumsub production provider.</summary>
    Sumsub,

    /// <summary>Fake provider for dev/test with deterministic behaviour.</summary>
    Fake,
}

public sealed class KycOptions
{
    public const string SectionName = "Kyc";

    public KycProviderKind Provider { get; init; } = KycProviderKind.Simulated;

    /// <summary>
    /// Shared secret for the webhook HMAC-SHA256 signature (KYC-002). Empty disables the webhook
    /// receiver (signature verification can never succeed). Store in user-secrets/vault, never in git.
    /// </summary>
    [MinLength(0)]
    public string WebhookSecret { get; init; } = string.Empty;

    public SumsubOptions Sumsub { get; init; } = new();

    public ReviewOptions Review { get; init; } = new();

    public RecheckOptions Recheck { get; init; } = new();

    public LeadershipOptions Leadership { get; init; } = new();

    public ReconciliationOptions Reconciliation { get; init; } = new();
}

public sealed class SumsubOptions
{
    public string BaseUrl { get; init; } = "https://api.sumsub.com";
    public string AppToken { get; init; } = string.Empty;
    public string SecretKey { get; init; } = string.Empty;
    public string WebhookSecretKey { get; init; } = string.Empty;
    public int AccessTokenTtlSeconds { get; init; } = 600;
    public SumsubLevels Levels { get; init; } = new();
    public bool AllowSha1Webhooks { get; init; } = false;

    /// <summary>
    /// Deep link reviewers open to inspect documents at Sumsub (KYC-004). <c>{0}</c> is the provider
    /// applicant id; documents never flow through CoinBucket.
    /// </summary>
    public string DashboardApplicantUrlTemplate { get; init; } =
        "https://cockpit.sumsub.com/checkus#/applicant/{0}/basicInfo";
}

/// <summary>Manual-review settings (KYC-004).</summary>
public sealed class ReviewOptions
{
    /// <summary>How long a claim blocks other reviewers before it can be taken over.</summary>
    [Range(1, 1440)]
    public int ClaimWindowMinutes { get; init; } = 30;
}

public sealed class SumsubLevels
{
    public string Tier1 { get; init; } = "basic-kyc-level";
    public string Tier2 { get; init; } = "advanced-kyc-level";
}

/// <summary>Re-verification settings (KYC-005).</summary>
public sealed class RecheckOptions
{
    /// <summary>How long a Tier1 approval stays valid (default: 24 months).</summary>
    [Range(1, 3650)]
    public int Tier1ValidityDays { get; init; } = 730;

    /// <summary>How long a Tier2 approval stays valid (default: 12 months).</summary>
    [Range(1, 3650)]
    public int Tier2ValidityDays { get; init; } = 365;

    /// <summary>How often the expiry worker scans for due approvals. 0 disables the worker.</summary>
    [Range(0, 86_400)]
    public int ScanIntervalSeconds { get; init; } = 3600;

    /// <summary>Days before expiry to send a reminder (KYC-005). Duplicates are prevented by DB key.</summary>
    public int[] ReminderDaysBefore { get; init; } = [30, 7, 1];

    /// <summary>Grace period after compliance requests re-verification (KYC-005).</summary>
    [Range(1, 365)]
    public int GracePeriodDays { get; init; } = 14;
}

/// <summary>Redis leader gate so only one replica runs the recheck worker.</summary>
public sealed class LeadershipOptions
{
    public string LockKey { get; init; } = "coinbucket:kyc:recheck-leader";

    /// <summary>Lease covering one scan; scans are short, no renewal needed.</summary>
    [Range(10, 600)]
    public int LeaseSeconds { get; init; } = 60;
}

/// <summary>Reconciliation worker settings (KYC-002-BE2).</summary>
public sealed class ReconciliationOptions
{
    /// <summary>Interval between reconciliation scans in minutes. 0 disables the worker.</summary>
    [Range(0, 1440)]
    public int IntervalMinutes { get; init; } = 15;

    /// <summary>Max age of a pending/in-review verification before reconciliation checks it.</summary>
    [Range(1, 10080)]
    public int StaleAfterMinutes { get; init; } = 60;
}
