using System.Reflection;
using CoinBucket.Modules.Audit.Domain.AuditTrail;

namespace CoinBucket.Modules.Audit.UnitTests.Domain;

public class AuditChainVerifierTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private static AuditEntry Entry(
        int index,
        string action = "Identity.LoginLocked",
        string? before = null,
        string? after = null
    ) =>
        AuditEntry.Create(
            Guid.CreateVersion7(),
            T0.AddMinutes(index),
            AuditActorType.User,
            Guid.NewGuid(),
            action,
            "KycProfile",
            Guid.NewGuid(),
            "127.0.0.1",
            "unit-test",
            before,
            after,
            AuditChainVerifier.GenesisPreviousHash
        );

    /// <summary>Rebuilds an entry as if appended after <paramref name="previousHash"/> (Create recomputes its hash).</summary>
    private static AuditEntry Rehash(AuditEntry entry, string previousHash) =>
        AuditEntry.Create(
            entry.Id,
            entry.OccurredAt,
            entry.ActorType,
            entry.ActorUserId,
            entry.Action,
            entry.SubjectType,
            entry.SubjectId,
            entry.IpAddress,
            entry.UserAgent,
            entry.BeforeJson,
            entry.AfterJson,
            previousHash
        );

    /// <summary>Simulates a row tampered directly in the database: stored hash no longer matches the payload.</summary>
    private static void OverwriteStoredHash(AuditEntry entry, string hash) =>
        typeof(AuditEntry)
            .GetProperty(nameof(AuditEntry.Hash), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(entry, hash);

    private static List<AuditEntry> ValidChain(int count)
    {
        var entries = new List<AuditEntry>();
        var previous = AuditChainVerifier.GenesisPreviousHash;

        for (var i = 0; i < count; i++)
        {
            var entry = Rehash(Entry(i), previous);
            entries.Add(entry);
            previous = entry.Hash;
        }

        return entries;
    }

    [Fact]
    public void Genesis_previous_hash_is_64_zeros()
    {
        AuditChainVerifier.GenesisPreviousHash.Length.ShouldBe(64);
        AuditChainVerifier.GenesisPreviousHash.ShouldAllBe(c => c == '0');
    }

    [Fact]
    public void ComputeHash_is_deterministic_and_lowercase_hex()
    {
        var entry = Entry(0);
        var genesis = AuditChainVerifier.GenesisPreviousHash;

        var first = AuditChainVerifier.ComputeHash(genesis, entry);
        var second = AuditChainVerifier.ComputeHash(genesis, entry);

        first.ShouldBe(second);
        first.Length.ShouldBe(64);
        first.ShouldAllBe(c => Uri.IsHexDigit(c));
    }

    [Fact]
    public void ComputeHash_changes_when_any_payload_field_changes()
    {
        var genesis = AuditChainVerifier.GenesisPreviousHash;

        AuditChainVerifier
            .ComputeHash(genesis, Entry(0, action: "Identity.Login"))
            .ShouldNotBe(AuditChainVerifier.ComputeHash(genesis, Entry(0, action: "Identity.LoginLocked")));

        AuditChainVerifier
            .ComputeHash(genesis, Entry(0, after: "{\"tier\":1}"))
            .ShouldNotBe(AuditChainVerifier.ComputeHash(genesis, Entry(0, after: "{\"tier\":2}")));
    }

    [Fact]
    public void ComputeHash_depends_on_previous_hash()
    {
        var entry = Entry(0);

        AuditChainVerifier
            .ComputeHash(AuditChainVerifier.GenesisPreviousHash, entry)
            .ShouldNotBe(AuditChainVerifier.ComputeHash(new string('1', 64), entry));
    }

    [Fact]
    public void Verify_accepts_a_correctly_linked_chain()
    {
        var chain = ValidChain(5);

        var verification = AuditChainVerifier.Verify(chain);

        verification.IsValid.ShouldBeTrue();
        verification.HeadHash.ShouldBe(chain[^1].Hash);
        verification.EntryCount.ShouldBe(5);
        verification.FirstBrokenEntryId.ShouldBeNull();
    }

    [Fact]
    public void Verify_accepts_an_empty_chain()
    {
        var verification = AuditChainVerifier.Verify([]);

        verification.IsValid.ShouldBeTrue();
        verification.HeadHash.ShouldBeNull();
        verification.EntryCount.ShouldBe(0);
    }

    [Fact]
    public void Verify_detects_a_tampered_entry()
    {
        var chain = ValidChain(3);
        OverwriteStoredHash(chain[1], new string('e', 64));

        var verification = AuditChainVerifier.Verify(chain);

        verification.IsValid.ShouldBeFalse();
        verification.FirstBrokenEntryId.ShouldBe(chain[1].Id);
    }

    [Fact]
    public void Verify_detects_a_removed_entry()
    {
        var chain = ValidChain(4);
        chain.RemoveAt(1); // entry 2 now links to a hash nobody stores as previous

        var verification = AuditChainVerifier.Verify(chain);

        verification.IsValid.ShouldBeFalse();
        verification.FirstBrokenEntryId.ShouldBe(chain[1].Id);
        verification.ExpectedHash.ShouldBe(chain[0].Hash);
    }

    [Fact]
    public void Verify_detects_a_forged_genesis_link()
    {
        var entry = Rehash(Entry(0), new string('f', 64));

        var verification = AuditChainVerifier.Verify([entry]);

        verification.IsValid.ShouldBeFalse();
        verification.ExpectedHash.ShouldBe(AuditChainVerifier.GenesisPreviousHash);
        verification.ActualHash.ShouldBe(entry.PreviousHash);
    }

    [Fact]
    public void Create_normalizes_blank_optional_fields_to_null()
    {
        var entry = AuditEntry.Create(
            Guid.CreateVersion7(),
            T0,
            AuditActorType.System,
            null,
            "System.Job",
            "  ",
            null,
            " ",
            "",
            null,
            null,
            AuditChainVerifier.GenesisPreviousHash
        );

        entry.SubjectType.ShouldBeNull();
        entry.IpAddress.ShouldBeNull();
        entry.UserAgent.ShouldBeNull();
    }
}
