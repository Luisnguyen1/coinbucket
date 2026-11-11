using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Ledger.Infrastructure;

public sealed class LedgerOptions
{
    public const string SectionName = "Ledger";

    public IntegrityOptions Integrity { get; init; } = new();
}

/// <summary>Ledger integrity job settings (LED-005).</summary>
public sealed class IntegrityOptions
{
    /// <summary>How often the integrity check runs. 0 disables the worker.</summary>
    [Range(0, 86_400)]
    public int IntervalSeconds { get; init; } = 3600;

    public LeadershipOptions Leadership { get; init; } = new();
}

/// <summary>Redis leader gate so only one replica runs the integrity check.</summary>
public sealed class LeadershipOptions
{
    public string LockKey { get; init; } = "coinbucket:ledger:integrity-leader";

    /// <summary>Lease covering one check; checks are short, no renewal needed.</summary>
    [Range(10, 600)]
    public int LeaseSeconds { get; init; } = 60;
}
