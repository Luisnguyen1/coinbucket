using System.Text.Json;
using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// A registered WebAuthn passkey (SEC-007). The COSE public key and the authenticator's credential id
/// are stored verbatim; the private key never leaves the user's device. Usable both as the second factor
/// of a password sign-in and as a passwordless first factor (discoverable credential).
/// </summary>
public sealed class PasskeyCredential : Entity<Guid>
{
    public const int LabelMaxLength = 64;

    // Required by EF Core.
    private PasskeyCredential() { }

    private PasskeyCredential(
        Guid id,
        Guid userId,
        byte[] credentialId,
        byte[] publicKey,
        uint signCount,
        string[] transports,
        string label,
        DateTimeOffset createdAt
    )
        : base(id)
    {
        UserId = userId;
        CredentialId = credentialId;
        PublicKey = publicKey;
        SignCount = signCount;
        Transports = transports;
        Label = label;
        CreatedAt = createdAt;
    }

    public Guid UserId { get; private set; }

    /// <summary>The authenticator-generated credential id; globally unique per WebAuthn.</summary>
    public byte[] CredentialId { get; private set; } = [];

    /// <summary>COSE public key bytes produced at registration. Never disclosed to clients.</summary>
    public byte[] PublicKey { get; private set; } = [];

    /// <summary>Last signature counter reported by the authenticator; used for clone detection.</summary>
    public uint SignCount { get; private set; }

    /// <summary>Transports the authenticator declared (usb/nfc/ble/internal/hybrid), for UI hints only.</summary>
    public string[] Transports { get; private set; } = [];

    public string Label { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public static PasskeyCredential Create(
        Guid userId,
        byte[] credentialId,
        byte[] publicKey,
        uint signCount,
        string[] transports,
        string label,
        DateTimeOffset now
    ) => new(Guid.CreateVersion7(), userId, credentialId, publicKey, signCount, transports, label.Trim(), now);

    /// <summary>
    /// True when the reported counter moved backwards (or stood still) while both counters are set:
    /// per WebAuthn this indicates two authenticators cloned from the same private key.
    /// </summary>
    public bool IsCloneSuspected(uint assertionSignCount) =>
        SignCount != 0 && assertionSignCount != 0 && assertionSignCount <= SignCount;

    /// <summary>Records a successful assertion: advances the signature counter and the last-used stamp.</summary>
    public void MarkUsed(uint assertionSignCount, DateTimeOffset now)
    {
        SignCount = assertionSignCount;
        LastUsedAt = now;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAt = now;
    }
}

/// <summary>Serializes the transports column to JSON (EF value conversion lives in the DbContext).</summary>
public static class PasskeyTransportsConverter
{
    public static string ToJson(string[] transports) => JsonSerializer.Serialize(transports);

    public static string[] FromJson(string json) => JsonSerializer.Deserialize<string[]>(json) ?? [];
}
