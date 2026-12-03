using System.Security.Cryptography;
using System.Text;

namespace CoinBucket.Modules.Audit.Domain.AuditTrail;

public enum AuditActorType
{
    User = 0,

    Admin = 1,

    System = 2,

    Provider = 3,
}

/// <summary>
/// One append-only, hash-chained audit record (AUD-001). <see cref="PreviousHash"/> links to the
/// previous entry's <see cref="Hash"/> (64 zeros for the first entry); <see cref="Hash"/> is the
/// SHA-256 of the previous hash plus this entry's canonical JSON payload. Rows must never be updated
/// or deleted — the initial migration installs a trigger rejecting mutations, and
/// <see cref="AuditChainVerifier"/> detects any tampering that gets past it.
/// </summary>
public sealed class AuditEntry
{
    public const int ActionMaxLength = 128;
    public const int SubjectTypeMaxLength = 64;
    public const int IpAddressMaxLength = 64;
    public const int UserAgentMaxLength = 512;
    public const int HashLength = 64;

    // Required by EF Core.
    private AuditEntry() { }

    public Guid Id { get; private set; }

    /// <summary>Stored UTC; ids are Guid v7 so ordering by <see cref="Id"/> equals insertion order.</summary>
    public DateTimeOffset OccurredAt { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public AuditActorType ActorType { get; private set; }

    /// <summary>Dot-convention action name, e.g. "Identity.LoginLocked".</summary>
    public string Action { get; private set; } = string.Empty;

    public string? SubjectType { get; private set; }

    public Guid? SubjectId { get; private set; }

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    /// <summary>Opaque JSON document (jsonb column). Hashed as stored; null when not applicable.</summary>
    public string? BeforeJson { get; private set; }

    /// <summary>Opaque JSON document (jsonb column). Hashed as stored; null when not applicable.</summary>
    public string? AfterJson { get; private set; }

    /// <summary>Hash of the previous entry in the chain; 64 zeros for the first entry.</summary>
    public string PreviousHash { get; private set; } = string.Empty;

    /// <summary>SHA-256 hex (lowercase) of PreviousHash + canonical JSON payload of this entry.</summary>
    public string Hash { get; private set; } = string.Empty;

    public static AuditEntry Create(
        Guid id,
        DateTimeOffset occurredAt,
        AuditActorType actorType,
        Guid? actorUserId,
        string action,
        string? subjectType,
        Guid? subjectId,
        string? ipAddress,
        string? userAgent,
        string? beforeJson,
        string? afterJson,
        string previousHash
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrEmpty(previousHash);
        ArgumentOutOfRangeException.ThrowIfNotEqual(previousHash.Length, HashLength);

        var entry = new AuditEntry
        {
            Id = id,
            OccurredAt = occurredAt,
            ActorType = actorType,
            ActorUserId = actorUserId,
            Action = action.Trim(),
            SubjectType = string.IsNullOrWhiteSpace(subjectType) ? null : subjectType.Trim(),
            SubjectId = subjectId,
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim(),
            UserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : userAgent.Trim(),
            BeforeJson = beforeJson,
            AfterJson = afterJson,
            PreviousHash = previousHash,
        };
        entry.Hash = AuditChainVerifier.ComputeHash(entry.PreviousHash, entry);
        return entry;
    }
}

/// <summary>Outcome of walking the whole chain (AUD-001).</summary>
public sealed record AuditChainVerification(
    bool IsValid,
    string? HeadHash,
    int EntryCount,
    Guid? FirstBrokenEntryId,
    string? ExpectedHash,
    string? ActualHash
);

/// <summary>
/// Domain service computing and verifying the tamper-evidence hash chain. The canonical payload is a
/// fixed-key-order JSON object — deterministic regardless of culture, property order or whitespace —
/// with before/after documents hashed exactly as stored.
/// </summary>
public static class AuditChainVerifier
{
    /// <summary>previousHash of the first chain entry.</summary>
    public static readonly string GenesisPreviousHash = new('0', AuditEntry.HashLength);

    public static string ComputeHash(string previousHash, AuditEntry entry)
    {
        var payload =
            $"{{\"action\":{Json(entry.Action)}"
            + $",\"actorType\":\"{entry.ActorType.ToString().ToLowerInvariant()}\""
            + $",\"actorUserId\":{Json(entry.ActorUserId?.ToString())}"
            + $",\"after\":{Json(entry.AfterJson)}"
            + $",\"before\":{Json(entry.BeforeJson)}"
            + $",\"id\":\"{entry.Id}\""
            + $",\"occurredAt\":\"{entry.OccurredAt.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture)}\""
            + $",\"ipAddress\":{Json(entry.IpAddress)}"
            + $",\"subjectId\":{Json(entry.SubjectId?.ToString())}"
            + $",\"subjectType\":{Json(entry.SubjectType)}"
            + $",\"userAgent\":{Json(entry.UserAgent)}"
            + "}";

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(previousHash + payload));
        return Convert.ToHexStringLower(bytes);
    }

    /// <summary>
    /// Verifies entries ordered by insertion (Guid v7 order). Checks that every entry links to the
    /// previous one and that its stored hash matches a recomputation.
    /// </summary>
    public static AuditChainVerification Verify(IReadOnlyList<AuditEntry> entries)
    {
        var expected = GenesisPreviousHash;

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.PreviousHash != expected)
            {
                return new AuditChainVerification(
                    false,
                    HeadOf(entries),
                    entries.Count,
                    entry.Id,
                    expected,
                    entry.PreviousHash
                );
            }

            var computed = ComputeHash(entry.PreviousHash, entry);
            if (computed != entry.Hash)
            {
                return new AuditChainVerification(
                    false,
                    HeadOf(entries),
                    entries.Count,
                    entry.Id,
                    computed,
                    entry.Hash
                );
            }

            expected = entry.Hash;
        }

        return new AuditChainVerification(true, HeadOf(entries), entries.Count, null, null, null);
    }

    private static string? HeadOf(IReadOnlyList<AuditEntry> entries) => entries.Count > 0 ? entries[^1].Hash : null;

    /// <summary>Minimal, allocation-friendly JSON string literal (RFC 8259 escaping).</summary>
    private static string Json(string? value)
    {
        if (value is null)
        {
            return "null";
        }

        var builder = new StringBuilder(value.Length + 2).Append('"');
        foreach (var c in value)
        {
            switch (c)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\f':
                    builder.Append("\\f");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                case < (char)0x20:
                    builder
                        .Append("\\u")
                        .Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                    break;
                default:
                    builder.Append(c);
                    break;
            }
        }

        return builder.Append('"').ToString();
    }
}
