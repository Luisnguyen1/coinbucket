using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Kyc.Infrastructure;

public enum KycProviderKind
{
    /// <summary>Offline provider for dev/test: applicant references are local ids and decisions are driven by POST /api/kyc/simulate/decision (KYC-002).</summary>
    Simulated,

    /// <summary>Reserved for Sumsub/Onfido; see docs/adr/0008-kyc-provider.md. Falls back to Simulated behavior is NOT implied — registering is an explicit integration task.</summary>
    Sumsub,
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

    public RecheckOptions Recheck { get; init; } = new();

    public LeadershipOptions Leadership { get; init; } = new();
}

/// <summary>Re-verification settings (KYC-005).</summary>
public sealed class RecheckOptions
{
    /// <summary>How long an approval stays valid (default: 12 months).</summary>
    [Range(1, 120)]
    public int ValidityMonths { get; init; } = 12;

    /// <summary>How often the expiry worker scans for due approvals. 0 disables the worker.</summary>
    [Range(0, 86_400)]
    public int ScanIntervalSeconds { get; init; } = 3600;
}

/// <summary>Redis leader gate so only one replica runs the recheck worker.</summary>
public sealed class LeadershipOptions
{
    public string LockKey { get; init; } = "coinbucket:kyc:recheck-leader";

    /// <summary>Lease covering one scan; scans are short, no renewal needed.</summary>
    [Range(10, 600)]
    public int LeaseSeconds { get; init; } = 60;
}
